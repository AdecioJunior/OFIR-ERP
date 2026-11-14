# Dados, Transações e Idempotência

## Estratégia de Dados, Conexões e Governança

* **SQL Puro e Parametrizado (Obrigatório):** Toda instrução SQL é escrita explicitamente pelo desenvolvedor e executada obrigatoriamente com parâmetros tipados (`@Parametro`), protegendo os valores contra *SQL Injection*. Nomes de tabelas, colunas, operadores e ordenações dinâmicas exigem listas permitidas definidas no código. A reutilização de planos depende da preparação de comandos; parametrização isolada não a garante. O uso do Dapper oferece controle total sobre a query escrita, sendo o plano de execução e o desempenho final determinados pelo desenho da consulta, índices, estatísticas atualizadas e volume de dados.
* **Gerenciamento de Conexões (`NpgsqlDataSource`):**
  * Um `NpgsqlDataSource` é registrado como **Singleton** por string de conexão para gerenciar o *pool* de conexões de forma segura e centralizada.
  * A preparação automática de comandos (*Auto-Prepare*) **não vem ativa por padrão** (`Max Auto Prepare = 0`); caso utilizada para consultas de altíssima frequência, deve ser configurada explicitamente na string de conexão ou no `NpgsqlDataSourceBuilder` após medição.
  * **Proibição de Sessão no Circuito Blazor:** Nunca injetar conexões ou transações como serviços `Scoped` diretamente em componentes visuais Blazor, pois o escopo dura todo o circuito da aba do navegador. Cada caso de uso abre a conexão pelo menor tempo possível e a descarta imediatamente via `await using`.
* **Migrations Versionadas e Auditoria:**
  * Todas as alterações de estrutura de banco (tabelas, índices, *constraints*) são controladas por scripts SQL sequenciais e versionados (via **DbUp**), proibindo alterações manuais diretas em produção.
  * Operações críticas (movimentação de estoque, apontamento de produção, estorno) gravam trilha de auditoria imutável contendo: usuário executor, timestamp UTC, origem (UI ou API), payload/motivo e identificador da operação.

### Protocolo de Idempotência (Proteção contra Reenvios)
Para evitar que oscilações de rede ou cliques duplos gerem apontamentos duplicados, operações críticas exigem uma chave de idempotência (`operacao_id` / UUID) seguindo rigorosamente quatro regras:
1. **Geração Única na Origem:** O UUID nasce uma única vez quando o usuário inicia a ação na tela (ou na origem da integração) e é reutilizado em eventuais tentativas de reenvio da mesma submissão.
2. **Validação de Consistência de Payload:** Se uma chave já registrada for reenviada com parâmetros ou conteúdo diferentes (*hash* divergente), a requisição deve ser rejeitada com erro de conflito.
3. **Atomicidade Transacional:** O registro da chave na tabela de controle de idempotência e os efeitos da operação (baixa de insumos, entrada de produto) são gravados na **mesma transação**.
4. **Recuperação de Resultado:** Se o reenvio corresponder a uma operação já concluída com sucesso e mesmo conteúdo, o sistema não reexecuta a baixa; apenas recupera e retorna o resultado originalmente confirmado.

### Unicidade e Disputa de Idempotência

* A chave é protegida por `UNIQUE (empresa_id, tipo_operacao, operacao_id)`. Autenticação, autorização por operação e acesso à empresa e ao recurso precedem qualquer recuperação do resultado.
* O hash usa representação canônica e versionada do comando, incluindo identificadores e quantidades relevantes, em vez de JSON bruto cuja ordem de campos pode variar.
* Registrar a chave com `INSERT ... ON CONFLICT DO NOTHING` na transação de negócio. A restrição única coordena pedidos simultâneos. Em `READ COMMITTED`, se o insert não inserir, uma nova consulta lê o registro confirmado, compara o hash e devolve o resultado sem repetir efeitos. Se a tentativa concorrente reverter e o insert atual vencer, a execução prossegue normalmente.
* Timeout de espera retorna falha transitória; o cliente repete com a mesma chave. Conteúdo divergente retorna conflito. O resultado durável armazena os identificadores e dados necessários para reconstruir a resposta.
* A chave e o resultado são mantidos enquanto existir o registro de negócio associado. Arquivamento deve preservar a deduplicação; apagar uma chave não pode liberar a repetição de uma movimentação antiga.

### Contrato Transacional e Retentativas

* O caso de uso externo é o único proprietário da conexão e transação: abre, confirma, reverte e descarta. Contratos internos recebem um contexto explícito com a mesma conexão e transação; não abrem transações independentes nem fazem commits internos.
* Comandos Dapper recebem a transação ativa, timeout e `CancellationToken`. Executar sequencialmente na conexão; não usar `Task.WhenAll` sobre comandos que compartilham a transação. Eventos pré-commit também são aguardados e propagam falhas.
* O isolamento padrão é `READ COMMITTED`, combinado com constraints, atualizações condicionais e locks. Regras sobre conjuntos de linhas ou predicados exigem análise específica e, quando necessário, `SERIALIZABLE` com retentativas.
* Deadlock (`40P01`) ou falha de serialização (`40001`) permite até três tentativas totais, com atraso progressivo e jitter. Cada tentativa recria conexão e transação e reexecuta o caso de uso inteiro com a mesma chave. Erros de validação e permissão não são repetidos.
* Falha de conexão durante o commit pode deixar o resultado desconhecido. Consultar ou reenviar a mesma operação idempotente em nova conexão. A interface não gera outra chave enquanto o resultado estiver indefinido.
* Locks de saldo não protegem status de qualidade em outra tabela. Interdição, liberação e consumo devem compartilhar um protocolo de bloqueio do lote na mesma ordem global, impedindo consumo simultâneo à interdição.

Para regras de saldo, reservas e exemplo SQL, consultar [Estoque e rastreabilidade](../dominio/estoque.md). Para entrega de eventos e outbox, consultar [Fronteiras e eventos](visao-geral.md#fronteiras-modulares-e-eventos).

## Implementação inicial

ApplicationTransaction e DbSession implementam o escopo transacional utilizado pelos cadastros. O delegate recebido deve executar apenas trabalho de banco sobre a sessão fornecida, pois pode ser repetido em deadlock/serialização. Resultado da operação e alterações cadastrais são auditados atomicamente, com correlação nos logs. A política de idempotência durável de movimentos continua na ERP-034. Consultar [cadastros](../dominio/cadastros.md) para os casos já implementados.
