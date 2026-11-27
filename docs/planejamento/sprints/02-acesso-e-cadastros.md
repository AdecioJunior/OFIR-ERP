# Sprint 02 — Acesso e Cadastros

**Estado:** Fluxos atuais validados funcionalmente pelo usuário em 23/11/2026; integração/fechamento formal em seus marcos próprios · **Duração proposta:** 2 semanas · **Execução técnica:** Codex com o usuário · **Início:** 14/11/2026 · **Término:** a definir.

## Validação funcional recebida — 23/11/2026

O usuário declarou validado o item 1 da revisão de evolução: fluxos atuais de cadastros, acessos, estoque e produção por OP direta, incluindo materiais, apontamentos, perdas, qualidade e estornos implementados. Este é o aceite funcional do usuário para a base existente; não foi gerada uma nova execução de roteiro/testes por essa declaração. Substitui a pendência de validação funcional desses fluxos nos registros anteriores. Integração/revisão de código e a decisão de uso industrial continuam nos seus marcos próprios; funcionalidades futuras não estão incluídas.

**Objetivo:** preparar um ambiente utilizável com identidade e dados mínimos do piloto.

**Consultar:** [segurança](../../arquitetura/seguranca.md), [dados](../../arquitetura/dados-e-transacoes.md), [estoque](../../dominio/estoque.md).

| ID / estado | Entrega | Dependência | Critério de aceite |
| --- | --- | --- | --- |
| ERP-021 · Validado pelo usuário em 23/11/2026 | Login, usuários, vínculos com empresas e permissões | ERP-011 | Login/logout funcionam; política é executada na aplicação para UI e API; tentativa sem permissão ou em empresa alheia é negada e coberta por verificação automatizada. |
| ERP-022 · Concluído | Produtos, unidades, depósitos, endereços e lotes | ERP-013, ERP-021 | Cadastros mínimos disponíveis em tela; unicidade e FKs protegem empresa e dimensões; casos de lote não controlado e endereço padrão representados; consulta e escrita entre empresas são negadas. |
| ERP-023 · Concluído | Contexto transacional, auditoria e tratamento de erros | ERP-011, ERP-021 | Caso de uso demonstra commit e rollback com auditoria atômica; falha não deixa auditoria de sucesso; logs têm correlação e não expõem credenciais; conexões são descartadas ao encerrar a operação. |

**Saída:** usuário autorizado prepara os cadastros do cenário piloto; acesso indevido é demonstravelmente rejeitado.

## Refinamento de Filiais — 14/11/2026

O cliente possui quatro filiais. Antes de implementar ERP-021 e ERP-022, incorporar o [levantamento de empresas e filiais](../../dominio/empresas-e-filiais.md), incluindo vínculos de acesso por unidade e propriedade de depósitos e postos. Regra confirmada: filial é extensão da empresa matriz, com acesso controlado por estabelecimento; não representar todas as unidades apenas por empresa ou por filtro visual.

## Primeira Entrega — 14/11/2026

