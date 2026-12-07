# Produção — Fases, Roteiros e Postos

## Assistente de materiais com Ollama — 07/12/2026

Experiência autorizada pelo usuário: em Estoque → Saldos e movimentações, **Assistente de materiais** abre conversa em painel lateral. A pessoa informa produto e quantidade, por exemplo “Preciso produzir 100 unidades do produto ABC”. Usa o Ollama local (`llama3.2`) com MEAI; nomes, descrições e parâmetros de duas funções fechadas são oferecidos ao modelo. SQL e regras permanecem nos módulos.

* `PesquisarFichasTecnicas`: pesquisa código/nome entre roteiros liberados da unidade, até dez opções, indicando quando refinar. Várias versões/produtos exigem escolha explícita pelos botões; não selecionar a versão mais recente por inferência.
* `ConferirMateriais`: aceita somente ID pesquisado na conversa, escolhido explicitamente quando ambíguo. Reutiliza `ProductionOrderService.ReviewMaterialsAsync`: composição direta, soma por material entre etapas, multiplicação decimal e disponibilidade de Estoque em toda a unidade. Unidades base preservadas; sem conversão automática, explosão multinível ou fabricação dos componentes.

O modelo deve perguntar pelo produto/quantidade ausentes. O servidor extrai a quantidade numérica da mensagem, preserva decimais e rejeita argumento diferente do solicitado; informar em algarismos. Aceita escalas explícitas (2 mil = 2000, 2,5 mil = 2500), agrupamento brasileiro (2.000 = 2000) e decimais. Expressões compostas/ambíguas ou escalas não suportadas pedem esclarecimento e invalidam a quantidade anterior. A quantidade normalizada é informada ao modelo e argumentos diferentes são recusados. Seleção de versão por botão não é declaração de quantidade. Se o modelo parar após a pesquisa, a aplicação conclui a conferência somente com ficha única/escolhida e quantidade conhecida. O resumo numérico e a tabela são formatados diretamente do resultado do domínio, sem aceitar números/unidades do texto livre do modelo. Sem conferência, não reutiliza texto que afirma saldo. Tabela mostra ficha/versão, quantidade, instante UTC, necessário/disponível/falta e detalhes físico/reservado/bloqueado/livre sem condição de uso. Reservas, bloqueios, cadastros inativos, validade e qualidade seguem o contrato existente. Se o modelo falhar depois de uma conferência concluída, o resultado permanece disponível.

Consulta pontual, sem criar/reservar OP, movimentar estoque, gerar compras, planejar capacidade/prazos ou retomar PCP. Saldo pode mudar; comandos operacionais mantêm validação transacional. Exige `estoque.consultar`, `producao.consultar` e `producao.gerir` na unidade, revalidadas nas consultas e antes da resposta. Não concede permissões.

