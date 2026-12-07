# Executar o OFIR Localmente

## Assistente de materiais com Ollama — 07/12/2026

Usa o Ollama instalado no Windows e o modelo com ferramentas `llama3.2`. Preparação: abrir o Ollama e executar `ollama pull llama3.2` uma vez. Conferir com `ollama list`; se o servidor estiver parado, iniciar o aplicativo Ollama. Não iniciar um segundo servidor na porta ocupada.

Em `appsettings.json`, `Assistant:Enabled` habilita a experiência, `Assistant:Endpoint` aponta para `http://localhost:11434` e `Assistant:Model` seleciona `llama3.2`. Overrides seguem a configuração ASP.NET (`Assistant__Model`, etc.). Endpoint aceita somente loopback, sem credenciais na URI. Ausência do modelo/servidor devolve orientação de indisponibilidade. `llama3:latest` do exercício inicial de chat não oferece ferramentas; não usá-lo nesta experiência. Não exige Docker, Azure ou chave de API.

Após recompilar/reiniciar pelo `iniciar.bat`, abrir Estoque → Saldos e movimentações. **Assistente de materiais** aparece para quem possui consulta de estoque/produção e gestão de produção na unidade. Digitar produto e quantidade na unidade base. Exemplos aceitos: 2000, 2 mil, 2.000 e 2,5 mil. Expressões ambíguas pedem confirmação em algarismos; não são truncadas nem substituídas pela quantidade da mensagem anterior. Quando houver várias fichas, escolher uma nos botões. Conferir tabela e instante da consulta; os números e unidades do resumo são os mesmos do domínio. A consulta é de todos os depósitos da unidade, independentemente dos filtros da tela de Estoque. Composição direta, sem explosão de subprodutos ou reserva. A primeira resposta em CPU pode demorar enquanto carrega o modelo; geração limitada a três minutos e uma solicitação local por vez.

