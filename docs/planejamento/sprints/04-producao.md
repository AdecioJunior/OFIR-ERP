# Sprint 04 — Apontamento de Produção

**Estado:** Fluxo interno atual validado funcionalmente pelo usuário em 23/11/2026; integração/fechamento em seus marcos próprios · **Duração proposta:** hipótese inicial de 2 semanas, sem prazo comprometido · **Implementação:** Codex · **Revisão/aceite funcional:** usuário, recebido em 23/11/2026 · **Término:** não estimado.

## Validação funcional recebida — 23/11/2026

O usuário declarou validado o item 1 da revisão de evolução: fluxos atuais de cadastros, acessos, estoque e produção por OP direta, incluindo materiais, apontamentos, perdas, qualidade e estornos implementados. Este é o aceite funcional do usuário para a base existente; não foi gerada uma nova execução de roteiro/testes por essa declaração. Substitui a pendência de validação funcional desses fluxos nos registros anteriores. Integração/revisão de código e a decisão de uso industrial continuam nos seus marcos próprios; funcionalidades futuras não estão incluídas.

**Objetivo:** completar um fluxo de produção do piloto através dos contratos dos módulos.

**Resumo histórico de 17/11/2026 (aceite funcional atualizado acima):** fluxo configurado local com empenho na liberação, consumo real por fase, parciais, processadas/aprovadas/perdas com motivo, entrada conforme a fase e aprovação quantitativa quando exigida. Fases sem controles concluem sem exigir quantidade. Conciliação de sobras, genealogia e estornos preservados. Ordens anteriores mantêm o modelo original. Paralelismo, retrabalho e terceirização não estão implementados; ERP-041 a ERP-044 e o aceite humano permanecem em validação. Regras em [produção](../../dominio/producao.md). Os textos datados abaixo registram o histórico, não substituem esse estado.

**Consultar:** [validação](../../validacao/primeiro-incremento.md), [visão geral](../../arquitetura/visao-geral.md), [estoque](../../dominio/estoque.md), [transações](../../arquitetura/dados-e-transacoes.md) e [segurança](../../arquitetura/seguranca.md).

| ID / estado | Entrega | Dependência | Critério de aceite |
| --- | --- | --- | --- |
| ERP-041 · Validado funcionalmente em 23/11/2026 | Ordem mínima, insumos e comando de apontamento | ERP-013, ERP-031 a ERP-034 | Tela permite preparar/liberar ordem conforme regras refinadas e apontar quantidade; aplicação valida empresa/permissão e usa contratos internos; comando persiste mensagem outbox atomicamente, ainda sem exigir envio. |
| ERP-042 · Validado funcionalmente em 23/11/2026 | Consumo, produto acabado e genealogia atômicos | ERP-041 | Apontamento confirma consumo, entrada, vínculos de lotes, auditoria e outbox na mesma transação; falha após consumo parcial deixa todos os módulos sem efeitos parciais. |
| ERP-043 · Validado funcionalmente em 23/11/2026 | Consulta e estorno de apontamento | ERP-042 | Operador consulta a origem/destino dos lotes; estorno compensatório respeita limites e disponibilidade, preserva o original e não duplica em reenvio. |
| ERP-044 · Validado funcionalmente em 23/11/2026 | Interdição/liberação mínima e validação de lote | ERP-013, ERP-042 | Lote bloqueado ou vencido não é consumido; corrida entre interdição e consumo segue protocolo de locks; tela mostra impedimento. Escopo restrito ao piloto, sem módulo completo de inspeções. |

**Saída:** demonstração do apontamento completo e estorno, com rastreabilidade e falha induzida. Registrar regras de produção em documento de domínio próprio conforme forem refinadas, sem embuti-las no backlog.

## Refinamento Necessário

### Evolução de lotes antecipada — 16/11/2026

