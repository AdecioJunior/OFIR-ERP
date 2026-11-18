# Auditoria — OFIR ERP × Foundry — 2026-11-17

- **Status:** Draft — validação humana pendente.
- **Auditor:** Codex, agente de desenvolvimento; revisão estática e verificações locais delimitadas.
- **Validado por:** pendente do responsável pelo OFIR/Foundry.
- **Solicitação:** avaliar o OFIR antes da próxima sprint contra a base documental em `C:\Users\Pichau\Documents\foundry`.
- **Método:** PLB-002 v0.1.0 e TPL-026 v0.1.0; severidades/vereditos canônicos, modo revisão do KRN-007.
- **Escopo:** estado local do código, documentação, configuração versionada, fluxo Git local, CI declarada, testes existentes e comportamentos pontuais. Integrações, produção, backup externo e controles da plataforma de IA não acessíveis são tratados como não verificáveis ou não aplicáveis.
- **Limites:** auditoria técnica inicial por amostragem; não é pentest, certificação regulatória, aprovação de produção ou aceite das sprints. Nenhuma correção de aplicação, alteração no banco de uso, mudança de prioridade ou alteração do Foundry foi executada nesta auditoria.

## Sumário executivo

**Veredito geral: aderência parcial ao Foundry.** O OFIR apresenta uma base consistente com os princípios de integridade e engenharia: monólito modular, autorização no servidor por empresa/unidade, SQL parametrizado, constraints, transações/idempotência/auditoria atômicas, estornos rastreáveis, migrations e testes de concorrência/rollback. As diferenças mais relevantes estão na memória formal de decisões, no estado de versionamento, na separação de regras e persistência, nos contratos de API, na observabilidade e nos critérios operacionais ainda planejados.

**Achados: Críticos identificados: 0 · Altos: 2 · Médios: 8 · Baixos: 1.** Ausência de achado crítico na amostra não comprova ausência de vulnerabilidade. Achados de prontidão para produção estão identificados como critérios futuros, preservando o estágio local/em validação do produto.

Antes de iniciar a Sprint 05, recomenda-se consolidar a base de código revisável e registrar as decisões/exceções de arquitetura. A Sprint 05 pode incorporar observabilidade, contratos e recuperação já relacionados ao seu objetivo. Backup/restauração, capacidade e aceite humano continuam como critérios da Sprint 06. A auditoria não encerra a Sprint 04.

## Baseline e referências

O Foundry declara release **0.1.0**, mas sua árvore local contém alterações e documentos não rastreados. HEAD observado: `0e44a0595c1efd26c95c51f170ae86b941c7ab17`. Por isso a referência efetiva desta auditoria é o **conteúdo local com metadados e hashes**, e não apenas o nome da release ou o commit.

O OFIR estava em `sprint/02-acesso-e-cadastros`, HEAD `2a8af1b4678d91c1ca4dde138ce63a9737d52311`, com **46 caminhos rastreados alterados/excluídos e 127 caminhos não rastreados** no `git status --short` inicial. Diretórios podem representar vários arquivos nesses números. A árvore local inclui entregas posteriores à Sprint 02; um checkout desse HEAD não reproduz o produto examinado.

| Referência | Versão lida | Aplicação |
| --- | --- | --- |
| KRN-000 | 0.2.1 | Princípios permanentes e memória de decisões |
| KRN-002 | 0.3.1 | Princípios de engenharia, limites §36, stack §37 e ADR §38 |
| KRN-003 | 0.2.1 | Peso decisório e ADR §33 |
| KRN-004 | 0.4.0 | Fato/opinião e estados do conhecimento |
| KRN-005 | 0.3.0 | Fontes, rastreabilidade, revisão e ciclo de vida |
| KRN-006 | 0.2.2 | Repetibilidade operacional |
| KRN-007 | 0.1.1 | Auditoria em modo revisão |
| STD-000 | 0.1.1 | Seleção de trilhas |
| STD-001/002/004/006/007/009/010/011/012/013/014/015 | 0.1.0 | Critérios técnicos e de uso de IA |
| STD-003 | 0.2.1 | Git/revisão/release |
| STD-005/008 | 0.1.1 | Observabilidade e erros |
| PLB-002 / TPL-026 | 0.1.0 | Procedimento e formato do relatório |

