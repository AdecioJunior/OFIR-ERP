# Interface Web e Terminais

## Pesquisa contextual de cadastros — 18/11/2026

**Pesquisar** ao lado de seletores abre diálogo nativo na mesma tela, com código/nome, paginação e escolha explícita. Não abre cadastro completo nem envia o formulário. Produto/unidade, depósitos, lotes/endereços, parceiros, fases/postos/responsáveis e destinos de transferência seguem o mesmo padrão. Lotes e endereços dependem do pai; postos são pesquisados pela fase. A seleção retorna foco ao controle e dispara os filtros/cálculos existentes. Escape/Fechar devolve o foco ao acionador. Resultados usam texto seguro, sem HTML de nomes. Erro de sessão/conexão mostra mensagem e referência quando disponível, preservando a digitação.

O texto junto aos formulários informa que a lista inicial é limitada e orienta pesquisar outros registros. As opções atuais são incluídas na leitura inicial por IDs, sem substituir os campos ou carregar o cadastro inteiro. Listas de fases/postos/roteiros têm busca e navegação em páginas de 50; preparar OP pesquisa somente versões liberadas. Requisições ao servidor sempre revalidam autorização/contexto, não confiam em UUID ou atributo HTML.

A retomada do rascunho recompõe linhas dinâmicas e resolve no servidor as seleções ausentes antes de aplicar valores. Preserva referência, quantidades e a mesma chave da operação. Enquanto resolve, o formulário fica ocupado; falha de consulta mantém a cópia salva e orienta recarregar após conferir sessão/conexão. Registro indisponível fica identificado e exige substituição. Nenhum nome de pessoa, documento fiscal ou resposta de pesquisa é acrescentado ao armazenamento do rascunho. Limites e expiração continuam em [privacidade](privacidade.md).

Conferência em Chrome isolado: desktop 1440 px e celular 390 px, sem transbordamento da página; pesquisa sintética com 60 opções, escolha na segunda página e retomada após reload, com campos e UUID da operação preservados. Não houve confirmação de recebimento ou política. Capturas/roteiro locais em `output/foundry-continuacao/`, fora do Git. Os testes PostgreSQL verificam os leitores reais com 60 registros e acesso negado por contexto.

### Política de dados

