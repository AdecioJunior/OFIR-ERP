# Executar o OFIR Localmente

## Requisitos e Isolamento

.NET SDK 10.0.403, PowerShell 7, Git e PostgreSQL 18. O SDK exato está fixado em `global.json` para que os assets internos do ASP.NET coincidam com o lock de pacotes; atualizar SDK e locks juntos. No Windows, os scripts procuram os binários em `C:\Program Files\PostgreSQL\18\bin`; `Setup-Local.ps1` e `Stop-LocalDatabase.ps1` aceitam `-PgBin` para outro caminho. Sem Docker, Compose ou Testcontainers.

O setup usa os binários instalados para manter uma instância própria em `127.0.0.1:55432`, com dados em `.local/postgres`. Não altera o serviço existente em 5432 e não precisa da senha de outros projetos. O processo é manual, sem registro de serviço ou inicialização automática com o Windows. Se a porta já estiver ocupada, resolver o conflito sem encerrar serviços desconhecidos.

Credenciais aleatórias ficam em `.local/secrets.json`, ignoradas pelo Git. O diretório tem acesso restrito ao usuário atual no Windows e modo 700 no Linux. Não publicar arquivos de `.local`, logs ou variáveis contendo credenciais. O setup não reinicializa um cluster existente; preservar dados e credenciais juntos.

Contas: `ofir_admin` administra somente esta instância de desenvolvimento; `ofir_migrator` possui o banco e executa DDL; `ofir_app` é a conta do host, sem privilégios de criação. Esse bootstrap local não substitui provisionamento e gestão de segredos de produção.

## Menu de Manutenção no Windows

Dê dois cliques em `iniciar.bat`, na raiz. O menu permite iniciar, encerrar o host, reiniciar/recompilar, consultar status, aplicar migrations com o host parado, consultar logs e encerrar host e banco OFIR. Sair do menu mantém os processos no estado atual.

Iniciar prepara o PostgreSQL exclusivo, restaura pacotes bloqueados, compila, aplica migrations e abre o host em segundo plano. Não abre janelas auxiliares. A aplicação fica em http://127.0.0.1:5180. Um host já iniciado não é duplicado. Para compilar alterações, use Reiniciar. Uma porta ocupada por processo não reconhecido provoca erro, sem encerrá-lo.

O gerenciador só encerra executáveis `Ofir.Web.exe` dos diretórios de build Debug/Release deste checkout. O encerramento do host é imediato e destina-se ao desenvolvimento local; não é o procedimento de drenagem de operações de produção. Parar o banco chama apenas `pg_ctl` para `.local/postgres`; os dados são preservados e outros serviços PostgreSQL não são alterados.

Os logs do host ficam em `.local/web.log` e `.local/web-error.log`, substituídos ao iniciar uma nova execução. O menu mostra as últimas 30 linhas. Exige PowerShell 7: procura no PATH, na instalação convencional e no runtime do Codex já disponível nesta máquina.

Também aceita comandos diretos:

```bat
iniciar.bat Start
iniciar.bat Status
iniciar.bat Restart
iniciar.bat Stop
iniciar.bat StopAll
iniciar.bat Migrate
iniciar.bat Logs
```

## Preparar e Executar

Na raiz do repositório, em PowerShell 7:

```powershell
./scripts/Setup-Local.ps1
dotnet restore Ofir.sln --locked-mode
dotnet build Ofir.sln -c Release --no-restore
./scripts/Migrate-Local.ps1
./scripts/Start-Local.ps1
```