As referências do Foundry são arquivos em sua pasta local; documentos Draft/RFCs não foram usados como norma. O relatório é candidato a validação humana, conforme STD-015 §5.

Artefatos de reprodução em `output/auditoria-foundry/`:

- `foundry-manifest.json` e `foundry-versions.json`: caminhos, SHA256 e metadados das fontes locais.
- `ofir-manifest.json`: hashes dos arquivos do escopo, incluindo a árvore ainda não commitada; exclui segredos locais e artefatos de build. O inventário não implica revisão integral de cada linha de cada arquivo.
- `matriz-clausulas.md` / `.csv`: **289 cláusulas com veredito**, abrangendo os 38 princípios do KRN-002, os princípios numerados dos quinze Standards e seus limites/vedações. A matriz explicita evidência e limites; uma cláusula conforme está limitada à amostra descrita.
- `dependencias.json`: resultado da consulta NuGet de pacotes diretos/transitivos, sem restore/atualização.
- `startup-invalid-config.json`: comportamento de startup em processo separado, com opção de conexão sintética inválida e sem acesso ao banco real.

## Evidências de execução

1. `dotnet test tests/Ofir.Tests/Ofir.Tests.csproj -c Release --no-build --no-restore`: **15 aprovados, 0 falhas, 0 ignorados; 2 min 42 s**. Inclui helpers com vários cenários de autorização, transação, concorrência, estorno, migração e HTTP em bancos PostgreSQL descartáveis exclusivos do OFIR. Não foi feita nova compilação nesta auditoria; foram usados os binários Release existentes.
2. `dotnet package list --project Ofir.sln --vulnerable --include-transitive --no-restore --format json`: código 0, consulta ao NuGet, sem pacotes com advisory retornados na data da execução. Isso não cobre vulnerabilidades do sistema operacional, do runtime ou falhas de lógica da aplicação.
3. Processo auxiliar com `ConnectionStrings__Ofir=OfirInvalidAuditOption=true`: **live 200, ready 500**. O host subiu apesar de configuração sintaticamente inválida. Processo encerrado ao final; sem credenciais ou conexão de uso.
4. Leitura de fontes e buscas dirigidas; nenhuma leitura/extração de valores de segredos ou dumps de negócio para compor o relatório. Comandos de teste usam as credenciais locais internamente, sem expô-las no resultado.

## Matriz de conformidade consolidada

