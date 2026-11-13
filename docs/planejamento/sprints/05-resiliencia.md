# Sprint 05 — Integrações e Resiliência

**Estado:** Planejada · **Duração proposta:** 2 semanas · **Responsável/datas:** a definir antes do início.

**Objetivo:** recuperar o fluxo de quedas, reenvios e falhas de entrega sem perder integridade.

**Consultar:** [eventos e outbox](../../arquitetura/visao-geral.md#fronteiras-modulares-e-eventos), [transações](../../arquitetura/dados-e-transacoes.md), [interface](../../arquitetura/interface.md), [segurança](../../arquitetura/seguranca.md).

| ID / estado | Entrega | Dependência | Critério de aceite |
| --- | --- | --- | --- |
| ERP-051 · Planejado | Worker outbox e visão de falhas | ERP-041, ERP-042 | Worker retoma após queda, respeita reivindicação temporária, retenta e permite reprocessar falhas; consumidor de teste deduplica o mesmo ID; cenário de envio seguido de queda demonstra duplicata sem duplicar efeito. |
| ERP-052 · Planejado | Reconexão e recuperação de commit incerto | ERP-012, ERP-034, ERP-042 | Falha induzida perto do commit resulta em consulta/reenvio da mesma chave; interface resolve resultado sem gerar nova operação; reconexão recarrega estado e não reaponta automaticamente. |
| ERP-053 · Planejado | API de apontamento e consulta para integração | ERP-042, ERP-021 | Contrato OpenAPI documenta idempotência e erros; bearer token e escopo de empresa são validados; UI e API reutilizam caso de uso; simulador prova sucesso, conflito e acesso negado. |

**Saída:** fluxo exercitado pela tela e API, com evidências de recuperação. Não exige conectar equipamento físico nesta sprint; esse trabalho depende do refinamento ERP-106.
