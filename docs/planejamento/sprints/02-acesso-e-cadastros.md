# Sprint 02 — Acesso e Cadastros

**Estado:** Em andamento · **Duração proposta:** 2 semanas · **Execução técnica:** Codex com o usuário · **Início:** 14/11/2026 · **Término:** a definir.

**Objetivo:** preparar um ambiente utilizável com identidade e dados mínimos do piloto.

**Consultar:** [segurança](../../arquitetura/seguranca.md), [dados](../../arquitetura/dados-e-transacoes.md), [estoque](../../dominio/estoque.md).

| ID / estado | Entrega | Dependência | Critério de aceite |
| --- | --- | --- | --- |
| ERP-021 · Em validação | Login, usuários, vínculos com empresas e permissões | ERP-011 | Login/logout funcionam; política é executada na aplicação para UI e API; tentativa sem permissão ou em empresa alheia é negada e coberta por verificação automatizada. |
| ERP-022 · Planejado | Produtos, unidades, depósitos, endereços e lotes | ERP-013, ERP-021 | Cadastros mínimos disponíveis em tela; unicidade e FKs protegem empresa e dimensões; casos de lote não controlado e endereço padrão representados; consulta e escrita entre empresas são negadas. |
| ERP-023 · Planejado | Contexto transacional, auditoria e tratamento de erros | ERP-011, ERP-021 | Caso de uso demonstra commit e rollback com auditoria atômica; falha não deixa auditoria de sucesso; logs têm correlação e não expõem credenciais; conexões são descartadas ao encerrar a operação. |

**Saída:** usuário autorizado prepara os cadastros do cenário piloto; acesso indevido é demonstravelmente rejeitado.

## Refinamento de Filiais — 14/11/2026

O cliente possui quatro filiais. Antes de implementar ERP-021 e ERP-022, incorporar o [levantamento de empresas e filiais](../../dominio/empresas-e-filiais.md), incluindo vínculos de acesso por unidade e propriedade de depósitos e postos. Regra confirmada: filial é extensão da empresa matriz, com acesso controlado por estabelecimento; não representar todas as unidades apenas por empresa ou por filtro visual.

## Primeira Entrega — 14/11/2026

* Base de dados de empresas, matriz/filiais, usuários e permissões por unidade criada na migration 002. Uma matriz por empresa, filial vinculada somente à matriz da mesma empresa, sem limite fixo de filiais.
* ERP-021: login/logout, hash de senha, bloqueio por tentativas inválidas, cookie e antiforgery implementados. Tela de unidades e consulta de escopo via API usam a mesma autorização da aplicação. Bootstrap administrativo local separado, com senha fora do Git.
* Testes em PostgreSQL descartável passaram: autenticação, vínculo de usuário, empresa e filial, permissão negada, usuário inativo, bloqueio de login e FKs organizacionais. Verificação HTTP passou para login/logout, ausência de token antiforgery, API anônima 401, acesso permitido 200 e unidade indevida 403 na UI/API. Build sem erros/avisos e restore bloqueado aprovados.
* ERP-021 em validação do fluxo administrativo; [CI aprovada](https://github.com/AdecioJunior/OFIR-ERP/actions/runs/43637978630) no commit `a0a47c4`, com build e testes em PostgreSQL nativo no Linux. Gestão de usuários/permissões em tela não está disponível nesta primeira entrega. ERP-022 e ERP-023 permanecem planejadas: ainda faltam os cadastros funcionais e o caso de uso com auditoria transacional.
* Pendências de dispositivo/rede da ERP-012 seguem para homologação do piloto; a descoberta ERP-013 continua com regras operacionais pendentes. O usuário autorizou prosseguir para a Sprint 02 sem presumir essas histórias concluídas.