| Referência | Veredito | Evidência / achados |
| --- | --- | --- |
| KRN-000 / KRN-002 §36 e §38 / KRN-003 / KRN-005 | Parcial | Documentação e regras existem; ADRs, governança e memória versionada precisam ser consolidados. ACH-001/002/010. |
| KRN-007 — modo revisão | Conforme | Foundry apenas lido; snapshot registrado; relatório Draft. |
| STD-001 — API | Parcial | API interna e JSON auxiliares atuais; ausência de OpenAPI/erro uniforme e enquadramento de autenticação/JSON. API pública de produção está planejada. ACH-002/005. |
| STD-002 — Banco | Parcial | Forte integridade/transação; UUIDs, chaves compostas, DbUp e convenções diferem das cláusulas literais TOrm/mORMot2. ACH-002/007/008. |
| STD-003 — Git | Parcial | Commits existentes seguem convenção e há workflow; árvore atual não está consolidada/revisada. Proteções remotas não verificadas. ACH-001. |
| STD-004 — Segurança | Parcial | Autorização, CSRF, hash de senha do framework, cookie protegido em produção, SQL parametrizado e mínimo privilégio observados. OAuth/OIDC e política de hashing exigem enquadramento; produção/rotação não verificadas. ACH-002/008. |
| STD-005 — Observabilidade | Parcial | Auditoria e logs transacionais existem; faltam JSON, correlação HTTP uniforme e métricas essenciais. ACH-004. |
| STD-006 — Arquitetura | Parcial | Fronteiras modulares testadas; regras, orquestração e SQL coexistem nos serviços de módulo. ACH-003. |
| STD-007 — Eventos | Parcial | Outbox atômica e nomes no passado; entrega/reprocessamento ainda ERP-051. Webhooks/provedores externos não aplicáveis ao produto atual. |
| STD-008 — Erros | Parcial | Mensagens de negócio, rollback e reenvio seguro implementados; resultado/exceções, catches e retry diferem do padrão. ACH-009/011. |
| STD-009 — Configuração | Parcial | Externalização e ambiente local isolado; validação de startup insuficiente. Promoção entre ambientes ainda não comprovada. ACH-011. |
| STD-010 — Testes | Parcial | Regras críticas têm testes e regressões; integração concentra cenários, evidências e revisão ainda precisam acompanhar a árvore versionada. ACH-001. |
| STD-011 — Performance | Parcial | Estoque tem paginação; cadastros/seletores ainda carregam coleções completas. Sem benchmark de capacidade. ACH-006. |
| STD-012 — IA no desenvolvimento | Parcial | Código testado e documentação de pendências; revisão humana final e consolidação formal permanecem abertas. ACH-001/002. |
| STD-013 — Agentes | Parcial | Auditoria delimitada e reversível; não há agente embarcado no OFIR. Histórico completo/allowlist interna da plataforma não verificáveis no repositório. |
| STD-014 — Prompts | Parcial | AGENTS e instruções de trabalho; prompts de produto não aplicáveis. Governança/versionamento das instruções precisam acompanhar o código. |
| STD-015 — Conhecimento | Parcial | Boas fontes por domínio; falta baseline formal do Foundry/ADRs e há resumos de estado desatualizados. Relatório permanece Draft. ACH-002/010. |

Não foram aplicadas regras de endpoint REST a URLs de navegação/handlers Razor Pages. Um formulário HTML reapresentado com erros de validação e HTTP 200 não foi classificado como API retornando sucesso para erro. A API pública futura e seus bearer tokens não foram declarados implementados nem reprovados por ausência antes de sua sprint.

## Achados

### ACH-001 — Base atual ainda fora de uma unidade versionada e revisável

- **Severidade:** Alta.
- **Referência:** KRN-002 §26; STD-003 §2/3/8/10/11; STD-012 §2/4.
- **Evidência:** branch `sprint/02-acesso-e-cadastros`, HEAD e contagens registrados acima; fontes como `StockReceiptService.cs`, `ProductionOrderService.cs`, telas, testes e migrations 004–018 ainda não rastreadas. `docs/planejamento/versionamento.md:31` declara proteção/verificações obrigatórias ainda não configuradas; a configuração remota atual não foi consultada. Workflow em `.github/workflows/ci.yml` cobre commits/PRs, não esta árvore local ainda fora de commit.
- **Impacto:** perda da memória de evolução, recuperação por checkout incompleta e revisão/CI incapazes de atestar o mesmo conjunto usado localmente.
- **Recomendação:** preservar a árvore completa, organizar commits coerentes com as histórias e evidências, revisar por PR e confirmar os controles remotos. Resolver a política de branches de sprint diante do GitHub Flow do Foundry. Não começar a branch seguinte a partir de uma main que omita as entregas locais.
- **Momento:** prioridade antes de ampliar o escopo na Sprint 05. A revisão não efetuou commit, branch, merge ou limpeza.

### ACH-002 — Decisões do OFIR precisam de ADR e enquadramento frente ao Foundry

- **Severidade:** Média.
- **Referência:** KRN-000 Art. VI; KRN-002 §37/38; KRN-003 §33; KRN-005 §9; STD-002 §3/5/9/10/12; STD-004 §4/10.
- **Evidência:** não foram localizados ADRs de produto nos arquivos de `docs/` ou `adr/`. `docs/arquitetura/visao-geral.md:3` e a stack descrevem .NET/Blazor/Dapper/DbUp; migrations usam UUIDs/chaves compostas e convenções como `ativo`/`instante_utc`; `AccessService.cs:19` usa `PasswordHasher`; `Program.cs:34` usa autenticação por cookie. O STD-002 prescreve TOrm/mORMot2/PK numérica, e o STD-004 descreve OAuth/OIDC e Argon2/bcrypt.
- **Interpretação:** KRN-002 §37 apresenta referência condicional e admite evolução. A escolha de .NET é legítima no contexto definido pelo usuário; as cláusulas técnicas mais estritas precisam de decisão/exceção formalmente avaliada. Um ADR sozinho não revoga requisito inegociável.
- **Recomendação:** registrar contexto, alternativas, consequências, responsáveis e condição de revisão para stack, modelagem/migrations, autenticação/hashing e convenções de API. O responsável decide o enquadramento no Foundry; não há fundamento nesta auditoria para uma troca automática da stack.
- **Momento:** estabelecer baseline de aderência antes da Sprint 05.

