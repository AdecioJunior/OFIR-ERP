# Sprint 01 — Fundação e Descoberta

**Estado:** Planejada · **Duração proposta:** 2 semanas · **Responsável/datas:** a definir antes do início.

**Objetivo:** executar o host e reduzir os riscos de plataforma e operação na fábrica.

**Consultar:** [visão geral](../../arquitetura/visao-geral.md), [interface](../../arquitetura/interface.md), [operação](../../operacao/implantacao-e-recuperacao.md).

| ID / estado | Entrega | Dependência | Critério de aceite |
| --- | --- | --- | --- |
| ERP-011 · Planejado | Solução modular, host, PostgreSQL isolado, DbUp e CI inicial | Ambiente de desenvolvimento | Checkout limpo restaura e compila; versões fixadas; migrations criam banco vazio e reaplicação não duplica scripts; CI executa verificação básica e regra de dependências modulares; comandos reais documentados. |
| ERP-012 · Planejado | Protótipo Blazor/MudBlazor em terminal real | ERP-011; acesso à fábrica | Formulário demonstra entrada de dados, validação e reconexão; registrar rede, dispositivo e latência observada; classificar necessidade offline e decidir viabilidade antes de ampliar a UI. |
| ERP-013 · Planejado | Refinamento do piloto com a operação | Disponibilidade dos responsáveis do negócio | Definir um cenário de ordem/apontamento, regras de perdas, lotes, unidades, qualidade mínima e reservas; registrar decisões nas fontes de domínio; identificar usuário de aceite, carga esperada e metas de latência, RPO e RTO. |

**Saída:** demonstração do host, decisão sobre rede/interface e cenário de negócio definido para as próximas sprints. Falta de acesso ao terminal ou ao negócio é bloqueio explícito, não aceite presumido.
