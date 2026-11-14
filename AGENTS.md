# Instruções para trabalhar no OFIR ERP

## Contexto essencial

ERP industrial em monólito modular. Stack definida: .NET 10 LTS, ASP.NET Core/Blazor Interactive Server, MudBlazor, PostgreSQL 18, Npgsql, Dapper e DbUp. O repositório contém a especificação, a fundação executável e a base de acesso da Sprint 02. O módulo Estoque já possui os cadastros básicos; movimentações, reservas e produção funcional ainda não estão implementadas. Consulte o estado e as evidências da história antes de presumir conclusão.

## Consulta por tarefa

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
| Deploy, migration, backup ou monitoramento | [Operação](docs/operacao/implantacao-e-recuperacao.md) |
| Implementação ou homologação do primeiro fluxo completo | [Validação](docs/validacao/primeiro-incremento.md) |

Mudanças em casos de uso e acesso a dados também exigem consultar segurança para os aspectos de autorização e empresa. O [índice](docs/README.md) orienta a manutenção; não é necessário lê-lo em toda tarefa.

## Organização

* Filial é sempre extensão da empresa matriz. Use estabelecimentos (matriz/filial) da mesma empresa, com autorização explícita por unidade. Consulte [empresas e filiais](docs/dominio/empresas-e-filiais.md) ao alterar esses vínculos.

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