### ACH-003 — Separação modular presente, domínio puro ainda não separado

- **Severidade:** Média.
- **Referência:** KRN-002 §8; STD-006 §1/2/3 e limites.
- **Evidência:** `src/Ofir.Estoque/StockReceiptService.cs:15` e serviços de Produção recebem `NpgsqlDataSource`/`ApplicationTransaction`, validam regras e executam SQL na mesma classe. Os projetos de módulos dependem de `Ofir.Infrastructure`; `tests/Ofir.Tests/ArchitectureTests.cs:8` verifica esse grafo, e não independência de um núcleo de domínio.
- **Impacto:** parte das regras fica dependente de infraestrutura para teste/manutenção e a separação difere do domínio sem banco/framework exigido no Standard.
- **Recomendação:** definir a estratégia de camadas e extrair gradualmente regras puras onde houver benefício concreto, preservando contratos e atomicidade. Manter testes de fronteiras; evitar uma refatoração geral sem escopo e evidência.

### ACH-004 — Logs e correlação ainda não atendem ao padrão operacional

- **Severidade:** Média.
- **Referência:** KRN-002 §17; STD-005 §1/2/4/7/9.
- **Evidência:** `Program.cs`/`appsettings.json` não configuram saída JSON, campos mínimos do Standard, middleware/header de `request_id` ou métricas essenciais. `ApplicationTransaction.cs:42` cria correlação própria por operação e as linhas 48/53/58 registram operação/empresa/unidade/tipo de erro. A auditoria de banco tem correlação; a vinculação uniforme ao request da UI/API não foi encontrada.
- **Impacto:** investigar falhas entre tela, transação e futura integração exige correlacionar identificadores diferentes; informações técnicas de diagnóstico podem ser insuficientes.
- **Recomendação:** logs JSON, contexto/identificador de requisição consistente, propagação nas chamadas e erros, metadados técnicos seguros e métricas essenciais. Preservar a minimização de dados; stack/SQL/segredos não pertencem à resposta.
- **Momento:** incluir na Sprint 05, preparando o monitoramento da Sprint 06.

### ACH-005 — Contrato da API interna e erros JSON ainda sem padrão completo

- **Severidade:** Média.
- **Referência:** STD-001 §7/9/10/15/17; STD-008 §1/4.
- **Evidência:** `Program.cs:75` expõe `/api/acesso/empresas/.../estabelecimentos/...` com cookie/claims e objeto JSON. Não foi encontrada configuração/especificação OpenAPI nem contrato uniforme `application/problem+json` com código estável. `Producao.cshtml.cs:98/103` usa `{error: ...}` em JSON auxiliar. A preferência camelCase na borda não tem ADR localizado.
- **Limite:** o endpoint existente é interno; versionamento/depreciação da API pública e bearer da ERP-053 são futuros. Não se exige que um formulário HTML seja convertido em endpoint REST.
- **Recomendação:** registrar a política da API interna e, na ERP-053, entregar contrato OpenAPI versionado, erros estáveis, validação e autenticação/escopos. Definir tratamento uniforme dos auxiliares JSON da UI.

### ACH-006 — Algumas listas e seletores ainda carregam coleções inteiras

