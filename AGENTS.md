# Instruções para trabalhar no OFIR ERP

## Contexto essencial

ERP industrial em monólito modular. Stack definida: .NET 10 LTS, ASP.NET Core/Blazor Interactive Server, MudBlazor, PostgreSQL 18, Npgsql, Dapper e DbUp. O repositório contém a especificação, a fundação executável e o acesso/cadastros da Sprint 02, com validação humana pendente. Sprint 03 com escopo funcional implementado localmente e em validação: entradas/saídas, saldos, extrato, idempotência, reservas por titular, estornos e transferências com expedição, trânsito, recebimentos parciais, avarias/recusas e retorno. Aceite humano e integração permanecem pendentes. Sprint 04 iniciada por autorização do usuário em 16/11/2026: primeiro fluxo interno de produção implementado localmente e em validação, com fases/postos, composição/roteiro versionado, ordem preservada, responsáveis, apontamentos parciais sequenciais, empenho e consumo real por etapa com previsto preservado, entrada do produto na fase final, genealogia/outbox atômicos e estorno integral. Ordens anteriores preservam seu modelo de consumo. Perdas/refugos com motivo, empenho na liberação, consumo parcial por fase, entrada parcial e aprovação quantitativa estão implementados localmente desde 17/11/2026, com revisão humana pendente. Paralelismo, retrabalho e terceirização funcional continuam pendentes de refinamento. Revisão humana ao final foi autorizada, sem aceite presumido. Consulte [produção](docs/dominio/producao.md) e seu [manual/roteiro de revisão](docs/validacao/producao.md). Consulte o estado e as evidências da história antes de presumir conclusão.

Administração de contas/permissões por unidade e troca de senha estão implementadas localmente. A validação humana da Sprint 02 continua pendente; o usuário autorizou prosseguir no desenvolvimento sem presumir esse aceite. Consulte o [roteiro pendente](docs/validacao/acesso-e-cadastros.md).

Em 16/11/2026, o cadastro de lotes ganhou fabricação/validade, referências de origem e qualidade integral com histórico. Novos lotes iniciam Liberados por decisão do usuário. Vencimento/interdição impede uso nos contratos de estoque; recebimentos/estornos preservam o físico. A evolução antecipou parte da ERP-044; a produção já possui fluxo funcional local, ainda com validação humana pendente. Consultar [cadastros](docs/dominio/cadastros.md) e [estoque](docs/dominio/estoque.md) antes de alterar esses controles.

Fluxo de produção autorizado em 17/11/2026: novas versões com fases configuradas (modelo 3) empenham toda a composição na liberação da OP, consomem por fase com baixas parciais e registram processadas/aprovadas/perdas com motivo. Fase geradora entra o acabado por parcela, com bloqueio quantitativo quando exige qualidade; aprovação parcial exige estoque.qualidade e não muda a situação global do lote. Conclusão/encerramento/cancelamento conciliam sobras; cancelamento preserva efeitos confirmados. Modelos 1/2 e ordens anteriores preservados. Regras vigentes no início de [produção](docs/dominio/producao.md); trechos datados anteriores documentam a evolução. Revisão humana continua pendente.

## Consulta por tarefa

Sprint 07 organizada em 18/11/2026 por solicitação do usuário, primeira fatia do ERP-101. Estado planejado; nenhuma implementação iniciada por esse registro. Carteira de demandas, calendários/tempos, carga diária consultiva e conversão rastreável em OP; programação automática/MRP temporal ficam posteriores. Consulte [sprint](docs/planejamento/sprints/07-pcp-basico.md) e [domínio planejado](docs/dominio/pcp.md) antes de trabalhar no PCP; execução/estoque existentes e pendências de aceite permanecem preservados.

Sprint 06 autorizada em 18/11/2026; usuário esclareceu que a empresa avaliará a proposta em fevereiro e delegou o fechamento técnico. Marco atual: demonstração/avaliação preparada, com pacote rastreável, qualificação em banco descartável, diagnóstico/drenagem e recuperação reconciliada. Não exigir agora carga/terminal inexistentes; medir referência sintética e documentar limites. Consulte [operação](docs/operacao/demonstracao-e-qualificacao.md), [roteiro/decisão](docs/validacao/demonstracao-e-piloto.md) e [sprint](docs/planejamento/sprints/06-piloto.md). Aceite industrial, RPO/RTO e autorização de produção não são presumidos.

Sprint 05 autorizada em 18/11/2026: worker de outbox para simulador local com reivindicação temporária, deduplicação, retentativas e revisão/reprocessamento; consulta de resultado incerto sem reenvio automático; API v1 de produção com bearer RS256/OIDC e perfis por empresa/unidade. Consulte [contrato e limites](docs/arquitetura/integracoes-e-resiliencia.md), [sprint/evidências](docs/planejamento/sprints/05-resiliencia.md) e [revisão humana](docs/validacao/integracoes-e-resiliencia.md) antes de presumir conclusão. Não há destinatário externo configurado nem aceite/piloto presumido. RPO e decisões com o cliente permanecem pendentes.

Adequação Foundry autorizada em 17/11/2026, mantendo C#/.NET/Blazor/Dapper: [matriz](docs/planejamento/alinhamento-foundry.md) e [ADR-001](docs/adr/ADR-001-stack-e-perfil-foundry.md). Instrumentação/contratos e primeira extração de regras puras documentados em [diagnóstico](docs/arquitetura/diagnostico-e-contratos.md). Recuperação medida localmente; RPO/RTO e retenção ainda pendentes, sem liberação do piloto.

