# Versionamento por Sprint

## Branches

* `main`: base consolidada do projeto. Recebe sprints revisadas por pull request.
* `sprint/01-fundacao`: primeira sprint; as seguintes usam `sprint/02-acesso-e-cadastros`, `sprint/03-estoque`, `sprint/04-producao`, `sprint/05-resiliencia` e `sprint/06-piloto`.
* Criar a branch de cada sprint a partir da `main` atualizada ao iniciar o trabalho. A branch da Sprint 01 pode existir antes da implementação, sem significar que o trabalho foi iniciado ou concluído.
* Se houver trabalho simultâneo, usar branches de história como `feat/ERP-011-base-executavel`, integradas à sprint correspondente.

## Commits

Formato: `tipo(sprint-NN): ERP-NNN descrição objetiva`.

Exemplos:

```text
feat(sprint-01): ERP-011 cria host modular e banco de desenvolvimento
fix(sprint-03): ERP-032 corrige disputa de baixa concorrente
test(sprint-04): ERP-042 verifica rollback do apontamento
```

Tipos usuais: `feat`, `fix`, `docs`, `test`, `refactor`, `chore` e `ci`. Selecionar arquivos explicitamente e manter cada commit focado. Não incluir segredos, artefatos de build ou alterações de outra tarefa.

O commit inicial usa `docs(sprint-00): registra arquitetura e backlog inicial`. Sprint 00 identifica apenas a preparação documental; não adiciona uma sprint de implementação ao planejamento.

## Integração e Fechamento

1. Atualizar o estado das histórias no arquivo da sprint e vincular evidências.
2. Abrir PR da sprint para `main`, com IDs atendidos, mudanças, validação e pendências.
3. Preservar commits individuais na integração para manter o vínculo com histórias; usar merge commit quando disponível. Proteção de branch e verificações obrigatórias ainda não estão configuradas.
4. Criar tag anotada `sprint-01-concluida` (e equivalentes) somente quando os critérios forem atendidos e a sprint estiver integrada à `main`.
5. Criar a próxima branch a partir da `main` resultante. Não criar antecipadamente tags de conclusão ou marcar histórias como concluídas pelo simples envio dos arquivos.

Push e PR registram evolução de código; implantação em produção continua seguindo o aceite operacional previsto no planejamento.
## Base da Sprint 02

Entrega técnica da Sprint 01 integrada pelo PR 1 a pedido do usuário para prosseguir. A branch sprint/02-acesso-e-cadastros parte dessa main. As pendências da ERP-012/ERP-013 permanecem registradas; a integração não recebeu tag de conclusão nem significa aceite industrial.