Usuário solicitou cadastro de lote mais completo e confirmou situação inicial Liberado, com bloqueio posterior. Foram antecipados metadados, validade e autorização integral do lote nos fluxos de estoque já existentes. Regras na fonte de [cadastros](../../dominio/cadastros.md#evolução-do-lote--16112026) e [estoque](../../dominio/estoque.md#validade-e-qualidade-integral-do-lote--16112026). Cadastro passa a consulta/inclusão/edição e qualidade/histórico com permissão própria. Não concluir ERP-044: integração com apontamento/genealogia, prova no fluxo produtivo e aceite humano continuam pendentes; não houve início presumido das ERP-041/042/043.

Evidências locais: migration 008, build Release sem avisos/erros e `Test-Local.ps1` aprovado em PostgreSQL descartável. `StockLotChecks` cobre qualidade/validade nos contratos existentes, autorização por empresa/unidade antes de replay, versão, permissão para corrigir datas, rollback de transição e disputa real entre interdição e consumo. `StockLotHttpChecks` cobre consulta antes da inclusão, persistência de metadados/datas, datas incoerentes, filtro, antiforgery, acesso apenas cadastral sem alterar qualidade, repetição, revogação e recuperação de formulário. A sondagem de concorrência renova a fotografia de estatísticas PostgreSQL a cada verificação para enxergar sessões nascidas durante a transação de teste.

Migration aplicada ao `ofir_dev`, bootstrap preservou senha/cadastros e concedeu qualidade só ao administrador local conhecido na matriz. Host reiniciado e conferência visual de consulta/edição/histórico em prévias sintéticas, sem criar lotes fictícios na base de uso. Manual operacional e PDF atualizados; [validação humana](../../validacao/estoque.md#lotes-ampliados--16112026) continua pendente. Não há nova CI publicada nesta evolução.

A ERP-041 deve considerar o [levantamento de fases, roteiros, postos e terceirização](../../dominio/producao.md), trazido pelo usuário em 14/11/2026. Refinar essas decisões na ERP-013 e reestimar o escopo antes da implementação; o protótipo atual não implementa esses cadastros.


## Execução autorizada — 16/11/2026

Responsável pela implementação: Codex, com revisão/aceite do usuário pendentes. Escopo selecionado: fases, postos habilitados, composição/roteiro versionado, ordem com cópia preservada, execução interna sequencial com responsáveis, apontamento parcial, consumo/entrada/genealogia/outbox atômicos na fase final e estorno do apontamento. Capacidade e datas de término não estimadas. Convenções iniciais em [produção](../../dominio/producao.md#início-autorizado-da-sprint-04--16112026). Não iniciar terceirização/perdas sem refinamento próprio.

A implementação utiliza o checkout atual com a base local das Sprints 02/03 ainda não integrada, preservando alterações existentes. Não criar branch a partir de main antiga perdendo essa base, nem pressupor fechamento/integração ou aceite das sprints anteriores. Regularização do versionamento segue pendente do fluxo de integração.


## Entrega técnica local — 16/11/2026

Migration 014 e módulo Produção implementados no fluxo interno selecionado: fases compartilhadas, postos por unidade/fases habilitadas, composição e roteiro versionado (rascunho/liberado), cópia na ordem e unidades preservadas, início/apontamentos parciais atribuídos à conta responsável, avanço sequencial, saldo/consumo/entrada/genealogia/outbox atômicos na fase final e estorno integral rastreável do último apontamento vigente, sem execução posterior. Alteração de responsável antes do início é auditada. Consultas abrem em lista com ação Novo e detalhes/edição na linha. O protótipo ERP-012 permanece separado.

Evidências: build Release sem avisos/erros, 15 testes aprovados em PostgreSQL real isolado e HTTP. `ProductionIntegrationTests`/`ProductionChecks` demonstram início/fases elegíveis, responsáveis distintos, cópia preservada, parciais, quantidade canônica, replay/conflito, corrida de apontamentos na mesma ordem e disputa de saldo entre duas ordens, lote interditado/vencido e interdição concorrente, falha após estoque/genealogia com rollback integral, estorno recusado por falta de produto, compensação e reconciliação. `ProductionHttpChecks` cobre cadastros, roteiro, liberação, ordem, execução final, consulta/genealogia e estorno pela mesma aplicação, permissões, isolamento de unidade e antiforgery. Chrome conferiu composição/etapas dinâmicas, posto por fase, endereços controlados e telas desktop/500 px em dados sintéticos.

Migration aplicada localmente e acesso habilitado somente ao administrador conhecido na matriz, com senha e cadastros preservados. Nenhuma ordem, fase, roteiro ou movimentação sintética criada no banco de uso. [Manual e roteiro de revisão](../../validacao/producao.md). Revisão humana, integração/versionamento e homologação industrial permanecem pendentes. Não marcar sprint concluída. Perdas, retrabalho, execução paralela e terceirização exigem refinamento próprio; outbox somente persistida, worker na Sprint 05.


## Evolução autorizada de consumo por etapa

Usuário confirmou ficha técnica com etapa de consumo por insumo, empenho explícito da ordem/etapa e comparação previsto/realizado. Migration 015 e contratos preservam ordens/versões existentes; novos roteiros selecionam etapa, apontamentos baixam o consumo real naquela fase e a final apenas acrescenta os efeitos de seus próprios insumos e entrada do produto. Gestão empenha/libera, operador utiliza o empenho da etapa/posição mais eventual excedente livre, e sobra ao concluir exige liberação explícita. Estorno recompõe consumo e empenhos vinculados. Regras completas em [produção](../../dominio/producao.md#empenho-e-consumo-real-por-etapa--decisão-autorizada). Aceite humano e fechamento da sprint permanecem pendentes.
