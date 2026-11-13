# Sprint 03 — Estoque Confiável

**Estado:** Planejada · **Duração proposta:** 2 semanas · **Responsável/datas:** a definir antes do início.

**Objetivo:** movimentar e reservar estoque com integridade sob concorrência.

**Consultar:** [estoque](../../dominio/estoque.md), [dados e transações](../../arquitetura/dados-e-transacoes.md), [segurança](../../arquitetura/seguranca.md).

| ID / estado | Entrega | Dependência | Critério de aceite |
| --- | --- | --- | --- |
| ERP-031 · Planejado | Entrada, saída, transferência e consulta de posição/extrato | ERP-022, ERP-023; ERP-034 para aceite final | Movimentos e saldos confirmam juntos; chave completa identifica uma posição; falha intermediária reverte todas as alterações; telas exibem posição e histórico. |
| ERP-032 · Planejado | Baixa concorrente e proteção de saldo | ERP-031 | PostgreSQL real demonstra duas baixas disputando saldo, sem negativo; atualização afeta exatamente uma linha; ordem de locks e retentativas seguem o contrato; sem conexão paralela compartilhada. |
| ERP-033 · Planejado | Reservas e estorno de movimentação | ERP-031, ERP-032 | Reservar/liberar altera disponibilidade; consumo valida titularidade da reserva; estorno vincula origem e motivo; repetição ou estorno excessivo não duplica efeitos nem invade reserva alheia. |
| ERP-034 · Planejado | Idempotência compartilhada dos comandos críticos | ERP-023 | Reenvios sequenciais e simultâneos têm um efeito; hash divergente é rejeitado; rollback permite repetir a chave; resultado só é devolvido após verificar acesso; aplicar aos comandos desta sprint. |

**Saída:** demonstração de entrada → reserva → consumo → estorno, com evidências de concorrência e reenvio. ERP-031 pode iniciar com a estrutura transacional, mas só é concluído após integrar ERP-034.
