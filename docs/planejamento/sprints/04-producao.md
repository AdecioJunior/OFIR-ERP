# Sprint 04 — Apontamento de Produção

**Estado:** Planejada · **Duração proposta:** 2 semanas · **Responsável/datas:** a definir antes do início.

**Objetivo:** completar um fluxo de produção do piloto através dos contratos dos módulos.

**Consultar:** [validação](../../validacao/primeiro-incremento.md), [visão geral](../../arquitetura/visao-geral.md), [estoque](../../dominio/estoque.md), [transações](../../arquitetura/dados-e-transacoes.md) e [segurança](../../arquitetura/seguranca.md).

| ID / estado | Entrega | Dependência | Critério de aceite |
| --- | --- | --- | --- |
| ERP-041 · Planejado | Ordem mínima, insumos e comando de apontamento | ERP-013, ERP-031 a ERP-034 | Tela permite preparar/liberar ordem conforme regras refinadas e apontar quantidade; aplicação valida empresa/permissão e usa contratos internos; comando persiste mensagem outbox atomicamente, ainda sem exigir envio. |
| ERP-042 · Planejado | Consumo, produto acabado e genealogia atômicos | ERP-041 | Apontamento confirma consumo, entrada, vínculos de lotes, auditoria e outbox na mesma transação; falha após consumo parcial deixa todos os módulos sem efeitos parciais. |
| ERP-043 · Planejado | Consulta e estorno de apontamento | ERP-042 | Operador consulta a origem/destino dos lotes; estorno compensatório respeita limites e disponibilidade, preserva o original e não duplica em reenvio. |
| ERP-044 · Planejado | Interdição/liberação mínima e validação de lote | ERP-013, ERP-042 | Lote bloqueado ou vencido não é consumido; corrida entre interdição e consumo segue protocolo de locks; tela mostra impedimento. Escopo restrito ao piloto, sem módulo completo de inspeções. |

**Saída:** demonstração do apontamento completo e estorno, com rastreabilidade e falha induzida. Registrar regras de produção em documento de domínio próprio conforme forem refinadas, sem embuti-las no backlog.

## Refinamento Necessário

A ERP-041 deve considerar o [levantamento de fases, roteiros, postos e terceirização](../../dominio/producao.md), trazido pelo usuário em 14/11/2026. Refinar essas decisões na ERP-013 e reestimar o escopo antes da implementação; o protótipo atual não implementa esses cadastros.