- **Severidade:** Média.
- **Referência:** KRN-002 §18; STD-011 §3 e limites; STD-002 §7.
- **Evidência:** `StockCatalogService.cs:37` consulta produtos/lotes/cadastros com `ORDER BY` sem paginação; `StockMovementService.cs:106` carrega opções completas de produtos/lotes/endereços; `PartnerService.cs:70` carrega opções sem limite; `ProductionCatalogService.cs:13/29/52` usa `LIMIT 501` sem navegação correspondente. Já posições/extrato e parceiros têm paginação própria.
- **Impacto:** crescimento de cadastros aumenta consulta, memória e HTML dos formulários; teto fixo sem navegação pode ocultar registros.
- **Recomendação:** paginação/filtros no servidor para consultas e busca incremental nos seletores; medir consultas de maior custo com volume representativo. O acumulado do extrato também merece medição antes de otimizações.

### ACH-007 — Recuperação operacional ainda sem evidência reproduzível no projeto

- **Severidade:** Alta, como critério de liberação operacional.
- **Referência:** KRN-002 §22; STD-003 §16/19; STD-002 §11; STD-009 §8.
- **Evidência:** `docs/operacao/implantacao-e-recuperacao.md:7` especifica backup/restauração e RPO/RTO; `docs/planejamento/sprints/06-piloto.md:11` mantém ERP-061 planejada. Os scripts inspecionados cobrem setup/start/migration/test/stop; não foi localizada evidência de restauração de backup com reconciliação, metas medidas e aceite.
- **Limite:** não foi inspecionado backup externo à pasta do projeto. A ausência de evidência aqui não prova que ninguém mantém cópias externas. Recriar banco por migrations/testes não comprova restauração de backup.
- **Recomendação:** procedimento reproduzível, cópia protegida, restauração em ambiente separado, reconciliação e medição de RPO/RTO, com responsável e plano de reversão da entrega.
- **Momento:** critério da Sprint 06 antes de liberar piloto/produção; não é uma alegação de incidente ativo ou implantação de produção já existente.

### ACH-008 — Política de dados pessoais ainda depende de decisões e execução

- **Severidade:** Média.
- **Referência:** KRN-002 §13; STD-002 §14; STD-004 §12; KRN-005 §1/14.
- **Evidência:** `docs/arquitetura/privacidade.md:13/23` prevê finalidade, retenção/destinação e responsabilidade, e registra pendências de validação. Há segregação/minimização técnica, mas prazos, bases aplicáveis e procedimento operacional de destinação não estão comprovados. O cadastro permite nomes/documentos PF/PJ; o piloto com dados pessoais reais continua condicionado a aceite.
- **Recomendação:** responsável pelo tratamento validar inventário, necessidade, retenção, acesso/correção/destinação e procedimentos após restauração. Executar os critérios já descritos antes do piloto com dados reais. A auditoria não declara conformidade jurídica.

### ACH-009 — Convenções de tratamento de erro precisam de enquadramento

- **Severidade:** Média.
- **Referência:** STD-008 §2/3/6 e limites.
- **Evidência:** serviços lançam `CatalogValidationException` em validações normais; são exceções tipadas e tratadas, mas diferem da preferência do Standard por resultado/erro no fluxo. `work-draft.js:22-35` e `context-stock.js` contêm catches sem registro, em tratamento de armazenamento/parse/fallback. `ApplicationTransaction.cs:55` usa espera limitada com jitter/escala linear, enquanto o Standard descreve backoff exponencial.
- **Limite:** os catches amostrados no navegador não demonstram falha de integridade; a gravação crítica está no servidor e o salvamento principal do rascunho comunica falha. Retry do banco é restrito a deadlock/serialização e não repete erro determinístico.
- **Recomendação:** definir e documentar contrato de erros tipados versus exceções, justificar fallbacks não críticos e acrescentar diagnóstico seguro quando necessário. Formalizar a política de retentativa sem introduzir repetição cega de commit incerto.

### ACH-010 — Resumo da Sprint 04 não acompanha todas as evoluções atuais