Abrir [OFIR local](http://127.0.0.1:5180). O host usa HTTP apenas em loopback no ambiente Development. Produção aplica HTTPS; autenticação e operações de negócio ainda serão implementadas. O host não executa migrations ao iniciar.

O script de inicialização mantém o terminal ocupado. Para parar o host, usar Ctrl+C. Em outro terminal:

```powershell
./scripts/Test-Local.ps1
./scripts/Stop-LocalDatabase.ps1
```

O teste exige PostgreSQL real e falha se não houver configuração. Cria um banco `ofir_test_<uuid>` vazio, aplica migrations duas vezes, confere schemas e permissões e remove somente esse banco ao terminar. Um teste de arquitetura também verifica o grafo permitido de referências entre projetos. O teste de integração só aceita a instância OFIR em loopback:55432, com usuário `ofir_admin` e banco administrativo `postgres`.

Executar `Setup-Local.ps1` novamente inicia o banco parado e preserva dados e senhas. Para retomar o host, repetir migrations e `Start-Local.ps1`. Não apagar `.local` para resolver problemas sem avaliar os dados existentes.

## Estrutura e CI

* `src/Ofir.Web`: host Blazor e endpoints de saúde.
* `src/Ofir.Infrastructure`: acesso técnico por Npgsql e Dapper.
* `src/Ofir.{Producao,Estoque,Qualidade,Compras,Financeiro}`: fronteiras de módulos, ainda sem regras de negócio.
* `tools/Ofir.Migrations`: runner DbUp separado com lock de execução e SQL embarcado.
* `tests/Ofir.Tests`: verificações de arquitetura e integração PostgreSQL.
* `.github/workflows/ci.yml`: restauração bloqueada, build e testes em runner com PostgreSQL 18 nativo, sem containers.

## Evidências Locais — 13/11/2026

* Restore bloqueado passou com os arquivos `packages.lock.json` gerados.
* Build Release passou com zero erros e avisos.
* Dois testes passaram: dependências modulares e banco vazio com reaplicação sem duplicação e conta runtime impedida de criar objetos ou alterar o histórico DbUp.
* Migration aplicada no banco `ofir_dev`.
* HTTP 200 em `/`, `/health/live` e `/health/ready`; página inicial renderizada e conexão com PostgreSQL confirmada. A verificação HTTP não valida interação do circuito Blazor nem qualidade de rede industrial.
* [CI validada no GitHub](https://github.com/AdecioJunior/OFIR-ERP/actions/runs/43477667889): PostgreSQL 18 nativo no Linux, restore bloqueado, build e ambos os testes passaram no commit `6d81ca4`.
* Usuário informou não ter tablet por enquanto. Protótipo interativo e homologação industrial da ERP-012 permanecem pendentes.

## Primeiro Acesso — Sprint 02

Com PostgreSQL OFIR ativo e host parado, execute `./scripts/Initialize-LocalAccess.ps1` uma vez. O comando aplica migrations e prepara um administrador local, uma empresa local e sua matriz para configuração; não cria os dados reais do cliente. O login é `OFIR.ADMIN`; a senha aleatória fica somente em `.local/initial-access.json`, no diretório restrito e ignorado pelo Git. O bootstrap repetido preserva o hash da conta existente e não redefine senhas. Não compartilhar esse arquivo nem copiar sua senha para documentação.

Inicie pelo `iniciar.bat` e acesse http://127.0.0.1:5180/conta/entrar. Depois de entrar, a página `/acesso` lista somente as unidades ativas autorizadas e permite verificar a permissão de consulta. Sair remove o cookie. Os cadastros básicos da ERP-022 estão disponíveis a partir de `/acesso`; a gestão completa de usuários/permissões ainda não está disponível. Os dados do protótipo de apontamento continuam fictícios e separados dessas tabelas.

Testes da migration 002 ampliaram a verificação de banco vazio, reaplicação e autorização: matriz/filiais da mesma empresa, uma matriz por empresa, login, bloqueio de tentativas, permissões e usuário inativo. Verificações HTTP locais confirmaram CSRF, login/logout e rejeição de unidade indevida pela tela e API.
CI da primeira entrega de acesso aprovada: [execução 43637978630](https://github.com/AdecioJunior/OFIR-ERP/actions/runs/43637978630), commit a0a47c4. Não equivale à conclusão dos cadastros ERP-022, da auditoria transacional ERP-023 ou à liberação de produção.

## Cadastros persistentes

Use o botão Abrir cadastros em cada unidade de /acesso. Na matriz, use Empresa, matriz e filiais para editar os dados locais e criar as filiais reais. A migration 003 é aplicada pelo iniciar.bat antes de subir o host. Regras, permissões e evidências estão em [cadastros](../dominio/cadastros.md). Nenhuma informação real de filial ou produto foi inventada nesta preparação.
