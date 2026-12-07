# Instruções para trabalhar no OFIR ERP

## Assistente local de materiais — 07/12/2026

Usuário autorizou experiência com Ollama para interpretar pedidos de quantidade de produto, consultar ficha técnica e conferir matéria-prima. Painel em Estoque, contratos existentes de Produção/Estoque, cálculo decimal no servidor e escolha explícita de ficha quando ambígua. Consulta da composição direta; não reabre PCP, pedidos de venda ou criação automática de OP. Sem movimentos, reservas, compras ou concessão de permissões. A referência visual posterior autorizou preparar uma requisição com faltas: abrir formulário existente, recalcular no servidor, exigir permissões próprias e persistir somente em Salvar requisição. [Contrato da preparação](docs/dominio/compras.md#preparação-pelo-assistente-de-materiais--07122026). Modelo local `llama3.2`, MEAI/OllamaSharp e ferramentas fechadas. [Contrato](docs/dominio/producao.md#assistente-de-materiais-com-ollama--07122026) e [operação](docs/operacao/ambiente-local.md#assistente-de-materiais-com-ollama--07122026). Aceite funcional depende da experimentação do usuário.

## Atualização vigente — 27/11/2026

Documento do pedido aprovado autorizado em 27/11/2026: prévia, impressão pelo navegador, download direto de PDF e evolução do cadastro do emitente. Comercial vem da aprovação imutável; emitente é o cadastro atual da unidade, com origem/versões explícitas. CNPJ/IE/endereço/contato pertencem ao estabelecimento; razão social/nome fantasia à empresa. Migration 028 aditiva, sem concessões de acesso ou dados inferidos. Documento exige consulta de Compras na unidade e aprovação registrada; cancelados recebem destaque histórico, anteriores sem aprovação não são aprovados retroativamente. Manutenção continua por `organizacao.gerir` na matriz. Implementado localmente e tecnicamente verificado; revisão funcional desta fatia pendente. [Regras](docs/dominio/compras.md#documento-do-pedido-aprovado--27112026), [emitente](docs/dominio/empresas-e-filiais.md#identificação-do-emitente--27112026) e [estado](docs/planejamento/erp-103-compras.md#documento-do-pedido-e-cadastro-do-emitente--27112026). Gerar/baixar/imprimir não registra envio externo. Aceites anteriores preservados.

Em 27/11/2026, após informar as validações manuais, o usuário confirmou: “Item 1 considere aprovado”. Aceite abrange a entrega atual de aprovação/cópia de pedidos e os últimos ajustes visuais de Compras, substituindo suas pendências funcionais; não discrimina cenários executados. Autorizou organizar e realizar os commits locais e direcionou a continuidade para levantar o que falta para fechar Compras. [Aceite e levantamento](docs/planejamento/erp-103-compras.md#aceite-e-direção-de-fechamento--27112026). A empresa piloto ainda não deu aceite formal; seguir desenvolvendo para entregar um sistema funcional quando houver esse aceite, sem tratar sua ausência como bloqueio do desenvolvimento nem presumir autorização industrial. Pedidos de venda/PCP continuam adiados; alçadas adicionais não são requisito de fechamento do fluxo atual.

Aprovação de Compras autorizada e implementada localmente em 24/11/2026: **somente no pedido**, por `compras.aprovar` e consulta na unidade, sem limites de valor, alçadas ou regras adicionais. Pedido aprovado é **imutável**; correção por cancelamento e novo pedido, com cópia rastreável para novo rascunho e aprovação própria, preservando recebimentos. Novos pedidos exigem aprovação antes de receber; anteriores mantêm marcador e processamento aceito, sem aprovação retroativa. Bootstrap habilita somente o administrador local conhecido; demais contas exigem concessão explícita. Aceite funcional confirmado em 27/11/2026. [Contrato](docs/dominio/compras.md#contrato-da-implementação--24112026), [estado/evidências](docs/planejamento/erp-103-compras.md#aprovação-do-pedido--refinamento-de-24112026) e [manual](docs/validacao/compras.md#aprovação-e-cópia-de-pedidos--evolução-de-24112026).

Cotações do ERP-103 implementadas e aprovadas funcionalmente pelo usuário em 24/11/2026, que confirmou: “Então está aprovado, fiz os testes manuais”. Aceite abrange a fatia entregue de cotações vinculadas à requisição, propostas integrais por fornecedor, comparação e escolha manual motivada que gera pedido vinculado. [Escopo vigente](docs/dominio/compras.md#cotações-autorizadas--24112026) e [registro do aceite](docs/planejamento/erp-103-compras.md#aceite-funcional-das-cotações--24112026). Substitui a pendência de revisão funcional dessa fatia, preservando os aceites anteriores; não registrar execução individual de cenários não discriminados pelo usuário nem presumir fechamento de todo o ERP-103, integração/versionamento ou liberação industrial. Alçadas, envio externo, parcial/consolidação, frete/tributos e financeiro continuam posteriores.

Após o aceite de pedido/recebimento, usuário autorizou prosseguir com o ERP-103. Requisições internas e geração integral de um pedido vinculado foram testadas e aprovadas funcionalmente pelo usuário em 24/11/2026: “Perfeito, testado e aprovado”. Consultar [aceite e escopo vigente](docs/planejamento/erp-103-compras.md) e [regras](docs/dominio/compras.md). Permissões próprias de requisição preservam o acesso comercial separado. Uma requisição por pedido nesta fatia; alçadas, conversão parcial/consolidação, envio externo, frete/tributos e financeiro continuam posteriores. Este aceite substitui a pendência funcional dessa evolução, sem registrar execução individual de cenários não informados nem presumir fechamento de todo o ERP-103, integração/versionamento ou liberação industrial.

Em 24/11/2026 o usuário declarou fechados **pedido de compra e recebimento de materiais**. Aceite funcional da primeira entrega do ERP-103 e dos leiautes aprovados registrado em [planejamento](docs/planejamento/erp-103-compras.md) e [manual](docs/validacao/compras.md). Esse aceite substitui as pendências humanas anteriores desses fluxos; não registrar novos cenários como executados sem evidência. Requisições evoluem na fatia atual; alçadas, frete/tributos e contas a pagar continuam posteriores.

Em 23/11/2026 o usuário declarou validado o item 1 da revisão: fluxos atuais de cadastros, acessos, estoque e produção por OP direta, incluindo materiais, apontamentos, perdas, qualidade e estornos implementados. Este aceite funcional substitui as pendências funcionais anteriores desses fluxos citadas no contexto abaixo; integração/revisão de código e uso industrial seguem seus marcos próprios. Fontes atualizadas: Sprints 02/03/04 e docs/planejamento/README.md. Não registrar nova execução de cenários sem evidência.

Pedidos e necessidade de produção ficam para quando forem trabalhados os **pedidos de venda**; não implementar agora. ERP-103 autorizado em 23/11/2026: pedido direto, recebimento parcial/integral vinculado ao Estoque, saldo e cancelamento. Excesso bloqueado; preço comercial em R$. Primeira entrega validada funcionalmente pelo usuário em 24/11/2026. Consulte [escopo](docs/planejamento/erp-103-compras.md), [regras](docs/dominio/compras.md) e [manual](docs/validacao/compras.md) antes de alterar o fluxo. Requisições evoluem na continuidade de 24/11; alçadas, tributos/frete e contas a pagar ficam posteriores.

## Contexto essencial

ERP industrial em monólito modular. Stack definida: .NET 10 LTS, ASP.NET Core/Blazor Interactive Server, MudBlazor, PostgreSQL 18, Npgsql, Dapper e DbUp. O repositório contém a especificação, a fundação executável e o acesso/cadastros da Sprint 02, com validação humana pendente. Sprint 03 com escopo funcional implementado localmente e em validação: entradas/saídas, saldos, extrato, idempotência, reservas por titular, estornos e transferências com expedição, trânsito, recebimentos parciais, avarias/recusas e retorno. Aceite humano e integração permanecem pendentes. Sprint 04 iniciada por autorização do usuário em 16/11/2026: primeiro fluxo interno de produção implementado localmente e em validação, com fases/postos, composição/roteiro versionado, ordem preservada, responsáveis, apontamentos parciais sequenciais, empenho e consumo real por etapa com previsto preservado, entrada do produto na fase final, genealogia/outbox atômicos e estorno integral. Ordens anteriores preservam seu modelo de consumo. Perdas/refugos com motivo, empenho na liberação, consumo parcial por fase, entrada parcial e aprovação quantitativa estão implementados localmente desde 17/11/2026, com revisão humana pendente. Paralelismo, retrabalho e terceirização funcional continuam pendentes de refinamento. Revisão humana ao final foi autorizada, sem aceite presumido. Consulte [produção](docs/dominio/producao.md) e seu [manual/roteiro de revisão](docs/validacao/producao.md). Consulte o estado e as evidências da história antes de presumir conclusão.

Administração de contas/permissões por unidade e troca de senha estão implementadas localmente. A validação humana da Sprint 02 continua pendente; o usuário autorizou prosseguir no desenvolvimento sem presumir esse aceite. Consulte o [roteiro pendente](docs/validacao/acesso-e-cadastros.md).

Em 16/11/2026, o cadastro de lotes ganhou fabricação/validade, referências de origem e qualidade integral com histórico. Novos lotes iniciam Liberados por decisão do usuário. Vencimento/interdição impede uso nos contratos de estoque; recebimentos/estornos preservam o físico. A evolução antecipou parte da ERP-044; a produção já possui fluxo funcional local, ainda com validação humana pendente. Consultar [cadastros](docs/dominio/cadastros.md) e [estoque](docs/dominio/estoque.md) antes de alterar esses controles.

Fluxo de produção autorizado em 17/11/2026: novas versões com fases configuradas (modelo 3) empenham toda a composição na liberação da OP, consomem por fase com baixas parciais e registram processadas/aprovadas/perdas com motivo. Fase geradora entra o acabado por parcela, com bloqueio quantitativo quando exige qualidade; aprovação parcial exige estoque.qualidade e não muda a situação global do lote. Conclusão/encerramento/cancelamento conciliam sobras; cancelamento preserva efeitos confirmados. Modelos 1/2 e ordens anteriores preservados. Regras vigentes no início de [produção](docs/dominio/producao.md); trechos datados anteriores documentam a evolução. Revisão humana continua pendente.

## Consulta por tarefa

Decisão vigente de 23/11/2026: PCP/Sprint 07 adiado para uso operacional por solicitação do usuário, que considerou o fluxo complexo para o momento. Produção segue por OP criada diretamente e execução manual, sem carteira, calendários, tempos ou carga como pré-requisitos. Necessidades de produção serão refinadas quando os pedidos forem incorporados ao fluxo; não antecipar essa implementação. Menu não oferece Carteira e planejamento. Base local de 18/11 (cinco histórias, migration 023, dados/vínculos e evidências técnicas) preservada, sem aceite humano, exclusão ou rollback presumidos. Consulte [decisão/sprint](docs/planejamento/sprints/07-pcp-basico.md), [PCP preservado](docs/dominio/pcp.md) e [produção vigente](docs/dominio/producao.md).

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

* Decisão de 24/11/2026 para uso também em tablet: ações operacionais/navegação entre documentos com aparência de botão, alvo de toque de pelo menos 48 px, espaçamento e foco visível. Principal dourado e secundárias contornadas; evitar links de texto soltos para copiar, cancelar, voltar, origem e paginação. Detalhes do pedido adequados em cartões, com resumo/ações e itens responsivos. Aplicar nas novas telas e adequações; fonte em [Interface](docs/arquitetura/interface.md#botões-e-detalhes-para-toque--24112026).

* Decisão de 24/11/2026: entradas monetárias e decimais usam componente próprio de valor, sem spinner/setas de incremento. Apresentação pt-BR, teclado decimal no celular, valores alinhados à direita e identificação R$ nos campos monetários. Manter precisão do domínio (preço unitário até seis casas; não reduzir para duas), rascunho e contrato numérico do servidor. Implementação compartilhada e regras em [Interface](docs/arquitetura/interface.md).
* Padrão de leiaute aprovado pelo usuário em 24/11/2026 para todas as telas de lançamento de registros (entradas, saídas, compras e operações semelhantes): identificação e itens em blocos à esquerda; resumo da operação e ações de confirmação/cancelamento à direita, acompanhando a rolagem. Campos numéricos compactos e itens em linha quando houver espaço. Em telas menores, resumo abaixo dos itens e campos adaptados à largura. Manter branco/grafite/dourado, pesquisa no próprio combo e apoios no painel direito. Referência visual: Novo pedido de compra; fonte principal em [Interface](docs/arquitetura/interface.md). Resumo usa apenas informações pertinentes à operação; aprovação do leiaute não equivale a aceite funcional de Compras nem a adequação já realizada nas outras telas.
* Filial é sempre extensão da empresa matriz. Use estabelecimentos (matriz/filial) da mesma empresa, com autorização explícita por unidade. Consulte [empresas e filiais](docs/dominio/empresas-e-filiais.md) ao alterar esses vínculos.
* Decisão de 16/11/2026: uma empresa por instalação; empresa/matriz padrão Matriz para configurar, novas unidades sempre filiais. Preservar IDs técnicos e isolamento. Depósitos vinculados à unidade autorizada, explicitamente exibida no cadastro; transferência valida depósito contra unidade também no servidor/banco.
* Telas de apoio a uma operação abrem em painel lateral direito na mesma tela, preservando campos, chave e posição da operação principal. Em celular, usar painel modal adaptado à largura; fechar/Escape devolve foco ao acionador. Não abrir outra aba/janela por padrão. Consulte docs/arquitetura/interface.md.
* Seletores de cadastro e roteiro sempre pesquisam dentro do próprio combo. Não criar campo de busca ou botão Pesquisar separado para alimentar um seletor; seguir docs/arquitetura/interface.md.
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