Nova conversa inicia contexto vazio. Fechar painel preserva conversa da página; navegar/recarregar perde o ID no navegador. Interromper espera cancela a solicitação e preserva mensagem. Expiração/reinício perde o contexto temporário; pesquisar novamente se uma escolha antiga não estiver disponível. Sem cadastro sintético automático em `ofir_dev`. [Contrato e limites](../dominio/producao.md#assistente-de-materiais-com-ollama--07122026).

Aprovação de pedidos ERP-103 (24/11/2026): migration **027** aditiva. Validar build/testes em PostgreSQL descartável, verificar backup/restauração isolada e aplicar com host parado. `Initialize-LocalAccess.ps1` concede `compras.aprovar` somente ao OFIR.ADMIN conhecido; demais contas exigem delegação explícita por unidade. Prontidão exige 027. Não criar aprovações retroativas: pedidos anteriores mantêm marcador próprio e processamento aceito. [Contrato e compatibilidade](../dominio/compras.md#contrato-da-implementação--24112026).

Cotações ERP-103 (24/11/2026): migration **026** aditiva. Compilar e testar em PostgreSQL descartável, conferir cópia/restauração isolada da base existente e aplicar com host parado. Menu **Compras → Cotações de compra**, exigindo consulta comercial/de requisições; manutenção exige gestão de compras já existente. Sem concessões novas ou registros operacionais pelo setup. Prontidão passa a exigir migration 026. [Regras](../dominio/compras.md#cotações-autorizadas--24112026).

Continuidade ERP-103 (24/11/2026): migration 025 aditiva acrescenta requisições internas, histórico e geração integral de pedido vinculado. Preservar cópia com restauração isolada verificada antes de aplicar; bootstrap concede `compras.requisicoes.consultar/gerir` somente ao OFIR.ADMIN conhecido. Menu **Compras → Requisições de compra**; setup não cria registros operacionais. Prontidão exige migration 025. [Regras](../dominio/compras.md#continuidade-autorizada--24112026).

ERP-103 (23/11/2026) acrescenta migration 024 aditiva. Antes de aplicar em base existente, manter cópia com restauração isolada verificada (`scripts/Test-Recovery.ps1`). Após migration, `Initialize-LocalAccess.ps1` habilita Compras somente para OFIR.ADMIN local conhecido; demais contas exigem delegação explícita por unidade. Menu **Compras → Pedidos de compra**; nenhum pedido ou recebimento é criado pelo setup. [Escopo](../planejamento/erp-103-compras.md) e [roteiro humano](../validacao/compras.md).

Sprint 06 acrescenta candidato versionado, qualificação descartável, diagnóstico e drenagem: [procedimento de demonstração](demonstracao-e-qualificacao.md). Migration 022 permite ler o journal DbUp para prontidão de versão, mantendo sua escrita proibida ao runtime. Não há nova concessão de permissão de usuário. Ensaio de recuperação passa a reconciliar físico/reservado/bloqueado, sem ajustar saldos.

## Documento de compra e emitente — 27/11/2026

Migration **028** aditiva, sem dados reais ou concessões de acesso. Compilar e testar em PostgreSQL descartável; aplicar com host parado após backup/restauração isolada conferidos. Prontidão exige 028. Configurar empresa (razão social/nome fantasia) e editar matriz/filial (CNPJ/endereço/contato) em Organização. Documento do pedido está nos detalhes de compras com aprovação registrada; prévia, impressão e PDF exigem consulta na unidade.

Fontes Bitstream Vera e avisos de licença seguem no pacote, sem depender de fontes do Windows ou serviço externo para gerar PDF. PDFsharp/MigraDoc fixado em 6.2.4 (MIT), com `System.Security.Cryptography.Pkcs` 10.0.15 explícito para substituir a versão transitiva vulnerável; manter locks e auditoria de dependências. Licença da biblioteca em `wwwroot/licenses/PDFsharp-6.2.4.txt`, fontes em `wwwroot/fonts/documents/`. [Contrato](../dominio/compras.md#documento-do-pedido-aprovado--27112026).

## Simulador da Sprint 05

`scripts/Integration-Simulator.ps1 -Action Init` cria chaves exclusivas e protegidas do simulador local, sem sobrescrever as existentes. Reiniciar carrega só a chave pública no host Development. Acessos precisam ser autorizados em Administração → Acessos de integração; o script `-Action Token -Subject <identificador técnico>` salva um token local de cinco minutos sem exibi-lo. Consultar/Apontar/Status exigem contexto explícito; Apontar usa arquivo JSON e o UUID original, sem repetição automática. [Contrato e configuração](../arquitetura/integracoes-e-resiliencia.md).

O worker é habilitado explicitamente em `appsettings.Development.json`; outros ambientes ficam desativados por padrão. Seu único destino é o simulador durável, sem efeitos de negócio ou envio externo. O bootstrap administrativo local inclui `integracoes.gerir` somente para OFIR.ADMIN na matriz padrão, sem autorizar perfis automaticamente; outras unidades dependem da administração de acessos. As migrations 020/021 criam acompanhamento de entrega/recebimento e perfis, sem alterar movimentos antigos. Preservar cópia antes da atualização e executar a suíte com PostgreSQL nativo isolado.

Migration 018 (17/11/2026): aplicar com o host parado pelo gerenciador local, depois de compilar e validar em banco descartável. Adiciona recebimentos 1:N e vínculos aos movimentos de entrada, sem agrupar movimentos antigos, mudar saldos ou conceder permissões. Cabeçalho/itens ficam imutáveis para o runtime; estornos continuam pelo contrato de movimentos. Consultar [recebimentos](../dominio/estoque.md#recebimentos-com-vários-itens--17112026).

Migration 017 (17/11/2026): aplicar pelo fluxo local com host parado. Preserva ordens/versões antigas e não reserva nem bloqueia saldos retroativamente. Configurar explicitamente as fases e criar nova versão do roteiro para adotar o empenho na liberação e a qualidade quantitativa. Nenhuma concessão de acesso ou criação de dados reais é feita pela migration. Consultar [manual de produção](../validacao/producao.md#novo-fluxo-configurado--17112026).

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

Abrir [OFIR local](http://127.0.0.1:5180). O host usa HTTP apenas em loopback no ambiente Development; fora dele, exige HTTPS. Acesso, cadastros mínimos, entradas/saídas, reservas manuais e estornos estão implementados localmente. Transferências estão implementadas na ERP-035; produção funcional continua pendente. O host não executa migrations ao iniciar.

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

Inicie pelo `iniciar.bat` e acesse http://127.0.0.1:5180. A entrada exige login e leva ao Início quando existe uma única unidade autorizada; com várias, `/acesso` permite escolher a unidade. O menu lateral abre os cadastros e a administração conforme as permissões. Empresa/unidade ficam no cabeçalho; Trocar unidade retorna à seleção e Sair remove o cookie. Em telas pequenas, use Menu principal para expandir/recolher as opções. Os dados do protótipo de apontamento continuam fictícios e separados dessas tabelas, acessíveis em `/prototipo/apontamento`.

Testes da migration 002 ampliaram a verificação de banco vazio, reaplicação e autorização: matriz/filiais da mesma empresa, uma matriz por empresa, login, bloqueio de tentativas, permissões e usuário inativo. Verificações HTTP locais confirmaram CSRF, login/logout e rejeição de unidade indevida pela tela e API.
CI da primeira entrega de acesso aprovada: [execução 43637978630](https://github.com/AdecioJunior/OFIR-ERP/actions/runs/43637978630), commit a0a47c4. Não equivale à conclusão dos cadastros ERP-022, da auditoria transacional ERP-023 ou à liberação de produção.

## Cadastros persistentes

Use o botão Abrir cadastros em cada unidade de /acesso. Na matriz, use Empresa, matriz e filiais para editar os dados locais e criar as filiais reais. A migration 003 é aplicada pelo iniciar.bat antes de subir o host. Regras, permissões e evidências estão em [cadastros](../dominio/cadastros.md). Nenhuma informação real de filial ou produto foi inventada nesta preparação.

## Administração de acessos

A migration 004 também é aplicada antes de iniciar o host. Para habilitar `acessos.gerir` no administrador local existente, reexecute `./scripts/Initialize-LocalAccess.ps1` com o host parado; a senha existente é preservada. A tela `/usuarios` administra somente a unidade selecionada, sem cadastrar pessoas ou filiais reais automaticamente. Novas contas exigem troca da senha inicial em `/conta/senha`; o usuário também pode acessar essa página para trocar sua própria senha. Trocar a senha exige novo login em todas as sessões anteriores.

Regras e limites estão em [segurança](../arquitetura/seguranca.md#administração-de-acessos--evolução-de-15112026). O [roteiro humano](../validacao/acesso-e-cadastros.md) permanece pendente. Recuperação de senha perdida e provisionamento de produção ainda exigem implementação/procedimento próprios.

Os testes agora incluem um host HTTP temporário sobre o banco descartável. Compile a solução em Release antes de chamar diretamente `dotnet test --no-build`; `Test-Local.ps1` já faz essa preparação e limita a execução de build a um nó. Chaves de teste ficam em `.local/http-test-keys`, sem dados reais e fora do Git. O host aceita `DataProtection__KeysPath` para configurar diretório de chaves; em produção, definir proteção de acesso, criptografia apropriada e recuperação dessas chaves, sem reutilizar as de testes.

## Estoque — primeiro incremento da Sprint 03

As seções de incremento registram a evolução local. A situação atual das transferências e permissões está na [ERP-035](#transferências-entre-unidades--erp-035), sem substituir os aceites humanos pendentes.

A migration 005 cria saldos, movimentos e controle idempotente. Com o host parado, aplicar migrations e reexecutar `Initialize-LocalAccess.ps1` para conceder `estoque.consultar` e `estoque.movimentar` somente ao administrador local conhecido na matriz local. A migration não promove usuários existentes. Para outras contas/unidades, conceder explicitamente as permissões em Usuários e permissões, por um administrador que já as possua.

No Início/menu, abrir Estoque → Saldos e movimentações para consultar. O botão Nova movimentação abre a inclusão; confirmar ou cancelar retorna à consulta preservando os filtros. Registrar quantidades na unidade base do produto; movimentos confirmados aparecem no extrato, com saldo por posição e unidade. Não há cadastro/movimentação fictícia automática em `ofir_dev`. Bloqueios/avarias e transferências continuam pendentes. Validar com dados sintéticos conforme o [roteiro humano de estoque](../validacao/estoque.md), sem presumir aceite do piloto.

## Reservas e estornos — ERP-033

A migration 006 adiciona reservas, eventos e controles de estorno. Com o host parado, aplicar migrations e reexecutar `Initialize-LocalAccess.ps1` para habilitar `estoque.reservar` e `estoque.estornar` somente ao administrador local da matriz local, preservando a senha. Para outros usuários/unidades, atribuir explicitamente as permissões pelo administrador autorizado.

Minhas reservas permite reservar, consumir e liberar parcialmente as reservas do próprio usuário. Consumir também exige movimentação. Detalhes/Estornar ficam na linha do extrato; quantidade e motivo são obrigatórios. Um consumo estornado retorna ao físico e à reserva, não ao disponível livre. Reservas ligadas a OPs, supervisão de reservas alheias e logística continuam fora desta entrega.

Para operar, treinar e apresentar, usar o [manual operacional](../validacao/reuniao-inicial.md), incluindo conceitos, passos e exercício de conferência dos saldos. As capturas opcionais de testes usam `OFIR_PREVIEW_DIRECTORY` absoluto e guardam somente HTML sintético sem tokens, fora do banco local; não são dados reais de demonstração nem aceite humano.

## Transferências entre unidades — ERP-035

Com o host parado, aplicar migration 007 e reexecutar `Initialize-LocalAccess.ps1`. O bootstrap preserva senha/cadastros e acrescenta `estoque.expedir`, `estoque.receber` e `estoque.destinar` somente ao administrador local conhecido na matriz local. Para outras unidades, as permissões precisam de concessão explícita; nenhuma filial/conta/mercadoria real é inventada.

Abrir Estoque → Transferências entre unidades: consulta com Nova expedição e Detalhes na linha. Expedir na origem, receber na unidade de destino; ocorrências permitem destinar parcelas para nova entrega, retorno ou avaliação/liberação conforme seu tipo. Receber retorno é ação da origem e mantém a quantidade bloqueada até avaliação. Não estornar isoladamente movimentos logísticos: os detalhes oferecem vínculo à transferência. Procedimentos e limites no [manual](../validacao/reuniao-inicial.md#transferir-entre-unidades), regras em [estoque](../dominio/estoque.md#transferências-implementadas--erp-035) e aceite humano [pendente](../validacao/estoque.md#transferências--erp-035).

Build Release e suíte PostgreSQL/HTTP aprovados localmente. Os testes usam banco descartável próprio, incluindo concorrência, conservação, rollback e recuperação de formulário; não populam `ofir_dev`. Produção funcional, documentos fiscais, descarte e perdas definitivas continuam fora desta entrega. Registro de conclusão técnica na [Sprint 03](../planejamento/sprints/03-estoque.md#erp-035-e-conclusão-técnica-do-escopo--15112026).

## Lotes com datas, origem e qualidade — 16/11/2026

Migration 008 aplicada localmente. `Initialize-LocalAccess.ps1` acrescenta `estoque.qualidade` somente ao administrador local conhecido na matriz, preservando credenciais e cadastros. Outros vínculos exigem concessão explícita por administrador autorizado; a migration não promove contas.

Cadastros → Lotes abre em consulta, com Novo lote e ações de edição/qualidade/histórico. Novos lotes iniciam Liberados, conforme decisão do usuário. Datas e referências de origem são opcionais; alterações de datas existentes também exigem qualidade. Conferir alcance empresarial do lote antes de bloquear/liberar. Regras e campos em [cadastros](../dominio/cadastros.md#evolução-do-lote--16112026), efeitos em [estoque](../dominio/estoque.md#validade-e-qualidade-integral-do-lote--16112026) e operação no [manual](../validacao/reuniao-inicial.md#cadastrar-e-controlar-um-lote).

Build Release sem avisos/erros e `Test-Local.ps1` aprovados com oito migrations reaplicáveis em banco PostgreSQL descartável. Testes `StockLotChecks`/`StockLotHttpChecks` verificam datas/limites, campos persistidos, permissão específica, impedimento de uso, recebimento após interdição, validade inclusiva do dia, replay, conflito, rollback e corrida interdição/consumo. Consulta, edição e qualidade conferidas visualmente com HTML sintético de testes, inclusive largura estreita de 500 px. Host reiniciado e pronto; nenhum lote fictício inserido em `ofir_dev`. Aceite humano permanece pendente e produção funcional não foi iniciada por esta evolução.

## Parceiros e origem estruturada — 16/11/2026

Aplicar migration 009 pelo fluxo local existente antes de iniciar o host. Não criar parceiros fictícios nem converter nomes antigos automaticamente. Cadastros → Parceiros permite incluir fornecedor, fabricante ou ambos; Lotes seleciona fabricante; Entrada informa fornecedor e referência opcional. Permissões existentes são reaproveitadas. Testes usam PostgreSQL descartável exclusivo e verificam vínculos, autorização, concorrência, rollback, reenvios, preservação legada e formulários HTTP. A validação humana continua pendente em [estoque](../validacao/estoque.md).

Migration 010 evolui parceiros para PF/PJ e documento opcional. Cadastros antigos preservam tipo nulo até conferência; documento não é deduzido nem preenchido automaticamente. Não utilizar documento real em testes/capturas. Identificação fiscal não modifica a forma de vincular fornecedor à entrada, que continua pelo UUID.

Migration 011 acrescenta tipo operacional opcional ao produto. Registros existentes continuam com tipo não informado até conferência em Cadastros → Produtos. Não há preenchimento por inferência nem alteração de saldo/movimentos. Regras em [cadastros](../dominio/cadastros.md#tipo-do-produto--16112026).

Migration 012 restringe inclusão/exclusão de empresa pela conta runtime. Rodar `Initialize-LocalAccess.ps1` para preparar a empresa e matriz padrão denominadas Matriz; apenas os textos padrão antigos ainda não configurados são atualizados, preservando nomes/códigos já personalizados, IDs, filiais, depósitos e movimentos. O bootstrap rejeita empresas extras para revisão do banco configurado. Cadastros abrem em consulta; Empresa e filiais separa configuração da empresa de inclusão de filiais. Depósitos exibem a unidade de vínculo, obrigatória e imutável.


## Consumo real e empenho por etapa — migration 015

Com o host parado, aplicar pelo fluxo local de migrations. Ordens e versões anteriores mantêm modelo 1; apenas seus vínculos de insumo recebem a sequência final para preservar o comportamento. Nenhum saldo, movimento ou apontamento existente é reescrito. Novo roteiro salvo usa modelo 2; copiar versões antigas para configurar a etapa de consumo. Empenhar/liberar utiliza gestão de produção já concedida explicitamente; não há promoção de permissões ou criação de materiais na migration. Revisar o [manual de produção](../validacao/producao.md) antes da validação humana.

## PCP básico — migration 023

Com o host parado, aplicar pelo fluxo local após build/testes em banco descartável. A migration acrescenta carteira/histórico, revisões de calendários/tempos e preparações de carga, sem converter OPs antigas ou atribuir jornada/tempos retroativos. Mantém as permissões existentes de produção, sem concessões automáticas. Prontidão passa a exigir schema 023; o candidato de demonstração da Sprint 06 continua como artefato histórico e não é atualizado por esta implementação. Operação e validação humana em [PCP](../validacao/pcp.md).