Conversa fica em memória do processo, separada por conta, versão da sessão, empresa, unidade e ID de conversa: até seis pares de mensagens, expiração por inatividade de vinte minutos e absoluta de uma hora, cem conversas e uma geração local por vez. Nova conversa inicia contexto vazio; reinício elimina contextos. Prompts/respostas não persistem em banco, arquivo ou navegador. Esses limites técnicos não definem política legal de retenção. [Operação](../operacao/ambiente-local.md#assistente-de-materiais-com-ollama--07122026). Aceite funcional depende do usuário.

## Operação atual — decisão de 23/11/2026

Produção é comandada por OP criada diretamente: selecionar roteiro liberado, informar referência, quantidade e destino, conferir materiais/liberar e acompanhar as fases. A escolha do que produzir é manual neste momento. Carteira, calendários, tempos e simulação do PCP não são pré-requisitos desse fluxo. Empenho de materiais, consumo, perdas, qualidade, sequência e estornos continuam nas regras abaixo.

A base de PCP implementada localmente em 18/11 foi preservada, mas sua adoção foi adiada pelo usuário. Necessidades de produção serão refinadas quando os pedidos forem incorporados ao fluxo. [Decisão e histórico](../planejamento/sprints/07-pcp-basico.md#decisão-vigente--23112026).

## Fluxo vigente autorizado — 17/11/2026

Esta decisão substitui, para novas versões com fases configuradas (modelo 3), as regras anteriores de liberação sem empenho, ausência de perdas e entrada sempre disponível. As seções datadas abaixo registram a evolução e a compatibilidade dos modelos anteriores. Implementação local em validação; aceite humano permanece pendente.

* **Fase:** além de código/nome/situação, configurar exigência de consumo de matéria-prima, controle de quantidades processadas/aprovadas/perdas, geração de entrada de produto acabado e exigência de aprovação de qualidade. Qualidade exige geração de entrada. Configurar somente os controles especiais desejados. Fases sem opções marcadas participam normalmente do roteiro, com andamento básico e sem consumo, perdas ou entrada próprios; não precisam de confirmação cadastral adicional. A cópia do roteiro e depois da ordem preserva essas decisões. Alterar o cadastro não muda versões já salvas ou ordens liberadas.
* **Roteiro sequencial de um produto:** uma única ocorrência gera a entrada, na última etapa, impedindo duplicação do acabado. Insumos só podem ser associados a etapas que exigem consumo. Uma fase reutilizada pode aparecer várias vezes, mas uma fase geradora de entrada não pode produzir o mesmo acabado repetidamente neste fluxo. Copiar a versão existente, configurar e liberar uma nova versão para evoluir o processo.
* **Liberação da OP:** empenha toda a composição prevista para a quantidade planejada, por ordem/etapa/produto. Aloca somente posições ativas da unidade da ordem, de lotes liberados e válidos, por vencimento mais próximo (FEFO; sem validade por último, desempate por IDs). Pode distribuir o previsto entre lotes/posições. O físico não muda; o reservado aumenta e o disponível diminui. Falta de qualquer insumo desfaz integralmente ordem, empenhos, chave, auditoria e outbox. Não gera reserva manual do usuário nem usa reservas de outras ordens.
* **Andamento:** fases do modelo 3 sem nenhuma opção marcada oferecem Iniciar fase e Concluir fase, com observações opcionais, sem pedir quantidade. A conclusão explícita do responsável transmite automaticamente o saldo de continuidade recebido da etapa anterior (ou planejado na primeira), sem medição, perdas ou movimento de estoque. Esse saldo técnico preserva sequência, histórico, idempotência e estorno; não é uma quantidade informada pelo operador. Nas demais fases, apontamentos parciais registram quantidade processada para seu controle ou para dimensionar consumo/entrada e, quando habilitado, perdas/refugos com motivo obrigatório. A quantidade aprovada para continuidade é processada menos perdas; não equivale à inspeção do produto pela qualidade. Sem esse controle, a perda deve ser zero. A próxima etapa só inicia após conclusão da anterior e recebe sua quantidade aprovada, sem repor automaticamente perdas. Se a anterior perder tudo, iniciar a próxima registra conclusão sem quantidade, sem apontamento zero nem entrada fictícia. O previsto original da composição permanece intacto.
* **Consumo:** informa o real por material da etapa e posição física. A baixa do físico e do empenho correspondente é atômica. Consumos parciais são permitidos; excedente exige saldo livre e justificativa, preservando as proteções anteriores. Divergência do previsto exige observações. Cada material usa uma posição por apontamento; para consumir outros lotes/posições, dividir os apontamentos em parcelas. Ao completar a etapa, sobras de seus empenhos são conciliadas automaticamente no mesmo apontamento.
* **Finalização:** cada parcela da fase geradora dá entrada apenas na quantidade aprovada para continuidade; perdas não entram como acabado. A fase pode consumir seus próprios materiais e gerar produto na mesma transação. Conclusão da última etapa concilia também qualquer outro empenho aberto da OP.
* **Qualidade:** quando exigida, a entrada aumenta físico e bloqueado na mesma transação. A indisponibilidade pertence à quantidade daquele apontamento, não altera a situação global do lote. A aprovação, inclusive parcial, exige `estoque.qualidade` na unidade e motivo; reduz bloqueado e pendente, sem gerar nova entrada física. O restante continua bloqueado. Validade e interdição global do lote continuam obrigatórias mesmo após aprovação. Sem exigência de qualidade, a entrada é imediatamente livre, respeitadas essas demais restrições. Avaliações reprovadas permanecem bloqueadas; descarte e retrabalho não são simulados.
* **Encerramento/cancelamento:** gestor pode encerrar antecipadamente ou cancelar, com motivo. Libera todo empenho aberto, mantém consumos, entradas e qualidade já registrados e impede nova execução/estorno dessa ordem. Cancelar não é estornar os efeitos já confirmados. Ordens concluídas também podem receber encerramento gerencial, consolidando sua conciliação. Qualidade de produto já recebido continua avaliável após o encerramento.
* **Estorno de apontamento:** mantém as dependências sequenciais anteriores; compensa entrada e consumo e restaura empenhos usados/liberados. Retira primeiro o bloqueio quantitativo ainda pendente daquela entrada e exige disponibilidade para toda a retirada física, inclusive parcelas já aprovadas. Se faltar produto ou disponibilidade para recompor empenhos, rejeita tudo. Aprovações/eventos anteriores permanecem no histórico, com a entrada marcada estornada.

Compatibilidade: migrations não reservam materiais retroativamente, não reclassificam fases anteriores e não alteram movimentos/saldos de ordens existentes. Modelos 1/2 preservam seus contratos. A seleção de novas ordens exibe todos os roteiros liberados da unidade. Versões anteriores aparecem com Atualizar roteiro; sua seleção mostra o produto, o acesso à preparação de uma nova versão, usando os controles especiais já escolhidos. A liberação da nova OP exige versão do novo fluxo; versões anteriores permanecem preservadas. Planejamento de capacidade, pausas/tempos produtivos, paralelismo, retrabalho, sucata com saldo próprio e terceirização continuam fora desta alteração.

Orientação pública: [Millennium — empenho de materiais por fase (BM-1943)](https://info.millennium.com.br/cms/releases/148-releases-doc-completo/1187-bm-1943), que separa empenho por fase e baixa no andamento/evento. As decisões de empenho obrigatório na liberação e aprovação quantitativa acima são requisitos expressos do OFIR; não são alegações de equivalência integral ao Millennium. Operação e revisão em [manual de produção](../validacao/producao.md).

## Requisitos Levantados — 14/11/2026

O usuário solicitou cadastros selecionáveis por combo no apontamento, identificação de fase inicial/final, sequência entre fases e distinção entre execução interna e serviço terceirizado fora da empresa. O protótipo ERP-012 foi adaptado para combos relacionados usando catálogo fictício somente leitura. Os cadastros persistentes e os apontamentos funcionais ainda dependem das histórias de acesso/cadastro e produção.

## Definições Consolidadas para Implementação

| Conceito | Responsabilidade |
| --- | --- |
| Fase / operação | O que é feito: corte, dobra, pintura, montagem. Cadastro reutilizável, sem próxima fase global. |
| Posto de trabalho | Onde ou com qual recurso interno a operação é executada: serra 01, dobradeira 02, bancada de montagem. Cadastro com postos habilitados para cada operação. |
| Roteiro de produção | Versão do processo de fabricação de um produto, contendo suas etapas ordenadas. |
| Etapa do roteiro | Ocorrência de uma operação no roteiro: sequência, modo de execução, recursos permitidos e dados de planejamento. A mesma operação pode aparecer mais de uma vez. |
| Operação da ordem | Cópia das etapas da versão liberada do roteiro, preservando planejamento e histórico da ordem. O apontamento referencia esta ocorrência, não apenas o cadastro genérico da fase. |

Para o fluxo sequencial inicial, numerar etapas com intervalos (10, 20, 30...). Essa numeração pertence ao roteiro, não ao cadastro da fase. A primeira/última etapa na ordem define início/fim; não manter flags manuais redundantes. A próxima etapa é derivada da sequência. A alternativa com precedências explícitas fica para eventual necessidade de paralelismo, bifurcação ou retrabalho, a confirmar com o negócio.

A ordem liberada preserva a versão do roteiro e os executores planejados. Alterar um cadastro ou o roteiro não deve reescrever etapas já executadas nem alterar silenciosamente ordens em andamento.

## Fluxo de Apontamento Definido

1. Selecionar a ordem de produção.
2. Selecionar a etapa disponível dessa ordem, exibindo sequência e fase (ex.: `20 — Dobra`).
3. Se interna, selecionar um posto cadastrado e habilitado para a operação; se terceirizada, identificar fornecedor e serviço/ordem de terceirização.
4. Registrar lote, quantidades e dados aplicáveis à etapa. Consumo intermediário e entrada de produto acabado não são automaticamente equivalentes: definir quando cada movimento ocorre no refinamento.

Não listar todas as fases e postos indiscriminadamente. A aplicação deve validar os vínculos, empresa, estado da ordem e elegibilidade da etapa, além de filtrar os combos na interface. Para regras técnicas, consultar [transações](../arquitetura/dados-e-transacoes.md) e [segurança](../arquitetura/seguranca.md).

## Terceirização

O modo de execução é definido na etapa do roteiro/ordem: interno ou terceirizado. Uma fase como pintura pode ser interna em um roteiro e terceirizada em outro. O local da execução deve ser identificado; os requisitos atuais incluem execução fora da empresa, mas contratação e local não são conceitos equivalentes.

Para etapa terceirizada, prever fornecedor, serviço, prazo, quantidades enviadas, retornadas, aceitas e perdidas, e rastreabilidade dos lotes. O envio não encerra a etapa: o retorno e o aceite determinam a quantidade liberada para continuidade. Material em poder do terceiro permanece rastreável, sem ser confundido com consumo ou venda automática. Detalhes de custos, compras e documentos de remessa/retorno dependem de refinamento próprio.

## Cadastros e Relacionamentos

* **Fase:** ID, código, nome e situação ativo/inativo. Cadastro reutilizável; não contém sequência ou próxima fase global.
* **Posto de trabalho:** ID, código, nome, empresa, estabelecimento e situação. Relacionamento explícito com uma ou mais fases habilitadas; o apontamento guarda o ID do posto, sem texto livre como referência.
* **Roteiro:** ID, produto, versão, situação e etapas. Cada etapa tem ID próprio, sequência única no roteiro, fase e modo de execução. Fases podem repetir em sequências diferentes.
* **Etapa interna:** recursos/postos permitidos da unidade executora. **Etapa terceirizada:** serviço, fornecedor e local externo, com acompanhamento de remessa, retorno e aceite na implementação funcional.
* **Ordem:** referencia unidade e versão liberada do roteiro; preserva as ocorrências de etapas, seus executores e os vínculos dos apontamentos.
* Cadastros utilizados são inativados, não excluídos fisicamente. Preservar o nome/código histórico aplicável ou sua versão para que alterações cadastrais não reescrevam a leitura dos apontamentos anteriores.
* A primeira e a última ocorrência da sequência identificam os limites do roteiro; a próxima é derivada da ordenação. Validar sequência única, positiva e roteiro com pelo menos uma etapa. Numeração 10/20/30 é convenção de exibição, não identidade da fase.
* Antes de confirmar um apontamento, validar no servidor unidade da ordem, ocorrência da etapa, posto habilitado ou fornecedor permitido e estado de execução. Trocas de contexto limpam seleções dependentes. Regras de estoque, autorização e idempotência continuam obrigatórias na implementação funcional.

## Limites do Protótipo Atual

O catálogo da ERP-012 contém quatro unidades, ordens, fases, postos e fornecedores inteiramente fictícios. A escolha de uma unidade filtra ordens; a ordem filtra etapas; a etapa interna filtra postos por unidade e fase. Etapas externas exibem fornecedor e serviço em vez de posto. Não há CRUD de cadastro, persistência, permissões por usuário, remessas reais ou execução de ordens nessa tela.

A tela permite selecionar qualquer etapa do roteiro para avaliar os dois modos de execução; isso não autoriza pular fases na implementação funcional. Liberação sequencial, quantidades parciais, perdas, paralelismo e retrabalho continuam pendentes de definição de negócio. As unidades são fictícias; a regra confirmada para o cadastro real trata filiais como extensões da empresa matriz. Consultar [empresas e filiais](empresas-e-filiais.md).

## Decisões Pendentes

* Quais fases, postos e fornecedores reais compõem o piloto; o roteiro por produto está definido na primeira entrega.
* Validar a convenção inicial de próxima etapa somente após conclusão integral da anterior; definir exceções, perdas e seus efeitos na liberação.
* Se, além da posição inicial/final já definida, haverá operações específicas obrigatórias de abertura/encerramento.
* Se haverá execução paralela, repetição de fase, retrabalho e terceirização nas instalações da própria empresa.
* Validar os responsáveis reais por cadastrar/aprovar roteiros; a cópia preservada em ordem liberada e as permissões iniciais estão implementadas para revisão.

As definições de cadastro e relacionamento estão consolidadas; as decisões pendentes acima continuam exigindo refinamento na ERP-013 e não são regras homologadas. A ERP-041 deve usar este levantamento ao refinar os cadastros e o apontamento funcional. O controle completo da terceirização pode ampliar o escopo e exige reestimativa antes de entrar em uma sprint.

## Referências

* [Microsoft — roteiros e operações](https://learn.microsoft.com/en-us/dynamics365/supply-chain/production-control/routes-operations).
* [Microsoft — recursos operacionais](https://learn.microsoft.com/en-us/dynamics365/supply-chain/production-control/operations-resources).
* [Microsoft — trabalho terceirizado na produção](https://learn.microsoft.com/en-us/dynamics365/supply-chain/production-control/manage-subcontract-work-production).


## Início autorizado da Sprint 04 — 16/11/2026

Usuário autorizou desenvolvimento sequencial com revisão humana completa ao final, preservando pendências anteriores. Confirmou ordem por produto, composição, fases configuráveis, sequência inicial/intermediária/final, responsável e andamento. A numeração continua pertencendo ao roteiro do produto; primeira/última são derivadas, inclusive roteiro de fase única. Ordens preservam composição/etapas e identificações operacionais copiadas da versão liberada.

Execução interna sequencial, com apontamentos parciais até a quantidade planejada e próxima fase somente após conclusão integral da anterior. Esta regra de avanço continua sujeita à revisão humana. A evolução de consumo por etapa abaixo substitui a hipótese inicial de baixar todos os materiais somente na fase final. Liberar uma ordem não reserva estoque automaticamente. Quantidades permanecem na unidade base, sem conversão ou arredondamento silencioso.

Responsável planejado é uma conta ativa autorizada a apontar na unidade, escolhida explicitamente. O executor real é sempre a conta autenticada; não declarar que outro usuário concluiu a fase. Postos são cadastrados por unidade e habilitados às fases. Alterar responsável de etapa ainda não iniciada exige gestão de produção e fica auditado.

Estorno integral de um apontamento preserva o original e compensa seus efeitos em uma única transação, com a mesma proteção de autorização/reenvio do estoque. Não admitir estorno de fase com execução posterior nem estornar isoladamente um movimento de material vinculado à produção. Estorno devolve os insumos efetivamente consumidos na fase às posições originais e recompõe os empenhos utilizados/liberados naquele apontamento. Na fase final também exige produto disponível para retirar. Reservas manuais não são consumidas nem alteradas pela produção.

Perdas, retrabalho, paralelismo e execução terceirizada continuam fora deste primeiro fluxo e exigem refinamento, sem serem representados como operações internas fictícias. Cadastro mínimo de responsáveis não cria cadastro de RH nem copia senha/documento pessoal. Metas operacionais e aceite industrial seguem pendentes.


### Produto fabricado como insumo

O produto de saída não pode ser componente da própria composição: a interface oculta/desabilita essa opção, limpa seleções incompatíveis ao trocar a saída e aplica a restrição também às linhas adicionadas. O caso de uso rejeita autorreferência mesmo em requisição direta. Produto acabado diferente pode integrar outro produto (peça pronta em um conjunto); a classificação PA, isoladamente, não proíbe seu uso como componente, conforme [cadastros](cadastros.md#tipo-do-produto--16112026). Sem outro produto ativo, orientar cadastrar os componentes em vez de oferecer a própria saída.


## Empenho e consumo real por etapa — decisão autorizada

Ficha técnica associa cada insumo à sequência da etapa em que será consumido. Uma fase pode repetir no roteiro e o mesmo produto pode ser consumido em etapas diferentes; a identificação é etapa + produto, sem duplicidade dentro da etapa. O previsto por unidade e as unidades base são copiados para a ordem e preservados.

Gestão de produção pode empenhar explicitamente posições e quantidades para uma etapa aberta da ordem, inclusive antes do início. Empenho reduz o disponível livre, mantém o físico e pertence à ordem/etapa, sem depender de quem posteriormente executa a fase. Não é uma reserva manual do titular. Pode ser liberado explicitamente pelo gestor. Quantidades empenhadas são cumulativas; o aberto é o que ainda compromete o saldo.

Cada apontamento da etapa apresenta os insumos e o previsto para a parcela executada. Operador informa o consumo real, inclusive zero quando justificado, e as posições de cada consumo positivo. As observações do apontamento são opcionais no andamento normal e obrigatórias quando o realizado difere do previsto. A baixa usa primeiro os empenhos desta etapa na posição escolhida; eventual excedente exige saldo livre e nunca usa empenhos de outra ordem/etapa ou reservas manuais. Sem empenho, o consumo autorizado pode usar saldo livre; a reserva é uma preparação explícita, não um pré-requisito artificial para apontar. A entrada do produto ocorre somente na etapa final, sem repetir consumos de etapas anteriores.

Ao concluir a quantidade planejada da fase, se restar empenho aberto, exigir confirmação explícita para liberar o restante na mesma transação; sem confirmação nada desse apontamento é gravado. Previsto da ordem, previsto das parcelas executadas, empenhado acumulado, empenho aberto e consumo real têm significados separados. Desvio de consumo compara realizado com previsto apenas das parcelas apontadas, excluindo apontamentos estornados. O previsto original não é reescrito pelo realizado.

Estorno integral do último apontamento vigente compensa consumo real e, na final, entrada do produto; restaura também os empenhos consumidos/liberados pelo apontamento. A recomposição de uma sobra antes liberada exige disponibilidade; se outro processo a comprometeu, rejeitar tudo para conferência. Liberação gerencial independente não é desfeita por estorno de outro apontamento. Histórico dos empenhos e dos consumos é imutável, com eventos compensatórios.

Migration 015 preserva versões e ordens anteriores no modelo 1 (consumo proporcional na fase final), mapeando seus insumos à última etapa sem alterar movimentos/saldos. Novos roteiros salvos usam modelo 2. Para evoluir uma versão antiga liberada, copiar, associar explicitamente os insumos às etapas e liberar a nova versão; não converter ordens em andamento. Para compatibilidade com comandos internos anteriores, sequência omitida assume a etapa final e quantidade real omitida assume o previsto da parcela; a interface nova sempre oferece a seleção da etapa e o campo real explícito. Uma posição por insumo/etapa em cada parcela; múltiplos lotes exigem parcelas próprias. Sequência estrita, perdas, sucata, retrabalho e terceirização continuam exigindo refinamento.


### Observações no andamento da fase

Iniciar e apontar fase admitem observações opcionais, com até 300 caracteres. Uma fase sem insumos exibe apenas os campos de andamento/observações, sem seção ou instruções de consumo e sem confirmação de liberação de empenhos. Com insumos, divergência entre consumo real e previsto da parcela exige explicação nas observações, também validada pelo servidor. Motivos de estorno e de empenho/liberação gerencial continuam obrigatórios. Usuário/instante e vínculos operacionais preservam a rastreabilidade mesmo sem observação.

Migration 016 permite observação vazia em apontamentos e início de fase, preservando textos históricos. Campos físicos legados `motivo` são mantidos para compatibilidade; vazio significa nenhuma observação informada. Movimentos/eventos de estoque exigem descrição operacional e recebem descrição automática de apontamento quando não há observação, sem inventar texto atribuído ao operador. Assinaturas idempotentes anteriores permanecem válidas para os mesmos textos normalizados.

## Preparação manual de compra a partir da conferência — 07/12/2026

O usuário forneceu referência visual com ação de compra. O painel oferece preparar uma requisição com as faltas para revisão, sem ferramenta de escrita para o modelo. A nova ação reconsulta o roteiro liberado e a disponibilidade atual, exige permissões próprias de requisição e abre o formulário existente sem persistir. Somente Salvar requisição registra a necessidade; não cria pedido, OP ou reserva. [Contrato de Compras](compras.md#preparação-pelo-assistente-de-materiais--07122026).