- **Severidade:** Baixa.
- **Referência:** KRN-005 §6/8/12; STD-015 §3/8.
- **Evidência:** `docs/planejamento/sprints/04-producao.md:33/44` ainda apresenta perdas como dependentes de refinamento e a entrega de 16/11; `docs/dominio/producao.md:7` e a evolução configurada de 17/11 já descrevem perdas e qualidade quantitativa implementadas/em validação. O contexto essencial em `AGENTS.md` também precisa ser conciliado com esse estado.
- **Limite:** preservar os registros históricos datados é correto. A dificuldade está em localizar o estado consolidado mais recente na fonte de planejamento, não em apagar a história anterior.
- **Recomendação:** acrescentar resumo atual com links às decisões e evidências de 17/11, preservando histórico e os aceites pendentes. Atualizar o contexto essencial sem declarar fechamento indevido.

### ACH-011 — Configuração inválida aceita no startup

- **Severidade:** Média.
- **Referência:** STD-009 §5/6 e limites; STD-008 §4.
- **Evidência:** `Program.cs:14-16` exige presença da connection string, mas cria o data source por factory lazy. Em processo isolado com a opção sintética inválida `OfirInvalidAuditOption=true`, o host respondeu live **200** e ready **500**. Resultado salvo em `startup-invalid-config.json`; o processo foi encerrado sem acessar banco real.
- **Impacto:** erro de configuração aparece depois do início do host como falha de request, em vez de um diagnóstico seguro no startup.
- **Recomendação:** validar formato/opções obrigatórias na inicialização e testar configuração vazia/malformada, sem expor valores secretos. Separar configuração inválida de indisponibilidade transitória do banco; readiness continua responsável pelo estado da dependência.

## Itens não verificáveis e não aplicáveis

- Proteções atuais da branch remota, aprovações de PR, última CI remota e qualidade de todos os commits históricos: não consultados no GitHub; a configuração local não comprova enforcement remoto.
- Produção/homologação, TLS/criptografia em repouso efetivos, rotação de segredos, backup externo, RPO/RTO, carga, SLOs e alertas: sem acesso/evidência operacional suficiente nesta revisão.
- Pentest, varredura completa do histórico Git por segredos, análise exaustiva de XSS/SQL e cobertura quantitativa/flakiness histórica: não executados. Código dinâmico de SQL amostrado usa descritores fechados/parâmetros; não foi confirmado achado de injeção.
- Webhooks/Asaas, pagamentos, consumidor de integração externo, broker e IA embarcada: não aplicáveis ao produto implementado. Os Standards de IA foram considerados para o desenvolvimento/auditoria; controles internos do provedor não são auditáveis pelo repositório.
- Eficácia da revisão humana final: pendente e não presumida. O usuário autorizou desenvolvimento com revisão posterior; essa autorização não foi convertida em aceite de sprint ou aprovação de produção.

## Gaps do Foundry registrados

Nenhum Gap normativo foi aberto. As questões observadas são cobertas pelos Standards ou pelo processo de decisão/ADR. A relação entre stack de referência e escolhas do OFIR exige enquadramento pelo responsável, e não alteração automática do Foundry. A pasta Foundry permaneceu em modo leitura.

## Próximos passos propostos

Tratamento posterior autorizado pelo usuário: [matriz de adequação e evidências](../planejamento/alinhamento-foundry.md). Os achados deste relatório preservam a fotografia da auditoria; não representam automaticamente o estado após as alterações.

| Momento | Ação | Achados |
| --- | --- | --- |
| Antes da Sprint 05 | Preservar/consolidar a base em commits revisáveis e definir controles de PR/CI; registrar ADRs e baseline de aderência; atualizar o resumo do estado | ACH-001/002/010 |
| Sprint 05 | Logs/correlação, contratos/erros/API, validação de configuração e recuperação; decidir a extração de regras e as consultas prioritárias com escopo definido | ACH-003/004/005/006/009/011 |
| Antes do piloto — Sprint 06 | Restauração comprovada, capacidade e monitoramento, critérios de privacidade e validação humana do fluxo | ACH-007/008; critérios de saída já planejados |

**Conclusão:** base funcional tecnicamente consistente para continuar o desenvolvimento, com aderência formal/operacional parcial. A recomendação é regularizar governança e incorporar as lacunas técnicas ao escopo apropriado. Liberação do piloto permanece condicionada aos aceites e às evidências operacionais; este relatório deve ser validado antes de ser tratado como conhecimento oficial.