Administração → Privacidade e retenção abre em consulta por categoria. Criar/editar permite rascunho ou confirmação do acordo, sem prazo padrão. Histórico mostra versão, executor, instante UTC e conteúdo da definição, com paginação. A tela explica a finalidade e distingue registro da política de execução de descarte; não inclui rotinas internas na decisão do usuário. Regras e permissões em [privacidade](privacidade.md#configuração-da-política--18112026).

## Identidade visual OFIR — 17/11/2026

A identidade fornecida pelo usuário usa símbolo octogonal dourado, nome OFIR e assinatura Gestão industrial. O cabeçalho operacional usa a marca horizontal transparente sobre branco; a entrada usa a composição institucional com slogan sobre grafite no desktop e a marca horizontal compacta no celular. O favicon identifica as abas. Os arquivos de uso ficam em `src/Ofir.Web/wwwroot/images/brand/`, copiados dos originais sem alterar as imagens da pasta do usuário.

Grafite estrutura o menu; dourado marca a área atual e os detalhes da identidade. Ações e links usam um tom escuro de ouro para contraste sobre branco, com foco visível. Manter superfícies operacionais claras, textos e formulários em HTML, proporções originais e textos alternativos nas marcas. Peças promocionais não devem ocupar telas de produção/estoque nem substituir informações necessárias à operação. Verde de sucesso/qualidade e vermelho de erro continuam indicando seus estados próprios.

Verificação técnica: build Release sem avisos/erros; entrada real e prévia operacional sintética conferidas no Chrome em 1440 e 390 px, com imagens carregadas e sem transbordamento horizontal. Marca e favicon respondem HTTP 200; aplicação local pronta. Capturas em `output/identidade/`. Não houve envio de formulários de negócio; avaliação humana da identidade permanece pendente.

## Apoio à OP sem perder preenchimento — 17/11/2026

Na conferência de materiais da nova OP, **Conferir estoque deste material** abre um painel lateral contextual. No desktop ele é não modal; em tela estreita usa diálogo modal nativo. Exibe somente posições do material e unidade autorizados, com depósito, lote, endereço, qualidade e saldos, além de paginação. Fechar/Escape devolve o foco ao acionador sem deslocar a página. Sem JavaScript, permanece o link de consulta em outra aba.

**Registrar entrada** e **Abrir estoque completo** são operações de apoio em outra aba do navegador, com material pré-selecionado e **Voltar à OP**. O retorno foca a aba de origem e atualiza somente a conferência de materiais, mantendo os campos e a chave da OP. Retornar manualmente à aba também atualiza a conferência. Operações de apoio têm sua própria confirmação e chave; abrir, consultar, fechar ou retornar nunca libera OP nem lança estoque. Não há MDI de abas internas nesta entrega.

Os formulários transacionais de Estoque/Produção com chave de operação salvam automaticamente o preenchimento durante edição, mudança de campo e saída da página. Rascunhos independentes por usuário e contexto (rota, empresa, unidade e recurso) usam `sessionStorage`, recuperam campos/chave/rolagem e informam o estado ao usuário. Não sobrescrever outros rascunhos válidos para abrir um novo. Expiração, limpeza e campos permitidos em [privacidade](privacidade.md#cópia-temporária-para-retomada-de-estoque--16112026). Recuperação nunca confirma uma operação automaticamente. Regras de autorização e empresa permanecem no servidor.

Mensagens que impedem uma operação devem permitir decidir o próximo passo: identificar o material/recurso, mostrar necessário, disponível e diferença quando aplicável, explicar o efeito da recusa e oferecer uma ação compatível com a permissão do usuário. Termos internos como “uma das posições” não bastam para orientar uma decisão de negócio. Preservar preenchimento e chave da tentativa; consultas preparatórias não produzem efeitos operacionais.

Na nova OP, **Conferir materiais** mostra a necessidade total por material (somando todas as etapas), saldo disponível para reservar e falta, com unidades explícitas. Permite consultar antes de preencher referência/destino do produto. Detalhes separam físico, reservado, bloqueado e livre não utilizável por validade/qualidade/cadastro. Consultas contextuais de estoque exigem sua permissão e usam o painel de apoio descrito acima. A conferência pode ser atualizada sem substituir o formulário. Alterar a quantidade oculta resultados anteriores e orienta conferir novamente. A mensagem de falta de saldo reapresenta essa conferência depois do rollback, com valores atuais; eles podem mudar por concorrência. O destino do acabado não filtra a origem dos insumos. Não exigir consulta prévia como condição artificial para liberação: o comando transacional continua sendo a autoridade final.

No editor de composição/roteiro, definir primeiro a sequência de fabricação, exibida antes da composição. O seletor de fase mostra todas as fases ativas. Controles especiais são opcionais por fase; não exigir confirmação adicional nem exibir “Configurar controles” para as demais. Etapa de consumo lista apenas ocorrências com sequência positiva, fase selecionada e exigência de consumo. Linhas em preparação não viram opções como “10 · Selecione”. Adicionar/remover/alterar etapas atualiza a lista e limpa uma associação que deixou de ser elegível. Sem etapa elegível, orientar definir primeiro uma fase com consumo; a sequência já está acima da composição, sem repetir links em cada insumo. Validações de configuração/consumo continuam no servidor.

Na execução do modelo 3, uma fase com os quatro controles desmarcados usa **Iniciar fase → Concluir fase**. Não exibir campo de quantidade, perdas, consumo, restante ou progresso quantitativo dessa fase. A conclusão tem confirmação própria e observações opcionais; libera a próxima etapa sem movimentar estoque. O histórico identifica o saldo técnico para continuidade sem apresentá-lo como medição do operador. Fases com controles continuam oferecendo a quantidade necessária ao apontamento. A decisão usa a configuração preservada na ordem, mantendo versões anteriores.

O quadro de cada material no apontamento/empenho usa título próprio e consumo padrão em segundo plano. Previsto para a parcela e quantidade real ficam lado a lado, com unidade sempre visível; o campo editável se distingue do valor calculado. A origem fica em grupo separado com depósito/lote e endereço em linha inteira. No celular os campos se empilham, sem cortar seletores. Preservar nomes/IDs, vínculos de rótulos, cálculo decimal, real já editado e validações de lote/endereço ao reorganizar a apresentação.

Verificação do quadro em 17/11/2026: build Release sem avisos/erros e integração HTTP existente aprovada com PostgreSQL descartável. Chrome conferiu a prévia renderizada em 1440 e 390 px, sem transbordamento horizontal; recálculo do previsto e real inicial, preservação do real editado e da origem, unidade visível e observação obrigatória em divergência aprovados. A apresentação inicial de quantidades limita casas a seis e omite zeros finais, sem alterar a precisão do comando. Capturas e verificação de navegador em `output/fases/`. Nenhuma movimentação foi enviada ao banco de uso; aceite visual humano permanece pendente.

## Diretrizes de Interface (Blazor & MudBlazor)

* **Configuração Correta de Interatividade:** No Blazor Web App (.NET 10), o componente raiz `App.razor` permanece estático e a interatividade é habilitada explicitamente no roteador interno:
  ```razor
  <HeadOutlet @rendermode="InteractiveServer" />
  <Routes @rendermode="InteractiveServer" />
  ```
  Essa é a configuração adotada para interatividade global. O host registra `AddInteractiveServerComponents()`, `AddInteractiveServerRenderMode()` e os serviços MudBlazor. Os provedores (`MudDialogProvider`, `MudPopoverProvider`, `MudSnackbarProvider`) ficam dentro da árvore interativa. Interatividade por página também é possível, mediante revisão dessa configuração.
* **Validação em Chão de Fábrica:** Como o modo `Interactive Server` mantém o estado da tela no servidor via conexão persistente SignalR, a arquitetura deve ser validada com um protótipo real de apontamento nos terminais/tablets da fábrica antes da consolidação do projeto.
* **Limitação Offline:** Caso determinados postos operem sem rede estável e exijam operação offline real, apenas migrar a UI para Blazor WebAssembly ou PWA não resolve o problema; será necessário implementar armazenamento local no dispositivo (IndexedDB), fila de sincronização e política formal de resolução de conflitos.

Submissões críticas seguem [idempotência](dados-e-transacoes.md#protocolo-de-idempotência-proteção-contra-reenvios); autenticação e permissões seguem [segurança](seguranca.md).

## Protótipo de Validação

A ERP-012 disponibiliza uma demonstração local sem persistência. Consulte [evidências e roteiro](../validacao/prototipo-apontamento.md) para testar a interface e registrar a decisão de viabilidade na fábrica.

## Navegação principal — 15/11/2026

O OFIR adota navegação semelhante à de um ERP desktop: login → seleção de unidade quando necessária → Início com atalhos e menu lateral permanente. Com uma única unidade autorizada, Início seleciona esse contexto; com várias, encaminha para Minhas unidades. A página inicial técnica foi substituída pela entrada autenticada `/`. O protótipo industrial continua separado em `/prototipo/apontamento`, sem aparecer como uma operação real do ERP.

Cabeçalho, menu e conteúdo formam um layout compartilhado nas páginas de Início, seleção de unidade, cadastros, organização, acessos, senha, estoque, reservas e detalhes de movimento. Por solicitação de 16/11/2026, o cabeçalho mostra somente a unidade ativa (matriz ou filial), com ação Trocar unidade; a identificação da empresa permanece em sua configuração. Cada link de trabalho conserva os IDs explícitos na URL; não há unidade global mutável em singleton, cookie ou circuito. Abas podem trabalhar em unidades diferentes. URLs são contexto de navegação, não autorização.

O menu mostra somente funções já entregues e permitidas: Cadastros requer consulta; Estoque apresenta Saldos e movimentações para quem tem `estoque.consultar`, com formulário restrito a `estoque.movimentar`; Administração apresenta Empresa e filiais apenas na matriz com permissão de organização e Usuários e permissões com administração de acessos. Produção e as demais funções entram conforme forem entregues. A aplicação continua verificando acesso em cada caso de uso, inclusive em acesso direto por URL e após revogação.

As telas administrativas existentes usam Razor Pages com layout e componente de menu compartilhados; o protótipo mantém Blazor/MudBlazor. Esta evolução não migra o protótipo nem substitui a stack definida. A seleção de permissões exibidas vem do serviço de acesso, sem SQL nos componentes de navegação.

Os grupos Cadastros, Estoque, Produção e Administração usam uma árvore de seções expansíveis com details/summary nativos, recuo e indicador de abertura. Clique, Enter ou Espaço expande/recolhe cada grupo de forma independente. O grupo da página atual vem aberto no HTML e é aberto ao navegar; os demais conservam a escolha de abertura por aba em sessionStorage, contendo apenas identificador estático do grupo e estado visual. Sem armazenamento ou JavaScript, o controle nativo continua funcionando. Não simular o papel ARIA tree sem implementar seu protocolo completo de teclado.

Minha conta fica no cabeçalho, em um menu expansível acionado pelo nome do usuário autenticado, com Minhas unidades e Alterar minha senha. Não duplicar o grupo na lateral. O controle usa details/summary e funciona por clique, Enter/Espaço e sem JavaScript; com JavaScript, Escape fecha e devolve o foco ao acionador, e clique/foco fora fecha o menu. Manter identificação da conta também em tela estreita, limitar o painel à largura visível e preservar contexto nos links de senha e as restrições de troca obrigatória. Sair continua como formulário POST protegido no cabeçalho.

Em telas de até 900 px, o menu pode ser expandido/recolhido pelo controle Menu principal. Ele permanece disponível sem JavaScript; com JavaScript, inicia recolhido em tela pequena. Links têm foco visível, área atual identificada e atalho para o conteúdo. O cabeçalho permanece fixo no desktop e acompanha o fluxo em telas pequenas. Usabilidade e aceite nos dispositivos reais continuam pendentes na validação humana/ERP-012.

## Consulta e inclusão no estoque

Recebimentos 1:N (17/11/2026): **Estoque → Recebimentos de materiais** abre consulta, com **Nova entrada** e detalhes por recebimento. Saldos e movimentações oferece Nova entrada como ação principal e conserva Movimentação avulsa para os lançamentos anteriores. O apoio à OP abre a nova entrada com o material inicial selecionado e conserva Voltar à OP.

O cabeçalho reúne fornecedor, documento, depósito padrão e motivo. Itens numerados se adicionam/removem sem navegação, com material/unidade, quantidade e posição. Cada item pode substituir o depósito padrão; material pode se repetir para dividir lotes/endereços. Seletores filtram vínculos e indicam lote/endereço obrigatório. Sem JavaScript, Adicionar/Remover/Voltar aos itens têm POSTs sem efeitos de estoque, preservando a chave. Não somar quantidades de unidades diferentes.

**Conferir entrada** valida e mostra cabeçalho e lista completa, com ação Voltar aos itens. **Confirmar recebimento** grava todo o conjunto; erro preserva campos/chave e identifica o item. Resultado incerto permite somente reenviar o mesmo comando. A recuperação temporária recompõe o número de linhas antes de restaurar campos, e salva também inclusão/remoção. Os detalhes mostram estornos por item, mantendo o histórico do conjunto. Regras em [estoque](../dominio/estoque.md#recebimentos-com-vários-itens--17112026).

O extrato mostra Quantidade e **Saldo físico** em colunas numéricas alinhadas à direita, com o saldo destacado discretamente. A orientação identifica que é o saldo após cada movimento na posição depósito/produto/lote/endereço, sem descontar reservas/bloqueios; o disponível permanece na consulta de posições. O cálculo histórico e o efeito dos filtros estão em [estoque](../dominio/estoque.md#saldo-no-extrato--17112026).

A expedição entre unidades organiza o formulário em Dados da expedição (referência, produto, lote e quantidade) e dois grupos semânticos com borda e legenda: Origem (unidade ativa, depósito e endereço) e Destino previsto (unidade, depósito previsto e endereço sugerido opcional). Em desktop os grupos ficam lado a lado; em telas menores, um abaixo do outro. Motivo e confirmação vêm após a conferência da origem e da previsão. Receber/Avariar exibem o grupo Recebimento efetivo, com depósito da unidade de destino e endereço exigido quando controlado; a previsão permanece no histórico. Orientação extensa sobre preparar destino sem depósito fica em ajuda expansível; pendências e validações continuam visíveis. Preservar nomes/IDs dos campos, chave da operação, validações e fluxo de recuperação ao alterar a composição visual.

Na consulta de depósitos, o aviso repetindo a unidade ativa foi substituído por filtros de código/nome, situação e controle de endereçamento, com Consultar e Limpar filtros. O contexto da unidade permanece no cabeçalho global e a consulta continua limitada à unidade autorizada. Formulário e coluna da lista conservam o vínculo do depósito; ações preservam os filtros informados.

Regra geral de cadastros confirmada em 16/11/2026: a abertura sempre é consulta/lista, com botão Novo/Nova e edição na linha. Inclusão e edição têm formulário separado, ação Cancelar e voltar à consulta e retorno à consulta após salvar. Aplicar a produtos, unidades de medida, depósitos, endereços, lotes, parceiros, filiais e usuários. Na organização, a empresa única é configurada por ação própria; somente filiais podem ser incluídas. Não exibir formulário vazio de inclusão junto à lista inicial. Modos de formulário exigem a permissão correspondente também por URL direta; ajuda “?” continua fora da sequência de Tab.

Por solicitação do usuário em 15/11/2026, a abertura de Saldos e movimentações prioriza consulta: filtros, posições e extrato, sem formulário de lançamento. O botão Nova movimentação no cabeçalho aparece somente para quem pode movimentar e abre o formulário em um modo separado da mesma página. Acesso direto a esse modo também exige permissão. Não usar somente o recolhimento visual de um formulário já aberto como substituto desse fluxo.

Confirmar retorna à consulta com mensagem de sucesso; cancelar também retorna à consulta. Ambos preservam empresa, unidade e filtros/páginas de origem. Erros de validação mantêm o formulário e a mesma chave; resultado indefinido mantém exclusivamente a recuperação da operação, sem oferecer cancelamento ou gerar outra chave automaticamente. A consulta não cria uma chave de movimentação; ela nasce ao abrir a inclusão.

O extrato apresenta Ações na linha: Detalhes e Estornar, este último conforme permissão e remanescente. Detalhes preserva o movimento original e apresenta seus estornos vinculados; a confirmação de estorno recebe quantidade/motivo em formulário próprio. A área Minhas reservas também abre em consulta, com Nova reserva e ações Consumir/Liberar na linha. Nunca oferecer edição direta de movimento confirmado. Em reservas manuais, informar claramente que a titularidade é do usuário autenticado e não simular ordem de produção.

## Ajuda contextual de campos — 16/11/2026

Campos numéricos selecionam automaticamente o conteúdo ao receber foco ou clique somente quando o valor é zero, permitindo substituí-lo diretamente pela digitação. Valores diferentes de zero conservam a edição normal. Não limpar ou alterar o valor ao focar; preservar campos vazios, somente leitura e desabilitados. A melhoria compartilhada atende as páginas administrativas e os campos numéricos MudBlazor, inclusive elementos renderizados posteriormente.

Campos podem oferecer um controle “?” ao lado do rótulo. O clique abre uma janela de ajuda com conceito, finalidade, exemplos possíveis e orientações de escolha, preservando o formulário e seus valores. A ajuda é opcional para o preenchimento e não depende de passar o mouse: deve funcionar por clique, toque e teclado, com nome acessível que identifique o campo, foco dentro do modal, fechamento por Escape ou botão e retorno do foco ao controle de origem.

Razor Pages usa a partial reutilizável `_FieldHelp` com conteúdo textual tipado (`FieldHelpContent`), estilização compartilhada e `dialog` nativo como melhoria progressiva. Sem JavaScript/suporte ao modal, `details` mantém a explicação acessível na página. A ajuda não envia o formulário nem altera dados, permissões ou regras. Não substituir rótulos por placeholders: o exemplo dentro do campo é complementar.

Por solicitação do usuário, o controle “?” usa `tabindex="-1"`: não interrompe a sequência de Tab/Shift+Tab entre os campos. Clique/toque continuam abrindo a ajuda, e fechamento/foco do modal permanecem preservados.

A primeira aplicação está em Código, Nome e Depósito no cadastro de endereços de estoque. Os exemplos abrangem rua/estante/prateleira, armário/gaveta, pátio e outras posições adequadas à operação. Explicar que rua/estante/prateleira não é hierarquia obrigatória e que o endereço é uma posição de armazenamento dentro do depósito, diferente do endereço postal da empresa. Os exemplos não criam hierarquia ou capacidades de WMS que o cadastro atual não possui.

Conferência técnica local em 16/11/2026: build Release sem avisos/erros; revisão no Chrome verificou os três campos, abertura por clique/Enter, Escape e ambos os botões de fechamento, retorno do foco e preservação do rascunho, sem envio de gravação do cadastro. Apresentação conferida em desktop e viewport de 390 px, além da leitura sem JavaScript. Host local reiniciado e prontidão HTTP 200. Não houve alteração de schema/regras de negócio; validação humana de uso continua pendente.


## Recuperar confirmação interrompida pela sessão

Movimentações, reservas, estornos e transferências mantêm uma cópia temporária do último envio da aba, vinculada à conta e URL de contexto. Ao autenticar novamente na mesma conta, o formulário é recuperado com a mesma chave e aviso para conferir/confirmar; nunca reenviar automaticamente nem gerar outra operação para compensar expiração. O token antiforgery vem da página atual, sem reutilizar token armazenado. Sucesso reconhecido, cancelamento e logout removem a cópia. Não armazenar credenciais ou formulários de contas/parceiros. Ver [segurança](seguranca.md#retomada-após-autenticação--16112026) e [privacidade](privacidade.md).


## Primeira produção interna — Sprint 04

Fases e postos oferecem ajuda contextual “?” nos campos de identificação e conceito, sem tabstop, usando a partial e o modal compartilhados. Etapas do roteiro aparecem em lista compacta com resumo de sequência, fase, posto e responsável; expandir para editar. Adicionar valida a etapa atual e recolhe as preenchidas; erros de preenchimento reabrem a etapa para correção. O salvamento mantém o contrato de coleção e validação no servidor.

O Início oferece blocos selecionáveis de ordens em aberto, minhas fases disponíveis e atalhos. A preferência de visibilidade é local ao navegador e vinculada à conta/empresa/unidade. Cada bloco de produção mostra até 12 ordens abertas mais recentes, com progresso das fases e primeira etapa ainda não concluída. “Minhas fases” filtra essa etapa pela conta autenticada; não antecipa etapas futuras. Consulta completa fica acessível por link, e a atualização ocorre ao navegar/recarregar. Detalhes da ordem destacam a próxima ação e explicam início, apontamento parcial e efeitos da fase final. Nenhuma ação de execução é automática.

Fases, postos e composição/roteiros abrem em consulta, com Novo e edição na linha; roteiros liberados oferecem cópia para nova versão. A sequência é definida por produto/roteiro e a interface filtra postos habilitados na fase e unidade. O responsável é selecionado entre contas autorizadas da unidade. Ordens abrem em lista, com preparação por versão liberada, quantidade e posição do produto; detalhes mostram fases inicial/intermediária/final, responsável, quantidade por fase, andamento, lote/local de entrada, composição preservada e rastreabilidade.

Ações são condicionadas a permissão, responsabilidade e disponibilidade da etapa, com nova validação no serviço. Apontamento seleciona posições dos insumos da etapa e permite informar seu consumo real; produtos, etapas, unidades e previsto da composição liberada permanecem preservados. Cada confirmação idempotente mantém chave/dados na recuperação, inclusive após autenticação; sem reenvio automático. O extrato de estoque identifica movimentos de produção como vinculados e orienta estornar pelo apontamento completo. Conferência técnica: build e 15 testes PostgreSQL/HTTP aprovados; Chrome verificou linhas dinâmicas, índices, posto/endereço e desktop/500 px com dados sintéticos. Revisão humana pendente conforme [manual de produção](../validacao/producao.md).


Produção por etapa: cada linha da composição seleciona sequência de consumo. Opções acompanham a lista de etapas; mudança/remoção que invalida um vínculo exige nova escolha. Detalhes da ordem apresentam previsto total, acumulado empenhado, aberto e real por etapa; gestão oferece empenhar/liberar nas linhas. Apontamento apresenta somente os insumos da etapa, calcula o previsto da parcela sem apagar real já editado e permite quantidades reais não negativas. Consumir zero não exige posição de baixa. Ao concluir com sobra reservada, checkbox explícito autoriza liberar o restante; preservá-lo na retomada sem corromper o campo oculto falso. Ordens antigas identificam o modelo final proporcional preservado.


Apontamento sem insumos omite toda a seção de consumo e seu texto de orientação; liberação de sobras aparece somente quando existem empenhos abertos da etapa. Iniciar/apontar usa textarea Observações, opcional no andamento normal; divergências de consumo tornam a explicação obrigatória na interface e no serviço. Histórico distingue observação ausente (travessão) de texto informado. Motivos das demais operações permanecem exigidos. A retomada de confirmação incerta preserva também os reais dos insumos e a confirmação de liberação de sobras.
