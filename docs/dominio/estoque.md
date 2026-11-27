# Estoque e Rastreabilidade

Aceite vigente de recebimentos em 24/11/2026: usuário declarou fechados pedido de compra e recebimento de materiais, incluindo os leiautes aprovados. Registro na [entrega ERP-103](../planejamento/erp-103-compras.md). Aceite funcional dos demais fluxos de estoque em 23/11 permanece preservado; trechos anteriores de revisão humana pendente desses recebimentos ficam históricos.

Compras (ERP-103, 23/11/2026) pode iniciar a mesma entrada 1:N a partir de um pedido, com vínculo comercial por linha na transação do Estoque. Entrada avulsa permanece disponível e não é associada automaticamente a pedidos por produto/fornecedor/documento. Compras recebe o líquido através de contrato de consulta; estornar uma entrada vinculada reabre somente o saldo de pedido ativo, sem apagar a origem. [Regras de Compras](compras.md) e [contrato transacional](../arquitetura/dados-e-transacoes.md#compras-vinculadas-ao-recebimento--migration-024).

## Recebimentos com vários itens — 17/11/2026

O recebimento de materiais tem cabeçalho 1:N com até 100 itens: fornecedor opcional, referência operacional do documento, motivo, depósito padrão, operação, executor e instante; cada item define material, quantidade na unidade base, lote, endereço e eventual depósito próprio da mesma unidade. Repetir material é permitido para dividir posições/lotes. A conferência não grava nem reivindica chave; a confirmação revalida e grava cabeçalho, itens, saldos, movimentos, origem, auditoria e idempotência na mesma transação. Qualquer erro reverte o recebimento inteiro. O mesmo comando/chave devolve o recebimento já confirmado; outra chave identifica outro recebimento, sem presumir unicidade fiscal da referência textual.

Migration 018 adiciona `est.recebimentos` e `est.recebimento_itens`, imutáveis para o runtime. Cada item aponta a seu movimento de entrada; quantidade/posição/unidade não são duplicadas no item. A origem por movimento é projeção imutável do fornecedor/documento do cabeçalho, preservando consultas anteriores por fornecedor. Não agrupar, alterar ou migrar automaticamente entradas antigas. Movimentações avulsas e seus contratos anteriores permanecem disponíveis.

Novas entradas pelo estoque e pelo apoio à OP usam **Nova entrada → Conferir entrada → Confirmar recebimento**. A consulta abre a lista de recebimentos; os detalhes reúnem todos os itens. Correções usam estorno por item e preservam o cabeçalho; situação deriva dos estornos vigentes. Detalhes de um movimento permitem voltar ao recebimento, inclusive a partir de seu estorno. Não implementa importação de XML, apuração/emissão fiscal, pedido de compra ou contas a pagar.

Adequação visual de 24/11/2026: entrada avulsa ou vinculada a Compras conserva o mesmo contrato de recebimento; resumo apresenta linhas, materiais distintos e quantidades agrupadas por unidade base. Saldo pendente de compra é exibido por item e parcelas do mesmo item são somadas na prévia de excesso, sem prometer disponibilidade futura. Documento permanece opcional; conferência quantitativa não representa aprovação de qualidade. Padrão e interação em [Interface](../arquitetura/interface.md); vínculo comercial na evolução de [Compras](compras.md).

Detalhes do recebimento adequados em 24/11: situação deriva das quantidades estornadas, com recebido/estornado/líquido por item e unidade. Histórico consulta a confirmação do cabeçalho e os movimentos compensatórios ligados às entradas deste recebimento, com paginação, na mesma leitura consistente dos itens. Não grava novo histórico nem muda os contratos de recebimento/estorno. Pedido de origem mantém consulta/autorização própria de Compras para mostrar o saldo atual; totais deste recebimento não substituem saldo disponível, qualidade ou situação fiscal.

## Saldo no extrato — 17/11/2026

O extrato apresenta **Saldo físico** ao lado de Quantidade: saldo acumulado após cada movimento na posição completa (empresa/unidade, depósito, produto, lote e endereço), somando entradas e subtraindo saídas, inclusive movimentos compensatórios de estorno, transferência e produção. Não representa o disponível nem desconta reservas/bloqueios. A ordenação histórica usa instante UTC e ID como desempate; a tela continua exibindo os movimentos mais recentes primeiro.

O acumulado considera todo o histórico da posição antes da paginação e do filtro por fornecedor. Depósito/produto podem restringir posições completas; filtrar fornecedor limita as linhas exibidas, sem transformar seu saldo em um rateio por fornecedor. A consulta exige `estoque.consultar` e restringe empresa/unidade antes do cálculo. Não altera movimentos ou saldos persistidos.

Verificação local: build Release sem avisos/erros e 15 testes aprovados com PostgreSQL isolado e integração HTTP, incluindo continuidade entre páginas, entradas/saídas, separação por lote e filtro por fornecedor sem perder movimentos anteriores. Chrome conferiu a coluna ao lado da quantidade, alinhamento e valores em 1440 e 390 px, sem transbordamento da página. Prontidão HTTP 200; nenhuma alteração em movimentos reais. Revisão humana permanece pendente.

## Produção configurada — 17/11/2026

No novo fluxo, a liberação empenha a composição da OP na unidade autorizada, reduzindo o livre sem alterar o físico. O andamento baixa o real e o empenho da própria etapa/posição na mesma transação. Conclusão de etapa e encerramento/cancelamento conciliam sobras. Regras e compatibilidade em [produção](producao.md#fluxo-vigente-autorizado--17112026).

Entrada com exigência de qualidade aumenta `saldo_atual` e `saldo_bloqueado` pela parcela produzida. A aprovação reduz somente o bloqueado da respectiva entrada; não muda físico, não libera outras parcelas e não substitui a liberação/validade do lote. O bloqueado total soma segregações logísticas e pendências não estornadas em `est.producao_qualidade`, pelas posições dos movimentos de entrada. Reconciliação deve considerar ambas as origens. Histórico imutável em `est.producao_qualidade_eventos`; estorno compensa a entrada e remove seu bloqueio restante atomicamente. A baixa livre existente impede uso/transferência/reserva dessas quantidades.

### Política de Baixa de Estoque e Controle de Concorrência
O modelo de saldo considera a chave composta completa da posição física (`empresa_id`, `deposito_id`, `produto_id`, `lote_id`, `endereco_id`), protegida por invariantes no banco (`NOT NULL` e `CHECK (saldo_atual >= 0)` quando o estoque negativo for proibido).

* **Prevenção de Deadlocks:** Quando uma operação consumir múltiplos insumos simultaneamente, os itens devem ser ordenados de forma determinística antes da execução dos bloqueios ou atualizações, reduzindo o risco de deadlocks. A ordem global é a chave completa (`empresa_id`, `deposito_id`, `produto_id`, `lote_id`, `endereco_id`) e deve ser seguida por todos os caminhos de escrita. Outras entidades bloqueadas seguem uma hierarquia comum documentada; deadlocks ainda exigem tratamento.
* **Escolha do Mecanismo de Bloqueio:**
  * **Atualização Condicional Atômica (Preferencial para baixas diretas):** Quando basta garantir que há saldo suficiente no momento do desconto, utiliza-se um único `UPDATE` atômico sem leitura prévia bloqueante.
  * **Leitura com `FOR UPDATE` (Para regras complexas):** Utilizada quando o sistema precisa ler o registro do lote, validar status de qualidade, data de validade ou calcular rateios antes de decidir quanto baixar dentro da transação.

#### Exemplo de Baixa Atômica Segura (SQL Puro + Dapper)
A instrução exige quantidade estritamente positiva (`@Qtd > 0`) e valida o saldo na própria cláusula `WHERE` utilizando a chave completa da posição de estoque:

```sql
UPDATE est.saldos_estoque
SET
    saldo_atual = saldo_atual - @Qtd,
    ultima_movimentacao_utc = NOW()
WHERE empresa_id = @EmpresaId
  AND deposito_id = @DepositoId
  AND produto_id = @ProdutoId
  AND lote_id = @LoteId
  AND endereco_id = @EnderecoId
  AND @Qtd > 0
  AND saldo_atual >= @Qtd;
```

* **Tratamento no C#:** Validar a quantidade antes da escrita. `ExecuteAsync` deve retornar exatamente uma linha afetada. Zero linhas provoca rollback e indica posição indisponível ou saldo insuficiente; uma consulta posterior auxilia o diagnóstico, mas não reconstitui com certeza o estado no instante da tentativa. Mais de uma linha é violação de integridade: provocar rollback e alerta operacional.

## Modelo de Estoque e Rastreabilidade

* **Posição Única:** `UNIQUE (empresa_id, deposito_id, produto_id, lote_id, endereco_id)`, com todas as dimensões `NOT NULL`. Produtos sem controle de lote usam registro explícito de lote não controlado, restrito à empresa e produto; depósitos sem endereçamento usam endereço padrão válido.
* **Integridade Relacional:** Chaves estrangeiras asseguram que depósito, endereço, produto e lote pertençam às dimensões e à empresa corretas. A validação na aplicação complementa essas constraints.
* **Movimentos e Saldos:** Cada entrada, saída, etapa de transferência ou estorno gera movimentos imutáveis; saldo e movimento mudam na mesma transação. Em transferências entre unidades, a atomicidade é por etapa: origem → trânsito na expedição e trânsito → destino no recebimento, conforme o fluxo abaixo. Reconciliação compara movimentos com saldos e alerta divergências, sem correções silenciosas.
* **Reservas e bloqueios:** `saldo_atual` é quantidade física; `saldo_reservado` representa compromissos ativos e `saldo_bloqueado` representa quantidade segregada indisponível. Disponibilidade é `saldo_atual - saldo_reservado - saldo_bloqueado`. Os três campos são `NOT NULL` e não negativos, com `CHECK (saldo_reservado + saldo_bloqueado <= saldo_atual)`. Quantidade bloqueada não pode ser reservada e bloqueio sobre quantidade já reservada exige tratar o compromisso explicitamente; não somar duas restrições sobre a mesma quantidade. Estoque negativo é proibido nesta versão.
* **Consumo Reservado:** O exemplo SQL deste documento aplica-se a posições sem reservas ou bloqueios. Uma baixa livre exige `saldo_atual - saldo_reservado - saldo_bloqueado >= @Qtd`; consumir reserva exige validar seu vínculo e reduzir saldo físico e reservado na mesma transação. A constraint impede invadir reservas/bloqueios, mas não substitui a regra explícita do caso de uso.
* **Precisão:** Quantidades usam `numeric(20,6)` no PostgreSQL e `decimal` em C#. Cada produto tem unidade base e regras de conversão e arredondamento. Fatores aplicados são preservados no movimento. Valores monetários também usam decimal, com escala e arredondamento definidos pelo processo financeiro.
* **Estornos:** Desfazem total ou parcialmente os efeitos de uma movimentação, independentemente do motivo. Não pressupõem erro no movimento ou no saldo anterior; a reversão do saldo é consequência do desfazimento. Não editar ou apagar o movimento original. Registrar movimento compensatório vinculado à origem, com motivo, executor e chave idempotente. Validar saldo, reservas e limite já estornado na mesma transação.
* **Genealogia:** O apontamento vincula ordem, operação, lotes consumidos, lote produzido, quantidades, perdas, unidade, executor e instante. Qualidade e validade são verificadas sob o [contrato transacional](../arquitetura/dados-e-transacoes.md#contrato-transacional-e-retentativas).

Baixas e estornos também seguem [idempotência e transações](../arquitetura/dados-e-transacoes.md).

## Transferências entre unidades — decisão de 15/11/2026

O usuário confirmou que a saída física da mercadoria exige expedição, manutenção em trânsito e recebimento separado para controle. Aplica-se a matriz/filiais da mesma empresa. Não creditar automaticamente o estoque disponível do destino ao expedir. O contrato está implementado na ERP-035 conforme a seção de entrega abaixo, com validação humana pendente.

| Etapa | Confirmação e efeito |
| --- | --- |
| Expedição | A origem confirma a saída física: reduz sua quantidade física e registra a mesma quantidade em trânsito, vinculada à transferência e às dimensões de origem/destino. |
| Em trânsito | Quantidade continua rastreável no patrimônio de estoque da empresa, apresentada separadamente dos depósitos físicos e sem disponibilidade para consumo na origem ou no destino. |
| Recebimento | O destino confirma a chegada/conferência: reduz o trânsito e registra a quantidade recebida no depósito/endereço de destino, preservando produto, lote e unidade. A liberação para uso respeita eventuais controles de qualidade aplicáveis. |

Preparar uma transferência ou separar mercadoria não prova saída física nem autoriza creditar o destino. A eventual reserva durante a preparação precisa de regra própria; não criar essa baixa antecipadamente.

### Invariantes e responsabilidades

* Cada etapa confirmada é um caso de uso curto, com efeitos de estoque, movimento, atualização da transferência, auditoria e idempotência na mesma transação. Não manter uma transação de banco aberta durante o transporte. Repetição de expedição ou recebimento não duplica efeitos, inclusive sob concorrência.
* Expedição exige permissão na origem; recebimento exige permissão no destino. Não exigir que o recebedor possa operar a origem nem que o expedidor possa operar o destino. O vínculo entre unidades da mesma empresa e os recursos envolvidos é validado pela aplicação e pelo banco. Consultas ao trânsito são limitadas às unidades autorizadas e aos dados necessários à operação.
* Trânsito deve ser representado explicitamente pelo módulo Estoque, vinculado à transferência e seus itens. A modelagem física será definida antes da migration; não inserir uma posição transitória como se fosse saldo disponível de um depósito operacional. Relatórios distinguem estoque físico por unidade, trânsito e consolidado, sem somar a mesma quantidade duas vezes.
* Sem devoluções/perdas, a quantidade expedida de cada item corresponde ao recebido mais o ainda em trânsito. Nenhum recebimento pode ultrapassar a quantidade pendente nem trocar produto/lote silenciosamente. Recebimentos parciais são obrigatórios no escopo: o restante não recebido continua em trânsito ou em pendência logística explicitamente localizada, e a transferência não pode ser encerrada como totalmente recebida.
* Divergência, avaria, recusa ou extravio não podem desaparecer por baixa automática do trânsito. Registrar a ocorrência e exigir uma destinação explícita, autorizada e auditada, preservando reconciliação de quantidades.
* Antes da expedição, um cancelamento não movimenta mercadoria que ainda está na origem; eventual reserva segue sua liberação própria. Depois da saída física, cancelar ou estornar não pode fazer a mercadoria reaparecer na origem sem representar seu retorno ou a correção efetiva do lançamento. Preservar movimentos e vínculos compensatórios.

### Recebimentos parciais, avarias e recusas

Em 15/11/2026, o usuário confirmou os três cenários como necessários. Devem fazer parte do aceite das transferências, e não ficar como melhoria opcional posterior. As regras de integridade abaixo orientam a implementação; responsáveis e procedimentos físicos específicos ainda precisam de refinamento.

* **Parciais:** uma expedição admite várias conferências/recebimentos, cada uma com identificador próprio, itens, quantidades e executor. Preservar a ligação com a expedição e o histórico de cada confirmação. O encerramento é calculado a partir das quantidades e das pendências resolvidas, não somente de um status editável.
* **Avarias:** registrar a quantidade afetada e a ocorrência. Se a mercadoria foi fisicamente acolhida no destino, ela deixa o trânsito e passa a estoque físico bloqueado/segregado, sem disponibilidade para reserva ou consumo. Se não foi acolhida, manter localização/custódia e pendência logística explícitas. Avaria não significa perda definitiva, descarte ou devolução automática.
* **Recusas:** admitir recusa total ou de parte da quantidade conferida, com motivo e responsável. Recusa não gera entrada disponível no destino nem devolve saldo automaticamente à origem. Registrar onde a mercadoria está e quem a mantém sob custódia; encaminhar para retorno, nova entrega ou outra destinação autorizada conforme o processo definido. Mercadoria já acolhida no destino não pode continuar representada como se estivesse a caminho dele.
* **Retorno:** quando a destinação for devolver à origem, acompanhar o retorno separadamente e confirmar sua recepção física antes de disponibilizar saldo na origem. Não tratar recusa como simples estorno de todo o transporte. Preservar vínculos entre expedição, conferência, ocorrência e movimentos de retorno.
* **Sem dupla contagem:** quantidade avariada é uma classificação de quantidade física ou em pendência, não um saldo adicional. Da mesma forma, recusada não é sinônimo de devolvida. Cada quantidade precisa estar em uma única localização/situação física no consolidado, embora mantenha histórico de ocorrências e decisões.
* **Bloqueio por quantidade:** a estrutura separa quantidade disponível e quantidade bloqueada/segregada, inclusive quando pertencem ao mesmo produto e lote. Não depender apenas de uma flag global de lote para representar avaria parcial. A migration 005 mantém a chave física e acrescenta o campo `saldo_bloqueado`, disjunto das reservas; a quantidade bloqueada participa do físico, mas não da disponibilidade. Liberação e retorno nas transferências possuem casos de uso próprios na ERP-035. Descarte e perda definitiva continuam fora desta entrega. O escopo mínimo protege o estoque sem antecipar um módulo completo de inspeções de Qualidade.

Exemplo de reconciliação sem perda: de 100 peças expedidas, 70 acolhidas e liberadas, 10 acolhidas avariadas e 20 recusadas ainda sem retorno confirmado representam 70 disponíveis, 10 bloqueadas no destino e 20 em pendência logística com localização/custódia registrada. As 20 não ficam disponíveis na origem nem no destino; as 10 não continuam em trânsito e não são contadas novamente como um saldo de avaria. Receber outra parcela ou resolver uma ocorrência precisa ser seguro contra reenvio e concorrência, como as demais etapas.

### Limites e evolução dos procedimentos

Cada expedição confirma um produto/lote e uma quantidade na unidade base. Saídas posteriores geram novas expedições com referência operacional; não há documento agrupador de múltiplos itens ou preparação/reserva automática. Quantidade não chegada permanece em trânsito; sobra não pode ser recebida acima do pendente. Não registrar perda ou descarte automaticamente. Validar com a operação os locais reais, responsáveis, prazos de trânsito, critérios da avaliação e documentos operacionais/fiscais antes do uso real. A aplicação registra custódia e decisões, sem substituir esses procedimentos.

Transferências entre depósitos da mesma unidade exigem definição específica sobre necessidade de expedição/recebimento; a decisão acima não autoriza generalizar movimentação instantânea para todas as situações. Operações entre empresas distintas permanecem fora deste fluxo.

## Primeiro incremento da Sprint 03 — entradas e saídas

`StockMovementService` é proprietário de `est.saldos_estoque` e `est.movimentos`, criados pela migration 005. Permissões separadas: `estoque.consultar` para opções/saldos/extrato e `estoque.movimentar` para entradas/saídas. A tela `/estoque` abre em consulta e exige essa permissão; Nova movimentação abre o formulário somente a quem pode movimentar, inclusive em acesso direto. Para operar pela tela, conceder ambas as permissões. Confirmar/cancelar retorna à consulta com os filtros de origem. As consultas permitem filtros de produto/depósito e páginas de 50 registros, com autorização por empresa e estabelecimento. Recursos de outras unidades não aparecem nos seletores.

* Operação registra uma posição por submissão, quantidade positiva de até seis casas decimais e motivo de até 300 caracteres. O campo HTML numérico transmite ponto decimal; seu binder usa cultura invariável e não aceita agrupadores, evitando interpretar `9.5` como `95` em Windows pt-BR, inclusive em reenvios. Nesta fatia, a quantidade está sempre na unidade base do produto, com fator 1 preservado no movimento. Conversões, movimentos com múltiplas linhas, reservas, estornos e transferências logísticas não são oferecidos por este formulário.
* Produtos sem controle de lote e depósitos sem endereço usam os registros padrão já existentes quando o campo correspondente não é informado. Em posições controladas, exigir lote/endereço explícitos e pertencentes às dimensões corretas. Novos movimentos exigem todos os cadastros envolvidos ativos, verificados sob locks compartilhados; reenvio de operação confirmada pode recuperar seu resultado mesmo após inativação cadastral, desde que mantenha autorização e vínculo do recurso.
* Entradas usam upsert atômico; saídas usam atualização condicional do disponível. Saldo, movimento, auditoria e idempotência confirmam juntos. Movimentos e registros idempotentes são imutáveis para a credencial da aplicação. Posições zeradas são preservadas para referência histórica. A migration não concede permissões de estoque a contas existentes; o bootstrap de desenvolvimento concede apenas ao administrador local conhecido, na matriz local.
* A chave da operação nasce no GET do formulário e é mantida no POST e em erros. Duas submissões iguais recuperam o mesmo movimento, sem segunda auditoria de sucesso. A representação canônica v1 inclui empresa, unidade, tipo, IDs solicitados, quantidade decimal invariável e motivo normalizado; decimais como `1` e `1.000000` equivalem. Alterar os dados com a mesma chave gera conflito. Uma operação revertida não deixa chave ocupada.
* Em erro de banco/conexão, a tela trata o resultado como não confirmado: mantém a chave e os dados em um formulário de reenvio, sem gerar automaticamente uma nova operação ou oferecer edição nessa tela. O próximo envio recupera o resultado confirmado ou executa a tentativa revertida. Não existe repetição automática de falha de conexão no commit.

### Dados pessoais neste incremento

Executor é referenciado por UUID; nome/login não são copiados ao movimento. Motivo é texto livre operacional: orientar minimização, restringir leitura a quem consulta estoque da unidade e não copiar seu conteúdo para logs/auditoria/idempotência. A chave idempotente armazena hash e ID do resultado, sem payload completo. Hash e referências continuam sujeitos à política de dados; conservar deduplicação e rastreabilidade não define prazo ilimitado para conteúdo pessoal. Bases legais, retenção e atendimento ao titular continuam conforme [privacidade](../arquitetura/privacidade.md), sem procedimentos presumidos como concluídos. Usar dados sintéticos na validação local.

Reservas manuais, consumo/liberação e estornos estão implementados na ERP-033 conforme o contrato adiante. A ERP-035 acrescenta trânsito próprio, avarias e liberação por quantidade nas transferências; não há manutenção genérica de bloqueios fora desse fluxo.

## Reservas manuais e estornos — ERP-033

Escopo selecionado em 15/11/2026: reserva manual de uma posição na unidade base, vinculada ao usuário autenticado e a uma referência operacional de até 80 caracteres. O vínculo com ordem de produção não é simulado por texto livre; será estruturado quando existir esse módulo. Criar, liberar e consumir exige `estoque.reservar`; consumir também exige `estoque.movimentar`. O titular vem da identidade autenticada, nunca do formulário. Nesta fatia, cada usuário consulta e opera suas próprias reservas; supervisão/transferência de titularidade ficam fora do escopo até definição de negócio.

Reserva reduz disponível sem mudar físico; liberar devolve disponibilidade, sem entrada de mercadoria. Consumo reduz físico e reservado juntos, respeitando o remanescente daquela reserva. Admitir liberação e consumo parciais; os acumulados não ultrapassam a quantidade inicialmente reservada. Preservar eventos de criação, liberação, consumo e reversão, sem apagar histórico. Cadastros inativos impedem novas reservas/consumos, mas não a liberação de compromisso já existente.

Estorno exige `estoque.estornar`, motivo e quantidade positiva, permite parcelas até o total ainda não estornado e gera movimento oposto na mesma posição/unidade. A origem permanece imutável; não estornar um movimento que já é compensatório. Estornar entrada exige disponibilidade para retirar a quantidade, sem invadir bloqueios/reservas. Estornar saída livre repõe físico disponível. Estornar consumo reservado repõe físico E reservado e reabre o compromisso do mesmo titular, sem disponibilizá-lo livremente; liberação posterior é uma ação própria do titular. O estorno pode atingir cadastro inativo, mantendo empresa/unidade autorizadas e todas as invariantes de saldo.

Todas essas ações usam chave idempotente própria, autorização da unidade/recurso antes de recuperar resultados e auditoria/eventos na mesma transação. Ações de reserva validam também o titular. A permissão de estorno autoriza desfazer os efeitos de movimentos da unidade, inclusive consumos de outros operadores, sempre restaurando o compromisso do titular original; não concede administração ou consumo de reservas alheias. Referência e motivo são dados operacionais com acesso restrito; orientar ausência de dados pessoais desnecessários, sem copiar nomes/logins, referência ou motivo para logs/payloads genéricos. IDs e hashes continuam sujeitos à política de privacidade já definida. Os procedimentos de destinação/retorno logístico da ERP-035 não são implementados por estorno contábil do estoque.

Migration 006 acrescenta reservas e eventos, vínculos de reserva/origem nos movimentos e controle separado de quantidade estornada. O movimento original permanece imutável; o controle mutável tem FK para sua quantidade original e constraint de limite. Reservas têm identidade, posição, titular e quantidade original imutáveis para o runtime; somente os acumulados de consumo/liberação são atualizados. Eventos continuam somente para inserção/consulta. Nenhuma permissão é concedida automaticamente pela migration.

Na interface, Minhas reservas abre em consulta e oferece criação, consumo/liberação parcial na linha conforme as permissões. Detalhes e Estornar aparecem no extrato; o estorno abre confirmação com motivo/quantidade e mostra os compensatórios vinculados. Resultados indefinidos preservam chave e dados em formulário de reenvio. A quantidade informada usa o mesmo binder invariável do fluxo inicial. Reservas/eventos e estornos são auditados sem serialização genérica de payload.

## Transferências implementadas — ERP-035

`StockTransferService` é proprietário das transferências, ocorrências e eventos da migration 007. A tela `/transferencias` abre em consulta e oferece Nova expedição, Detalhes e ações por etapa. O expedidor escolhe somente depósitos de outra unidade ativa da mesma empresa; esse seletor expõe apenas identificação de destino/endereço, nunca saldos de unidades não autorizadas. Produto, lote e unidade base são preservados. Origem e destino precisam ter cadastros ativos para nova expedição; a confirmação de uma chegada pode acolher material já em transporte mesmo após inativação do produto/lote; a seleção explícita da posição efetiva exige depósito/endereço ativos, permitindo escolher outro local válido da mesma unidade. Liberação para uso exige cadastros ativos.

Permissões próprias por unidade: `estoque.expedir` na origem; `estoque.receber` no destino para recebimento, avaria acolhida e recusa, e na origem para chegada do retorno; `estoque.destinar` no destino para nova entrega, saída de retorno e liberação de avaria, e na origem para liberar um retorno avaliado. Consultas e telas também exigem `estoque.consultar`. Não exigir acesso operacional à outra ponta. As novas permissões não são concedidas pela migration; o bootstrap concede somente ao administrador local conhecido na matriz local.

Cada comando recebe quantidade e motivo, usa chave idempotente própria e confirma acumulados, efeitos físicos, movimento/evento, ocorrência e auditoria na mesma transação. Na ordem de locks: autorização → recursos cadastrais compartilhados → chave idempotente → transferência → ocorrência → uma posição de saldo → movimento/evento/auditoria. Não há transação aberta durante o transporte. Eventos e identificação das transferências/ocorrências são imutáveis para o runtime; acumulados possuem constraints. Encerramento é calculado, sem botão para fechar pendências.

* **Receber:** acolhe uma parcela conferida, sai do trânsito de ida e entra no físico disponível do destino.
* **Avariar:** acolhe uma parcela no destino, reduz o trânsito e aumenta físico e bloqueado juntos. Uma ocorrência identifica a quantidade ainda segregada. Liberação parcial reduz somente o bloqueado, após avaliação autorizada; retorno parcial reduz físico e bloqueado e abre trânsito de retorno.
* **Recusar:** sai do trânsito de ida e passa a pendência logística própria. Exige localização de até 120 caracteres e custódia operacional `DESTINO` ou `TRANSPORTADOR`. Não gera entrada em depósito. Cada ocorrência é destinada separadamente, inclusive em parcelas: nova entrega reabre trânsito de ida; expedir retorno abre trânsito de retorno, sem repor a origem.
* **Receber retorno:** a origem confirma a chegada e reduz o trânsito de retorno. O material entra no físico **bloqueado** da posição original. Cada chegada cria ocorrência própria, cuja avaliação/liberação exige `estoque.destinar` na origem. Não presumir que a avaria desapareceu durante o transporte. Não há descarte, perda definitiva ou reexpedição de retorno ainda bloqueado nesta fatia; a pendência continua visível até avaliação/liberação.

Para uma transferência, `ida = expedida + reentregue - recebida - avariada - recusada`; `recusa pendente = recusada - reentregue - retorno de recusa`; `retorno em trânsito = retorno de recusa + retorno de avaria - retornada`. Avaria acolhida e retorno recebido já integram o físico bloqueado, não um saldo adicional. O consolidado conservado é a soma do físico nos depósitos com ida, recusa pendente e retorno em trânsito. Para determinar conclusão, também devem ser zero as avarias e os retornos ainda bloqueados vinculados à transferência.

Movimentos logísticos têm `transferencia_id` e não admitem estorno isolado pelo serviço genérico: desfazer só uma saída/entrada deixaria trânsito e custódia inconsistentes. Detalhes do movimento oferece o vínculo à transferência; utilizar seus procedimentos de chegada, ocorrência, nova entrega e retorno. Essa restrição não altera o conceito de estorno de movimentos comuns nem implementa cancelamento de venda/fiscal.

Motivo, referência e localização são textos operacionais, sem nomes/documentos pessoais desnecessários; custódia é categoria de responsabilidade, sem cadastro de pessoa/transportadora. Executor é UUID da identidade. Idempotência guarda hash e UUID de resultado, e auditoria somente metadados tipados; não copiar textos para logs. Retenção e destinação seguem [privacidade](../arquitetura/privacidade.md).

## Validade e qualidade integral do lote — 16/11/2026

Por solicitação do usuário, o cadastro foi ampliado com datas/origem e qualidade, com novos lotes iniciando **Liberados**. Cadastro e campos em [cadastros](cadastros.md#evolução-do-lote--16112026). A qualidade é integral e compartilhada por empresa/produto/lote: `L` Liberado, `Q` Em quarentena, `B` Bloqueado e `R` Reprovado. Não confundir esse impedimento com `saldo_bloqueado`, que identifica apenas uma parcela fisicamente segregada por ocorrência logística.

Um lote está apto quando está liberado e sua validade é nula ou igual/posterior à data corrente de **America/Sao_Paulo**. Validade é inclusiva até o fim do dia informado. Datas são opcionais nesta etapa; a necessidade de exigir validade por produto e eventual parametrização do fuso por empresa seguem evolução própria. Sem informação de validade, o sistema não presume uma data nem comprova prazo ilimitado.

Saída livre, nova reserva, consumo reservado e nova expedição exigem lote apto. Liberação de avaria/retorno para uso também exige aptidão, além das permissões e limites da ocorrência. Entrada e chegada física podem continuar registrando material vencido ou interditado; a restrição do lote mantém seu disponível para uso em zero. Recebimentos de transferências já expedidas não são impedidos por bloqueio posterior. Liberação de reserva e estorno continuam possíveis para preservar compromissos/histórico, sempre com autorização e invariantes anteriores.

Interditar não movimenta nem apaga físico, reservas ou bloqueios por parcela. Reservas existentes continuam identificadas, mas não podem ser consumidas enquanto o lote não estiver apto. A disponibilidade quantitativa continua `físico - reservado - bloqueado por parcela`; o **disponível para uso** exibido é essa quantidade quando o lote está apto, e zero quando vencido ou sem liberação. A tela mostra qualidade/validade junto à posição para explicar a diferença. Liberar a qualidade não remove bloqueio de uma parcela nem estende validade vencida.

`StockPositionResolver` lê estado/datas sob `FOR SHARE OF l`, mantido até o commit de cada caso de uso; qualidade e edição cadastral adquirem lock incompatível do mesmo lote. Autorizar/reivindicar a chave precede `FOR UPDATE` na transição de qualidade; então reler estado e validar versão. Assim, o consumo que adquirir o lock depois de uma interdição confirmada não pode validar um estado antigo. Replay de comando confirmado verifica autorização/recurso antes de devolver o resultado, sem exigir que a aptidão atual permita inventar uma nova execução.

Alterações de qualidade registram motivo, anterior/novo, executor, versão e evento imutável, junto à auditoria/idempotência. Não serializar textos do cadastro para logs ou resultados idempotentes. Não há baixa automática de material reprovado, descarte ou inspeção completa. O processo de produção ainda terá de usar os contratos e ampliar testes de interdição no apontamento da ERP-044.

## Seleção de unidade de destino — correção de 16/11/2026

### Destino previsto e recebimento efetivo — evolução autorizada

A expedição informa unidade e depósito previstos. O endereço de destino é sugestão opcional, mesmo em depósito endereçado. Não criar saldo nem atribuir endereço fictício durante o trânsito. O recebedor autorizado confirma o depósito e o endereço efetivos dentro da unidade de destino, podendo divergir da previsão sem alterar a unidade. Produto, lote e unidade base continuam os da expedição. Receber/Avariar exigem posição válida; endereço é obrigatório se o depósito efetivo tiver controle. Recusa, sem acolhimento físico, não exige posição de estoque.

Cada confirmação conserva sua posição efetiva no evento imutável; parcelas podem entrar em posições diferentes. Avaria acolhida registra também a posição imutável da ocorrência, de onde futuras liberações/retornos devem retirar o bloqueio. Retorno à origem mantém sua posição original e ocorrência de bloqueio de retorno. Nunca usar o depósito previsto para liberar uma avaria que entrou em outro local. Migração preserva previsão e rastreia posições históricas pelos movimentos/ocorrências já existentes, sem reescrever saldos ou inventar outro recebimento. Contratos antigos sem novos campos preservam a assinatura idempotente v1; confirmação com posição explícita usa v2. Efeitos, eventos, auditoria e deduplicação permanecem atômicos, com autorização da ponta antes do replay.

Correção de seleção de posições em 16/11/2026: a expedição informa ao formulário o controle de lote do produto e o controle de endereçamento de ambos os depósitos. Na origem e na posição efetiva do recebimento, quando houver controle, o seletor pede lote/endereço explicitamente e o navegador exige preenchimento; o endereço previsto da expedição permanece opcional. “Automático” vale somente quando não existe o respectivo controle. Não escolher uma posição automaticamente só porque há um endereço cadastrado. Sem endereço ativo, orientar cadastrar/ativar na unidade correta. Validação no servidor continua obrigatória, identifica Origem da transferência/Recebimento efetivo e informa especificamente lote/endereço faltante, conservando a chave do formulário e sem criar efeitos em uma rejeição.

A evolução de destino previsto/efetivo substitui a exigência anterior de endereço no destino da expedição. Conferir os cenários atualizados no [roteiro de estoque](../validacao/estoque.md); aceite humano permanece pendente.

Unidades de destino são consultadas diretamente entre os outros estabelecimentos ativos da mesma empresa, independentemente de terem depósitos. Não derivar essa lista dos depósitos: isso ocultava filiais recém-criadas. Exibir código/nome e indicar quando não houver depósito ativo. Depósitos/endereços permanecem restritos à unidade escolhida e às situações ativas. Expedição continua exigindo depósito válido; não criar depósito fictício ou conceder acesso à filial ao listá-la. A consulta mínima de destino exige `estoque.expedir` na origem, preservando o isolamento empresarial e as validações transacionais. Para preparar o destino, manter um depósito na filial com permissão cadastral explícita.

Verificação local: compilação Release sem avisos/erros e suíte completa PostgreSQL/HTTP aprovadas (14 testes). Cenários cobrem filial sem depósito, depósito inativo/reativado, filial inativa, origem e outra empresa excluídas e ausência de concessão automática. Conferência no Chrome com dados sintéticos validou seleção de filial sem depósito, aviso visível, ausência de depósitos de outra unidade e recuperação do seletor ao escolher destino preparado. Host atualizado e prontidão HTTP 200; aceite humano pendente.


## Empenhos da produção

O saldo reservado inclui empenhos explícitos de ordem/etapa, além das reservas manuais por titular. Físico permanece inalterado ao empenhar/liberar. Produção utiliza primeiro o aberto da própria etapa/posição ao consumir, com excedente limitado ao livre. Minhas reservas permanece exclusivo das reservas manuais; acompanhe empenhos e comparação previsto/realizado nos detalhes da ordem. Regras e preservação das ordens anteriores em [produção](producao.md#empenho-e-consumo-real-por-etapa--decisão-autorizada).