Leia somente as fontes necessárias e siga seus links quando houver impacto em outro assunto:

| Tarefa | Ler |
| --- | --- |
| Commit, branch, PR ou fechamento de sprint | [Versionamento](docs/planejamento/versionamento.md) |
| Backlog, sprint, prioridades ou status de entrega | [Planejamento](docs/planejamento/README.md) e apenas a sprint relevante |
| Stack, módulos, eventos ou outbox | [Visão geral](docs/arquitetura/visao-geral.md) |
| SQL, conexão, caso de uso transacional ou idempotência | [Dados e transações](docs/arquitetura/dados-e-transacoes.md) |
| Tela, Blazor ou terminal industrial | [Interface](docs/arquitetura/interface.md) |
| Fases, roteiros, postos ou terceirização | [Produção](docs/dominio/producao.md) |
| Manutenção de cadastros de organização e estoque | [Cadastros](docs/dominio/cadastros.md) |
| Estoque, reserva, consumo, produção ou estorno | [Estoque](docs/dominio/estoque.md) e [transações](docs/arquitetura/dados-e-transacoes.md) |
| Identidade, empresa, acesso ou auditoria | [Segurança](docs/arquitetura/seguranca.md) |
| Dados pessoais, novos cadastros de pessoas, exportação ou retenção | [Privacidade e LGPD](docs/arquitetura/privacidade.md) |
| Deploy, migration, backup ou monitoramento | [Operação](docs/operacao/implantacao-e-recuperacao.md) |
| Implementação ou homologação do primeiro fluxo completo | [Validação](docs/validacao/primeiro-incremento.md) |

Mudanças em casos de uso e acesso a dados também exigem consultar segurança para os aspectos de autorização e empresa. O [índice](docs/README.md) orienta a manutenção; não é necessário lê-lo em toda tarefa.

## Organização

* Filial é sempre extensão da empresa matriz. Use estabelecimentos (matriz/filial) da mesma empresa, com autorização explícita por unidade. Consulte [empresas e filiais](docs/dominio/empresas-e-filiais.md) ao alterar esses vínculos.
* Decisão de 16/11/2026: uma empresa por instalação; empresa/matriz padrão Matriz para configurar, novas unidades sempre filiais. Preservar IDs técnicos e isolamento. Depósitos vinculados à unidade autorizada, explicitamente exibida no cadastro; transferência valida depósito contra unidade também no servidor/banco.
* Todos os cadastros abrem em consulta, com Novo/Nova e edição na linha; não misturar inclusão inicial com a lista.

## Ambiente local

* Por decisão do usuário, desenvolver e testar diretamente no Windows com .NET e PostgreSQL locais. Não usar Docker, Compose ou Testcontainers, nem instalar ou iniciar Docker para este projeto.
* Isolar dados em bancos e usuários exclusivos do OFIR; testes usam banco descartável próprio, sem alterar bancos de outros projetos.

## Regras essenciais

* Preserve fronteiras dos módulos: escritas passam pelo contrato do módulo proprietário.
* Use SQL explícito e parametrizado. Conexões e transações têm duração de caso de uso, nunca de circuito Blazor.
* Verifique autorização e empresa na aplicação, inclusive antes de devolver resultados idempotentes.
* Operações críticas mantêm efeitos, auditoria e idempotência na mesma transação; entrega externa confiável usa outbox.
* Atualize a fonte principal quando mudar uma decisão; referencie detalhes por link e evite duplicação.

## Verificação e economia de contexto

* Localize arquivos e trechos com `rg --files` e `rg -n`; evite carregar toda a documentação ou arquivos sem relação com a tarefa.
* Consulte a implementação e os comandos disponíveis antes de executar verificações. Os comandos de setup, build, migrations e testes estão em [ambiente local](docs/operacao/ambiente-local.md).
* Execute verificações proporcionais à mudança. Para documentação, confira links, referências e preservação das regras; para concorrência e transações implementadas, use PostgreSQL real isolado.
* Relate o resultado, o que foi verificado e limitações relevantes, sem reproduzir documentos inteiros na resposta.

## Parceiros e rastreabilidade

Continuidade Foundry em 18/11/2026: `/privacidade` configura políticas por categoria, com rascunho/confirmação e histórico, exigindo `privacidade.gerir` na matriz; migration 019 aditiva, sem promoção de contas. Bootstrap concede somente ao administrador local conhecido. O usuário assumiu provisoriamente as definições junto ao cliente; prazos/fundamentos e RPO/RTO continuam pendentes. Configurar não executa destinação. Consulte [privacidade](docs/arquitetura/privacidade.md) antes de alterar esse fluxo. Buscas contextuais e listas de produção agora são paginadas, mantendo IDs escolhidos e retomada; [interface](docs/arquitetura/interface.md) e [contratos](docs/arquitetura/diagnostico-e-contratos.md).

Cadastro comum em `PartnerService`/`infra.parceiros`, consultado pelo Estoque via `PartnerDirectory`. Fabricante pertence ao lote; fornecedor e referência documental pertencem à entrada. Consulte [parceiros](docs/dominio/parceiros.md) ao alterar esses vínculos. Preservar texto legado sem associação automática; validação humana pendente.

PF/PJ e CPF/CNPJ opcional estão na evolução 010. Documento integral exige manutenção cadastral e não deve ser projetado em listagens/seletores ou copiado em movimentos/auditoria. Preservar classificação nula dos cadastros anteriores até conferência; aceitar CNPJ numérico e alfanumérico.
