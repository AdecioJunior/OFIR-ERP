# Dados, Transações e Idempotência

## Emitente e documento de compra — migration 028

Organização mantém nome fantasia na empresa e dados institucionais por estabelecimento (CNPJ, IE, endereço, contato), com atualização otimista na transação e auditoria técnica existentes. Campos opcionais/aditivos, preservando registros e acessos; índice único de CNPJ normalizado por empresa inclui inativos. Chamadas de serviço anteriores sem DTO documental preservam os novos campos. Não escrever em Compras a partir de Organização.

`PurchaseOrderService.DocumentAsync` autoriza `compras.consultar`, resolve pedido/aprovação no escopo e consulta `OrganizationDocumentDirectory.ForPurchaseAsync` dentro do mesmo `REPEATABLE READ`. A projeção do proprietário revalida a autorização comercial e expõe somente emitente da unidade corrente. Comercial vem do JSON imutável da aprovação, sem reconstruir nomes/preços pelos cadastros. A projeção `PurchasePrintable` é comum à prévia e ao PDF; cada requisição obtém seu próprio snapshot atual, sem transação no circuito nem escritas novas. Respostas não são cacheáveis. [Semântica das duas origens](../dominio/compras.md#documento-do-pedido-aprovado--27112026).

## Aprovação de pedidos — migration 027

`compras.pedido.enviar/aprovar/reprovar/copiar` usam a transação idempotente existente, autorização prévia e lock do cabeçalho. Versão serializa decisão contra edição/cancelamento; cadastros comerciais são estabilizados antes de compor o documento. Aprovação grava JSON comercial tipado e SHA-256, ator/UTC, estado, evento, revisão, auditoria e resultado atomicamente. Detalhes/lista usam os nomes preservados do documento aprovado. Cópia reutiliza `SaveInSessionAsync` e grava vínculo/versão da fonte na mesma sessão; qualquer falha reverte a criação inteira. Não escreve no Estoque nem cria movimento.

Triggers bloqueiam alterações comerciais/linhas de pedidos aprovados, permitindo recebimento/cancelamento sem mudar a assinatura. Aprovações, vínculos de cópia e eventos não admitem UPDATE/DELETE/TRUNCATE ao runtime. Histórico usa o mesmo snapshot autorizado, dez eventos por página. Pedidos anteriores recebem marcador L, sem aprovação/eventos retroativos; novos usam R/P/A/N. [Compatibilidade e estados](../dominio/compras.md#contrato-da-implementação--24112026).

## Cotações — migration 026

Compras possui cotação, cópia imutável dos itens da versão da requisição, propostas/preços correntes, revisões e resultados idempotentes. Uma cotação ativa por requisição, até 20 fornecedores e até 100 itens integrais. A cópia guarda UUID da linha de origem sem FK para a linha mutável da requisição: editar a requisição aceita continua possível, e a divergência de versão impede novas propostas/escolha. Leituras de referência/material/unidade e nome do executor são projeções autorizadas no snapshot; não escrevem nos cadastros/identidade.

Escritas adquirem locks na ordem requisição → cotação e relêem a projeção após obter os locks. Escolha usa proposta/preços vigentes do servidor e reutiliza a conversão da requisição na mesma `DbSession`, sem transação aninhada. Pedido/linhas/revisões, vínculo com requisição, proposta escolhida, auditoria e chave confirmam ou revertem juntos. Validade usa o dia de São Paulo do PostgreSQL. Histórico conserva o snapshot comercial da proposta em cada revisão; itens copiados, histórico e resultados não permitem alteração/exclusão ao runtime. [Regras](../dominio/compras.md#cotações-autorizadas--24112026).

## Requisições internas — migration 025

Projeção de leitura autorizada de executor: histórico une o UUID persistido a `infra.usuarios.nome` dentro do mesmo snapshot/escopo da requisição; não copia nome para tabelas comerciais nem escreve na identidade.

Compras possui requisições, linhas, revisões imutáveis, vínculo único com pedido e resultados idempotentes. `compras.requisicao.salvar/cancelar/converter` reautorizam empresa/unidade/recurso antes de replay. Lock exclusivo do cabeçalho serializa edição/cancelamento/geração; a projeção do vínculo é relida após obter o lock, para enxergar a transação que terminou durante a espera. Geração reutiliza o mesmo salvamento de pedido em `DbSession`, sem transação aninhada: pedido/linhas/revisões/vínculo/auditoria/chave confirmam ou revertem juntos. Cadastro/unidade base é estabilizado pelo contrato proprietário do Estoque; nenhuma escrita em `est.*` é acrescentada. Histórico e detalhe usam snapshot único `REPEATABLE READ`; lista tem 50 registros e histórico dez por página. Vínculos/revisões/resultados não permitem UPDATE/DELETE/TRUNCATE ao runtime. [Regras e limites](../dominio/compras.md#continuidade-autorizada--24112026).

## Compras vinculadas ao recebimento — migration 024

Compras possui pedidos, linhas, revisões imutáveis e vínculos por item de recebimento. Comandos `compras.pedido.salvar`, `compras.pedido.cancelar` e `compras.receber` usam autorização, chave, assinatura normalizada e auditoria na transação existente. Salvamento/cancelamento registram associação entre resultado idempotente e pedido; a consulta de resultado reautoriza unidade e recurso antes de retornar. Editar exige versão corrente. Cabeçalho do pedido é bloqueado antes de editar, cancelar ou receber; recebimentos concorrentes reavaliam o líquido sob esse lock, somando todas as parcelas da mesma linha para impedir excesso.

`StockReceiptService.ReceiveInSessionAsync` reutiliza a criação de entrada do Estoque na sessão do caso de uso, sem commit próprio. Revalida permissão de movimentação, cadastro, posições, fornecedor e unidade base preservada no pedido. Falha posterior no vínculo desfaz também entrada, saldos, origem, auditoria e chave. Compras nunca escreve em `est.*`. Projeção de leitura documentada: linhas consultam código/nome/unidade do material; `ReceiptBalanceDirectory` fornece quantidade original/estornada por item e `HeadersInSessionAsync` fornece identificação do recebimento, sempre por empresa/unidade. O líquido deriva dos controles de estorno proprietários; cancelamento fecha saldo sem compensação de estoque. Consulta/conferência usa snapshot `REPEATABLE READ`, sem manter conexão no circuito. [Regras](../dominio/compras.md).

Sprint 06: casos transacionais usam admissão compartilhada de drenagem antes de iniciar; casos já admitidos preservam seu limite de vida, autorização e protocolo idempotente. Recuperação tem projeção operacional somente leitura `RecoveryReconciliation`, comparando agregados dos contratos proprietários de estoque/movimentos, reservas/empenhos e qualidade; retorna somente contagens de divergência e nunca repara dados. [Operação e limites](../operacao/demonstracao-e-qualificacao.md).

A Sprint 05 adiciona leitura autorizada de comprovante da mesma chave, sem inserção de operação, e entrega por reivindicação temporária com retentativas limitadas. A API reutiliza as transações de produção, revalidando perfil e autorização antes de replay. Outbox original e eventos permanecem imutáveis; tentativas/recebimentos são separados. Contratos em [integrações e recuperação](integracoes-e-resiliencia.md).

## Recebimento 1:N — migration 018

Consulta de detalhes (24/11/2026): `StockReceiptService.DetailsAsync` mantém autorização de estoque e escopo de empresa/unidade, lendo cabeçalho, itens/estornos e página de eventos sob o mesmo snapshot `REPEATABLE READ`. Histórico combina confirmação existente com movimentos cujo `movimento_origem_id` referencia itens desse recebimento; ordem UTC/UUID e páginas de dez, sem nova tabela ou escrita de auditoria. Pedido de origem/saldo atual usa o serviço de consulta proprietário de Compras, com autorização própria e snapshot próprio; nenhuma escrita cruzada ou sessão retida pela interface.

O caso de uso do Estoque confirma até 100 itens sob uma única transação/chave `estoque.recebimento`. A assinatura versionada normaliza quantidades e inclui cabeçalho e sequência/posições dos itens. Autorização de empresa/unidade, depósito padrão, fornecedor e posições ocorre antes de consultar replay; cadastros inativos impedem novos recebimentos, preservando resultados já confirmados. A conferência é somente leitura, sem chave/auditoria operacional ou efeitos persistidos. Confirmação revalida todos os recursos.

Cadastros são estabilizados com locks compartilhados; saldos são atualizados na ordem completa das posições resolvidas. Cada item recebe UUID próprio de movimento/operação, e o cabeçalho conserva a chave única do comando. Limite de saldo, falha de item ou falha posterior desfaz cabeçalho, movimentos, saldos, origem, auditoria e chave. Fornecedor/documento são projetados por movimento para os leitores anteriores, sempre na mesma transação. Migração aditiva e FKs compostas garantem empresa/unidade e entrada; tabelas do recebimento não permitem UPDATE/DELETE/TRUNCATE ao runtime.

## Fluxo configurado de produção — migration 017

Conferência de materiais da nova OP (17/11/2026): consulta em `REPEATABLE READ`, sem empenhar, gravar ordem ou reivindicar chave. Produção autoriza gestão da unidade e o roteiro liberado dessa unidade; agrega necessidades do mesmo material em todas as etapas e consulta saldos pelo contrato do Estoque. A prévia e a alocação compartilham o predicado de aptidão das posições, incluindo empresa/unidade, situação, lote, validade e dimensões padrão. A prévia não mantém locks/sessão após a consulta nem garante saldo futuro; liberar continua revalidando atomicamente. Após insuficiência/rollback, a tela faz nova leitura sem alterar a chave original.

Regras vigentes em [produção](../dominio/producao.md#fluxo-vigente-autorizado--17112026). Modelo 3 preserva os flags da fase no roteiro e na ordem. Liberação insere ordem/cópia e empenha todos os insumos via contrato do Estoque, atomicamente. Alocação FEFO consulta somente a unidade autorizada, estabiliza recursos e saldos na ordem global existente e relê disponibilidade antes de cada rateio; disputa sem saldo rejeita a OP inteira. Não altera reservas manuais.

Processadas/aprovadas/perdas são distintas; `aprovada + perdas = quantidade` no apontamento e motivo obrigatório para perda. O comando normalizado de perda usa assinatura v3 quando presente, preservando assinaturas anteriores nos reenvios legados. Saldos, consumo, baixa do empenho, genealogia, apontamento, entrada/bloqueio quantitativo, outbox e auditoria compartilham a transação.

Conclusão de fase sem controles (17/11/2026): comando sem quantidade, com assinatura v4 e autorização de responsável antes do replay. Sob lock da ordem, revalida o modelo 3, os quatro controles desmarcados e a sequência; deriva o saldo restante de continuidade no servidor. Usa o mesmo histórico e estorno do apontamento, sem efeitos de estoque. O apontamento quantitativo novo é recusado nessa fase; reenvios de operações antigas confirmadas preservam suas assinaturas e resultados. Não reescreve cadastro, roteiro, ordem ou apontamentos existentes.

`est.producao_qualidade` pertence ao Estoque e mantém controle quantitativo da entrada por apontamento; eventos B/A/E são imutáveis. Somente pendente/aprovada/estornada são atualizáveis pelo runtime. Aprovar serializa pela ordem antes de recursos/saldos, revalida lote/validade e altera bloqueado/pendente/aprovado e evento atomicamente. Não usa alteração da qualidade global do lote para representar bloqueio de uma parcela. Estorno prepara a união dos recursos e saldos antes de retirar o bloqueio pendente e compensar o físico. Encerramento/cancelamento serializa pela mesma ordem, concilia reservas e grava situação/outbox na mesma operação idempotente. Falhas revertem todos os efeitos e a chave.

## Estratégia de Dados, Conexões e Governança

Identificação de requisição compartilhada com auditoria, jitter e erros na fronteira: [diagnóstico e contratos](diagnostico-e-contratos.md). Autorização e efeitos continuam no caso de uso transacional; a correlação não substitui a chave idempotente.

Modelagem de dados pessoais, payloads de auditoria/idempotência e conservação de referências seguem [Privacidade e LGPD](privacidade.md). A retenção da proteção contra reenvios não justifica manter cópias pessoais desnecessárias.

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

ApplicationTransaction e DbSession implementam o escopo transacional utilizado pelos cadastros e pelo primeiro fluxo de estoque. O delegate recebido deve executar apenas trabalho de banco sobre a sessão fornecida, pois pode ser repetido em deadlock/serialização. As alterações são auditadas atomicamente, com correlação nos logs e metadados explícitos. Consultar [cadastros](../dominio/cadastros.md) e [entradas/saídas](../dominio/estoque.md#primeiro-incremento-da-sprint-03--entradas-e-saídas) para os casos já implementados.

`ExecuteIdempotentAsync` usa `infra.operacoes_idempotentes`: gera o identificador de resultado uma vez, reivindica a chave com esse identificador e executa o caso de uso na mesma transação. O registro confirmado contém hash e UUID de resultado, sem resposta serializada ou payload completo. A callback de autorização do recurso é executada antes da reivindicação/recuperação; a autorização de usuário, empresa, unidade e permissão ocorre antes dela. Reenvios também verificam o estabelecimento do registro confirmado, antes de comparar hash e retornar o ID. A unicidade coordena disputas, e somente o vencedor grava efeitos e auditoria. Falha reverte inclusive a chave; replay não gera outra auditoria de sucesso. O helper atual atende resultados UUID; contratos com resultados diferentes exigem extensão explícita, não serialização genérica.

O fluxo de entrada/saída altera uma posição por operação; não implementa ainda a ordenação de múltiplos itens. Hierarquia desta fatia: autorização/escopo → recursos cadastrais compartilhados → reivindicação idempotente → posição de saldo → movimento e auditoria. A ERP-033 amplia para: após a reivindicação, controle de estorno (quando aplicável) → reserva existente (quando aplicável) → saldo → movimentos/eventos/auditoria. Reservas novas disputam disponibilidade no saldo antes de inserir seu próprio registro. Não bloquear movimentos imutáveis com `FOR UPDATE`; o limite de estorno é coordenado na tabela de controle separada. Para futuras operações com múltiplas posições, aplicar a ordem global de estoque e revisar todos os caminhos concorrentes. A integração de expedição/recebimento segue a hierarquia da ERP-035 descrita abaixo.

O helper aceita permissões adicionais no mesmo bloqueio transacional do acesso: consumir reserva exige reservar e movimentar, inclusive em replay. Callbacks de recurso verificam empresa/unidade e, nas ações de reserva, titular autenticado antes da chave. Estornos usam controle condicional limitado à quantidade original; alterar controle, saldo, reserva, movimento compensatório e evento/auditoria é uma única transação. Falha em qualquer ponto reverte também o controle e a reivindicação.

ERP-035 aplica o mesmo helper a expedir, receber, avariar, recusar, nova entrega, expedir retorno, receber retorno e liberar quantidades bloqueadas. Reenvios validam unidade responsável e vínculo da transferência/ocorrência antes da chave. Após a reivindicação: transferência `FOR UPDATE` → ocorrência → uma posição física → movimento/evento/auditoria. Os acumulados são relidos após adquirir o lock para decidir sobre quantidades atuais, inclusive em concorrência. Cada etapa modifica no máximo uma posição; transporte não mantém sessão/transação aberta. Detalhes lê acumulados, pendências e histórico em uma fotografia `REPEATABLE READ`. As fórmulas e responsabilidades estão em [estoque](../dominio/estoque.md#transferências-implementadas--erp-035).

A evolução de lotes de 16/11/2026 usa o lock compartilhado do lote em todos os fluxos de estoque para validar qualidade e validade, além da situação cadastral. A transição de qualidade autoriza recurso sem lock de lote antes da chave; após a reivindicação, adquire `FOR UPDATE` no lote, relê estado/versão, altera e insere evento/auditoria na mesma transação. Não há promoção de um lock compartilhado prévio para exclusivo depois da chave, evitando deadlock entre transições idênticas concorrentes. Edição de datas também bloqueia o lote e exige a permissão de qualidade se houver mudança; estado de qualidade é preservado pelo contrato cadastral. Regras em [estoque](../dominio/estoque.md#validade-e-qualidade-integral-do-lote--16112026).

## Origem estruturada das entradas — 16/11/2026

Migration 009 adiciona parceiros, fabricante no lote e origem imutável da entrada. Validação do parceiro usa bloqueio compartilhado para estabilizar papel/situação até o commit; FKs compostas verificam empresa e papel. A origem é inserida na mesma transação do movimento, saldo, auditoria e chave idempotente. Entradas sem origem mantêm exatamente a assinatura canônica v1 anterior; com fornecedor e/ou documento usam v2. Reenvios continuam autorizados antes do resultado e admitem parceiro posteriormente inativo; novas associações exigem ativo. Falha na origem desfaz todos os efeitos. Regras em [parceiros](../dominio/parceiros.md).


## Produção — fluxo interno da Sprint 04

`ProductionOrderService` coordena a sessão de `ApplicationTransaction`; o contrato `ProductionStockService` escreve exclusivamente as tabelas do Estoque na mesma conexão/transação. Produção não escreve em `est.*`. A arquitetura permite referências Produção → Estoque/Infraestrutura; não há dependência inversa.

Liberação de ordem, início, apontamento e estorno têm assinatura canônica versionada, quantidades normalizadas, chave de origem e autorização do recurso antes de replay. Hierarquia: acesso → recurso sem lock de negócio → chave → ordem `FOR UPDATE` → etapa/ocorrência → recursos de estoque ordenados por produto/lote/depósito/endereço → saldos na mesma ordem → movimentos/genealogia/andamento/outbox/auditoria. Qualidade compartilha o lock do lote com os fluxos existentes. Cada confirmação final altera várias posições; todas confirmam ou revertem juntas. Disponível condicional protege reservas e bloqueios.

Ordens/etapas e composição preservam versão e unidades. Roteiro liberado não é editado pelo serviço. Histórico de apontamentos, estornos, eventos e genealogia é imutável para o runtime; compensações não apagam o original. `prod.outbox` armazena tipo, versão e IDs de ordem/evento na mesma transação; entrega/reprocessamento ficam na Sprint 05. Estorno integral usa os movimentos originais e as posições/unidades preservadas, reabre a fase/ordem e recusa execução posterior ou produto sem saldo livre.


### Empenhos e consumo por fase — migration 015

O contrato de Estoque mantém empenhos de produção e eventos imutáveis E/C/L/R; Produção escreve apenas seu previsto/realizado por apontamento, genealogia e andamento. Reserva, liberação e consumo usam o mesmo saldo_reservado das posições, preservando reservas manuais. Todos os comandos bloqueiam a ordem; recursos e a união de posições dos efeitos/empenhos são preparados e os saldos bloqueados em ordem global antes de reduzir/recompor reservas e físico. Nenhuma sessão sobrevive à confirmação.

Empenho e liberação gerencial são idempotentes e auditados; evento/outbox/efeitos confirmam juntos. Apontamento v2 inclui quantidades reais normalizadas e confirmação de liberação de sobras na assinatura. Assinatura v1 é preservada para reenvios legados, sem acrescentar propriedades nulas ao payload antigo. Históricos de ordem/receita existentes mantêm modelo 1; novos roteiros modelo 2. Estorno utiliza movimentos originais e eventos C/L daquele apontamento para devolver o real e reconstituir o aberto; falha ao recompor reserva ou retirar produto desfaz todos os efeitos. Novas tabelas de consumo/eventos são imutáveis para runtime; somente o acumulado aberto pode mudar.

## PCP — demanda vinculada à OP (migration 023)

`ReleaseDemandAsync` autoriza empresa/unidade/demanda/programação antes de replay. A reivindicação da chave e o lock da demanda coordenam respectivamente reenvios idênticos e disputa entre chaves. Uma demanda só converte integralmente uma vez; versão da demanda, preparação, produto/unidade e roteiro modelo 3 são revalidados. `CreateInSessionAsync` é o núcleo compartilhado com a criação avulsa: recebe a sessão do chamador e não confirma internamente. OP, cópia, empenhos, outbox, vínculo, histórico, auditoria e chave ficam na mesma transação. Erro posterior no vínculo ou falta de material desfaz tudo. Consulta de status exige gestão e valida vínculo entre resultado e demanda.

Calendários/tempos/programações têm revisões imutáveis; lock do posto/roteiro/demanda coordena revisões esperadas. Carteira usa atualização condicionada à versão. Simulação e conferência consolidada usam `REPEATABLE READ`, conexões curtas e contratos do Estoque sem gravação operacional. [Regras e limites](../dominio/pcp.md).