* Base de dados de empresas, matriz/filiais, usuários e permissões por unidade criada na migration 002. Uma matriz por empresa, filial vinculada somente à matriz da mesma empresa, sem limite fixo de filiais.
* ERP-021: login/logout, hash de senha, bloqueio por tentativas inválidas, cookie e antiforgery implementados. Tela de unidades e consulta de escopo via API usam a mesma autorização da aplicação. Bootstrap administrativo local separado, com senha fora do Git.
* Testes em PostgreSQL descartável passaram: autenticação, vínculo de usuário, empresa e filial, permissão negada, usuário inativo, bloqueio de login e FKs organizacionais. Verificação HTTP passou para login/logout, ausência de token antiforgery, API anônima 401, acesso permitido 200 e unidade indevida 403 na UI/API. Build sem erros/avisos e restore bloqueado aprovados.
* ERP-021 em validação do fluxo administrativo; [CI aprovada](https://github.com/AdecioJunior/OFIR-ERP/actions/runs/43637978630) no commit `a0a47c4`, com build e testes em PostgreSQL nativo no Linux. Gestão de usuários/permissões em tela não está disponível nesta primeira entrega. A implementação dos cadastros e da base transacional está descrita na entrega seguinte abaixo.
* Pendências de dispositivo/rede da ERP-012 seguem para homologação do piloto; a descoberta ERP-013 continua com regras operacionais pendentes. O usuário autorizou prosseguir para a Sprint 02 sem presumir essas histórias concluídas.
## Cadastros e Base Transacional — 14/11/2026

Usuário confirmou continuar a ERP-022 nesta sprint, sem iniciar o estoque da Sprint 03.

* ERP-022 implementada: manutenção de empresa/matriz/filiais, unidades de medida, produtos, depósitos, endereços e lotes, com inclusão, edição e situação. Filial recebe acesso do criador somente por opção explícita; não há cadastro fictício do cliente. Casos SEM-LOTE e endereço padrão são automáticos e protegidos.
* ERP-023 implementada como base dos cadastros: `DbSession` e `ApplicationTransaction`, autorização em transação, auditoria atômica, correlação de logs e tratamento de conflitos; retentativa limitada somente para transações abortadas por deadlock/serialização.
* Build e testes de PostgreSQL/HTTP aprovados localmente. Evidências e regras em [cadastros](../../dominio/cadastros.md). ERP-022 e ERP-023 concluídas tecnicamente, com [CI aprovada](https://github.com/AdecioJunior/OFIR-ERP/actions/runs/43640365132) no commit `a8cac1f`. A execução validou restore bloqueado, build e os cenários de PostgreSQL a partir de checkout limpo.
* Gestão completa de usuários/permissões em tela permanece fora desta entrega; ERP-021 continua em validação administrativa. O aceite de rede/dispositivo industrial continua pendente e não é presumido pelos testes locais.

## Administração de acessos — 15/11/2026

O usuário autorizou avançar no desenvolvimento sem aguardar validação humana. Esta autorização não conclui ERP-021 nem a sprint, não libera produção e não presume validação administrativa, cadastral ou industrial.

* Implementadas criação de conta com troca obrigatória de senha inicial, troca da própria senha, invalidação de sessões anteriores e gestão de permissões por unidade em `/usuarios`. Administração exige `acessos.gerir`, não permite autoedição do vínculo, busca global de pessoas ou concessão acima das permissões do administrador.
* Novas filiais podem receber administração inicial somente por opção explícita do criador já autorizado na matriz. Migration 004 adiciona versões de vínculo/sessão e troca obrigatória; não promove usuários existentes. Bootstrap local pode ser reexecutado para habilitar somente o administrador da matriz local.
* Auditoria passa a usar metadados tipados e identificadores, sem copiar nome/login, senha/hash ou serializar genericamente resultados. Inventário inicial e limites em [segurança](../../arquitetura/seguranca.md#administração-de-acessos--evolução-de-15112026).
* Evidência local: build Release sem avisos/erros; testes de arquitetura e integração com PostgreSQL 18 descartável aprovados. Os cenários de `UserAdministrationChecks` cobrem isolamento, delegação, rollback, suspensão, versões concorrentes, troca de senha e minimização da auditoria. `AccessHttpChecks` inicia host em porta local temporária no mesmo banco descartável e verifica formulários, antiforgery, cookies, troca obrigatória, rejeição administrativa e revogação pela API. Não há nova evidência de CI publicada nesta entrega.
* Migration 004 aplicada também ao `ofir_dev`; bootstrap administrativo local reexecutado, preservando a senha e habilitando administração na matriz local. Nenhuma conta, filial ou produto real do cliente foi criado nessa preparação.
* **Validação humana pendente:** executar e registrar o [roteiro de acesso e cadastros](../../validacao/acesso-e-cadastros.md). Recuperação de senha perdida, administração global de identidades e provisionamento de produção continuam fora desta entrega. ERP-012/ERP-013 mantêm as pendências de origem.

## Menu principal — 15/11/2026

Usuário autorizou implementar navegação semelhante a ERP desktop antes de ampliar estoque. Início autenticado, menu lateral por permissão, contexto visível de empresa/unidade e seleção de unidade foram incorporados às páginas administrativas. Em telas pequenas, Menu principal permite recolher/expandir a navegação. Contexto permanece explícito nos links, independente por aba, e é revalidado pelo serviço de acesso; nenhuma permissão é concedida pelo menu.

Regras e limites em [interface](../../arquitetura/interface.md#navegação-principal--15112026). Os testes HTTP verificam entrada, contexto nos links, alternância de unidade, menu limitado pelas permissões e rejeição de unidade alheia/revogada. Esta entrega não implementa movimentações de estoque nem produção, e a validação humana continua pendente no roteiro acima.

Evidência técnica local: script `Test-Local.ps1` aprovado, build Release com zero avisos/erros e ambos os testes de arquitetura/integração passando, incluindo os cenários HTTP de navegação. Apresentação conferida em snapshots HTML renderizados por Chrome headless: desktop de 1440 px e conteúdo de 390 px com menu aberto/recolhido. A prévia estreita fixa a largura do conteúdo para compensar o viewport mínimo do headless; não constitui teste em celular/tablet real nem aceite humano. O host local foi reiniciado com a versão atualizada. Não há nova execução de CI publicada nesta entrega.
