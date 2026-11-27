# Versionamento e revisão

## Fluxo vigente — 17/11/2026

Usar branches curtas por mudança a partir da base atualizada, com prefixo `codex/` para este agente e `feat/` ou `fix/` para outras contribuições. Integrar por PR para `main`, com CI aprovada, revisão humana e pendências explícitas. Sprint é organização do backlog; não exige manter código acumulado por várias sprints numa branch longa.

A base local acumulada das Sprints 02/03/04 foi preservada em `codex/foundry-alignment`, commit de transição `d4b7abf`. Foi uma exceção de saneamento para não perder trabalho existente. Os próximos commits devem separar assuntos. Esse snapshot não conclui histórias, não aprova homologação e não foi integrado à main.

## Commits

Consolidação autorizada em 27/11/2026: alterações locais acumuladas organizadas em `codex/consolidacao-compras`, separando correção de testes, base preservada de PCP com adoção adiada, entrega ERP-103 e documentação/aceites. A branch parte da base local existente e preserva seu histórico; não representa merge à main ou revisão remota. [Commits, validação e direção de continuidade](erp-103-compras.md#aceite-e-direção-de-fechamento--27112026).

Usar `tipo(escopo): descrição objetiva`, com ID ERP quando houver história específica. Tipos: feat, fix, docs, test, refactor, chore e ci. Selecionar arquivos explicitamente, sem segredos ou artefatos. Descrições de PR explicam problema, comportamento final, verificação, migrations e riscos pertinentes. Template em `.github/pull_request_template.md`.

## Integração e versões

CI compila com dependências fixadas, consulta vulnerabilidades transitivas e executa testes em PostgreSQL nativo isolado. Inclui ensaio de recuperação. A configuração no arquivo não comprova execução nem proteção remota: exigência de status/revisor e bloqueio de push direto ainda precisam ser configurados/verificados no GitHub. Não aprovar a própria revisão nem presumir esses controles.

Versões publicadas seguem SemVer `vMAJOR.MINOR.PATCH`: incompatibilidade de contrato, funcionalidade compatível e correção compatível. Antes de 1.0, documentar explicitamente alterações de contrato. Criar tag anotada somente para versão efetivamente revisada/integrada e com evidências; não criar release ou tag pela simples presença de arquivos. Tags históricas de sprint podem permanecer, sem substituir a versão do produto.

Atualizar as histórias na fonte principal antes de integrar. Merge não substitui aceite industrial, implantação nem liberação do piloto. Essas decisões permanecem no planejamento e no procedimento operacional.

## Histórico preservado

O fluxo anterior organizava branches `sprint/01-fundacao`, `sprint/02-acesso-e-cadastros` e futuras por sprint, com commits `tipo(sprint-NN): ERP-NNN descrição`. A entrega técnica da Sprint 01 foi integrada pelo PR 1 a pedido do usuário; pendências ERP-012/013 continuaram registradas, sem tag de conclusão industrial. Branches e commits históricos não serão reescritos por esta adequação.
