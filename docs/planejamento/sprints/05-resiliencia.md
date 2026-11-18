# Sprint 05 — Integrações e Resiliência

**Estado:** Implementada localmente, em validação · **Início autorizado:** 18/11/2026 · **Implementação:** Codex · **Revisão/aceite:** usuário, pendente · **Prazo:** não comprometido.

**Objetivo:** recuperar o fluxo de quedas, reenvios e falhas de entrega sem perder integridade.

**Consultar:** [eventos e outbox](../../arquitetura/visao-geral.md#fronteiras-modulares-e-eventos), [transações](../../arquitetura/dados-e-transacoes.md), [interface](../../arquitetura/interface.md), [segurança](../../arquitetura/seguranca.md).

| ID / estado | Entrega | Dependência | Critério de aceite |
| --- | --- | --- | --- |
| ERP-051 · Em validação | Worker outbox e visão de falhas | ERP-041, ERP-042 | Worker retoma após queda, respeita reivindicação temporária, retenta e permite reprocessar falhas; consumidor de teste deduplica o mesmo ID; cenário de envio seguido de queda demonstra duplicata sem duplicar efeito. |
| ERP-052 · Em validação | Reconexão e recuperação de commit incerto | ERP-012, ERP-034, ERP-042 | Falha induzida perto do commit resulta em consulta/reenvio da mesma chave; interface resolve resultado sem gerar nova operação; reconexão recarrega estado e não reaponta automaticamente. |
| ERP-053 · Em validação | API de apontamento e consulta para integração | ERP-042, ERP-021 | Contrato OpenAPI documenta idempotência e erros; bearer token e escopo de empresa são validados; UI e API reutilizam caso de uso; simulador prova sucesso, conflito e acesso negado. |

**Saída:** fluxo exercitado pela tela e API, com evidências de recuperação. Não exige conectar equipamento físico nesta sprint; esse trabalho depende do refinamento ERP-106.

## Execução autorizada — 18/11/2026

Branch curta parte da base local preservada, sem voltar a uma main anterior nem presumir integração/aceite das Sprints 02–04. Escopo: entrega pelo menos uma vez com reivindicação temporária, retentativas limitadas, consumidor local de teste com deduplicação e visão de falhas; consulta de operação e retomada da mesma chave; API v1 de consulta/apontamento pelos casos de uso existentes, com bearer, autorização de empresa/unidade e OpenAPI. Sem envios a destinatários externos ou implantação produtiva por esta autorização.

O consumidor local fica claramente identificado como simulador; seu recebimento não significa entrega a ERP/equipamento real. Autenticação externa é configurável por provedor OIDC; testes locais usam chave exclusiva e tokens sintéticos, sem endpoint público de emissão de senha/token. Perda aceitável de dados (RPO), metas de recuperação, políticas com o cliente e homologações anteriores continuam pendentes.

## Entrega local e evidências — 18/11/2026

- ERP-051: worker com reivindicação/vencimento, retentativas limitadas e histórico; receptor durável de teste deduplica evento/destino. Administração → Entregas da produção mostra referência da OP, situação, tentativas, falha e reprocessamento por versão. Os 13 eventos existentes no ambiente local foram recebidos pelo simulador sem criar movimentos/apontamentos.
- ERP-052: consulta autorizada de comprovante pela chave original para Estoque/Produção. Reconexão/restauração consultam sem POST; confirmação encontrada oferece o resultado e impede novo envio. Proxy de teste corta a resposta após commit real, consulta encontra o comprovante e reenvio confirma exatamente um apontamento. Rollback continua sem comprovante. Reservas respeitam titularidade.
- ERP-053: API v1 consulta/início/conclusão/apontamento reutiliza os serviços existentes, com JWT RS256, perfil por empresa/unidade e permissões/responsabilidade atuais. Telas de autorização/revogação, simulador local protegido e OpenAPI externo separado do contrato interno.

Build Release sem avisos/erros; **25/25 testes aprovados**, PostgreSQL nativo descartável e host HTTP real, rodada final de aproximadamente **3 min 58 s**. Registro local: `output/sprint05/test-results/sprint05-final-serial.trx`. Testes grandes compartilham coleção sequencial no mesmo cluster; disputas explícitas internas continuam concorrentes. Execução isolada de estoque também aprovada. Detalhes dos cenários no [roteiro de revisão](../../validacao/integracoes-e-resiliencia.md).

Chrome isolado em 1440/390 px: telas administrativas, preservação de campos/UUID, consulta indisponível, retomada por leitura, confirmação e limpeza do rascunho correspondente aprovadas, sem exceções JavaScript e sem POST de negócio. Capturas/roteiro em `output/sprint05/`, fora do Git. JSON/OpenAPI e referências locais conferidos; consulta NuGet não reportou vulnerabilidades conhecidas, inclusive transitivas.

Migrations 020/021 aditivas aplicadas localmente, após cópia e restauração verificadas. Novo ensaio: **51 tabelas/340 registros, 2,36 s** para restaurar/conferir, com assinaturas iguais e banco temporário removido. [Relato e limites](../../operacao/ensaio-recuperacao.md). A interrupção posterior do PostgreSQL exigiu recuperação automática do cluster e repetição da suíte com prontidão restabelecida; não foi convertida em meta de RPO/RTO.

Branch `codex/sprint-05-resiliencia`, commits locais separados de implementação/documentação. Sem merge, publicação ou aceite humano presumido. Provedor OIDC produtivo, consumidor externo/equipamento, homologações anteriores e liberação do piloto permanecem pendentes; o RPO continua explicitamente para definição posterior.
