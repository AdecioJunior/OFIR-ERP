# PCP ampliado — escopo inicial planejado

**Estado:** desenho de domínio para implementação futura, organizado em 18/11/2026; sem homologação industrial. O usuário selecionou o ERP-101 e autorizou organizar a Sprint 07. Histórias/aceites estão na [Sprint 07](../planejamento/sprints/07-pcp-basico.md), fonte do estado da entrega. A execução atual permanece regida por [produção](producao.md); estas regras não descrevem funcionalidades já disponíveis.

## Fronteiras e conceitos

PCP pertence a Produção e usa os contratos proprietários de Estoque para disponibilidade e empenho. Demanda é intenção de fabricar quantidade de um produto numa unidade até uma data; OP liberada é execução preservada com efeitos transacionais. Planejar, salvar a preparação e simular não liberam OP, não empenham material nem baixam estoque. Não equiparar uma previsão a saldo disponível.

Na primeira entrega, a demanda é manual, sem pedido de venda/cliente: referência operacional, produto/unidade base, quantidade, data desejada e prioridade. Não exigir pessoa, CPF, e-mail ou identificação de cliente no texto. Consulta precede inclusão; filtros, paginação, busca dentro do combo, apoio contextual e preservação de digitação seguem a [interface](../arquitetura/interface.md).

Prioridade vem do gestor; desempates usam prazo, criação e ID de forma determinística. Destacar prazo vencido sem alterar prioridade automaticamente. Preparação incompleta é permitida como demanda, mas impede informar viabilidade até que as dependências de cálculo sejam conhecidas. Liberação e atendimento são situações diferentes: mostrar quantidade demandada, execução/produzido, perdas e eventual saldo não atendido. Não declarar atendimento apenas porque a OP existe ou terminou com perdas. Produto pendente de qualidade é identificado, sem tratá-lo como livre.

Primeiro recorte: conversão integral de uma demanda em uma OP. Uma demanda já vinculada não pode ser convertida de novo, ainda que outra chave seja enviada. Cancelar demanda anterior à liberação não movimenta estoque. Após vincular OP, os comandos próprios de encerramento/cancelamento/estorno continuam sendo a autoridade e preservam o histórico; não apagar vínculo nem reabrir demanda para contornar um cancelamento. Eventual reposição é nova decisão explícita e rastreável, sem geração automática. Conversões parciais, consolidação e desdobramentos ficam para refinamento posterior.

## Calendário e capacidade nominal

Calendário versionado por posto/unidade: fuso explícito, intervalos por dia da semana e exceções datadas. Exceção específica prevalece sobre a jornada recorrente; sobreposição de intervalos nunca soma a mesma disponibilidade duas vezes. Mudança de turno que cruza a meia-noite deve ser distribuída corretamente entre datas locais. Parada/feriado reduz capacidade; revisão nova não reescreve a base de um plano anterior.

Histórico conserva o calendário usado na projeção original. A consulta/simulação corrente considera o calendário vigente para as datas solicitadas e sinaliza diferenças em relação ao plano salvo, exigindo recálculo explícito para sua revisão. Não continuar indicando capacidade antiga como disponível depois de cadastrar uma parada, nem regravar silenciosamente o histórico.

Um posto representa uma capacidade simultânea nesta entrega. Não multiplicar capacidade por número de responsáveis nem interpretar cadastro de fase como recurso infinito. A lista de postos elegíveis continua respeitando a habilitação da fase na unidade. Calendário ausente/inativo é pendência, não uma jornada presumida. Não criar cadastro de RH ou escala nominativa de pessoas.

O indicador é capacidade **nominal do dia**, não saldo de horas em tempo real. Um dia já em andamento não autoriza afirmar que toda sua jornada ainda pode ser utilizada. Tempo executado/paradas reais e estimativa restante com base em medições exigem outra entrega.

## Tempos previstos

Perfil de tempos versionado por versão do roteiro e ocorrência da etapa, com posto compatível. Fases repetidas no roteiro têm ocorrências distintas. Uma revisão nova do perfil não altera composição/controles do roteiro liberado; planejamento preserva a revisão utilizada, evitando exigir recriar o processo apenas para evoluir uma estimativa de tempo.

Registrar preparação não negativa e execução positiva em uma modalidade explícita:

| Modalidade | Necessidade prevista |
| --- | --- |
| Fixa por etapa | preparação + duração fixa |
| Por unidade do produto | preparação + quantidade planejada × tempo por unidade |
| Por lote de produção | preparação + teto(quantidade planejada / quantidade-base do lote) × tempo por lote |

Usar minutos na apresentação inicial, cálculo decimal sem conversão implícita da unidade do produto e arredondamento conservador para cima somente na ocupação em minutos, explicado na memória de cálculo. Lote de tempo não é lote de rastreabilidade de estoque. Quantidade 250 com lote-base 100 ocupa três ciclos; isso não muda a demanda para 300 nem autoriza consumo/produção fictícios. Valores que ultrapassem limites ou base de lote zero são recusados.

Tempo desconhecido não equivale a zero. Configuração de tempo é independente dos flags de consumo, quantidades, entrada e qualidade da fase. Fases sem controle quantitativo continuam com Iniciar/Concluir sem exigir quantidade do operador; a estimativa usa o planejamento, sem fingir apontamento medido.

## Simulação diária e explicação ao gestor

O gestor escolhe roteiro/posto elegível e dia previsto para cada etapa. Datas respeitam a ordem sequencial do roteiro; mesma data não prova encaixe de horários. Somar minutos das demandas/OPs programadas por posto/dia e confrontar com a capacidade nominal. A mesma origem convertida em OP entra uma única vez na carga. Ordens abertas sem programação/tempo devem aparecer como carga desconhecida, com indicação de que a análise é incompleta.

Mostrar capacidade, carga conhecida, saldo e sobrecarga com unidade explícita; permitir abrir demanda/etapa e memória do cálculo que gerou o valor. Falta de calendário, tempos, posto elegível ou carga de ordens existentes não pode resultar em situação “viável”. Ajustar datas e prioridades recalcula a projeção sem editar OP executada.

A análise é consultiva nesta primeira entrega. Não reserva máquina, distribui automaticamente carga para outro dia, calcula melhor sequência ou promete horário de término. A execução mantém as precedências atuais. Programação automática com capacidade finita é uma etapa posterior do ERP-101; não deve ser embutida nesta soma diária.

## Materiais e liberação

Conferência atual por unidade agrega os insumos das demandas selecionadas, preservando unidades e a composição escolhida. O saldo utilizável é considerado uma vez por material; não validar duas demandas independentes usando integralmente o mesmo disponível para ambas. Respeitar lotes válidos/liberados, posições ativas, bloqueios e reservas alheias conforme o contrato de Estoque. Não incluir entradas futuras de compras ou fabricação como físico disponível. MRP por período/multinível, estoque de segurança e política de reposição não integram esta conferência.

Simulação identifica instante e revisões utilizadas, sem garantir que o saldo será igual na confirmação. A ação explícita de liberar exige a autorização vigente e revalida todos os materiais pelo fluxo existente do modelo 3. OP, vínculo com demanda, empenhos, auditoria, idempotência e outbox pertencem à mesma transação. Evitar transações independentes/nested calls que confirmem OP e falhem ao vincular a origem. Reenvio e disputa entre chaves diferentes não duplicam a conversão; rollback não deixa demanda falsamente liberada.

Capacidade consultiva não altera o contrato de liberação das OPs avulsas existentes. Avisos orientam revisar o plano; não criar uma reserva finita de recurso implícita ou presumir que liberação comprova prazo/capacidade. Demanda vinculada preserva planejado e execução real sem reescrever quantidade original por perdas. Qualidade continua condicionando a disponibilidade do acabado.

## Autorização, histórico e compatibilidade

Proposta inicial utiliza `producao.consultar` para leitura e `producao.gerir` para manutenção/planejamento/liberação, com autorização de empresa e unidade no serviço, inclusive antes de replay. Não conceder automaticamente acesso a outras unidades ou consulta geral de estoque; conferência contextual usa os contratos já existentes. Granularidade própria de permissão PCP pode ser refinada com os papéis reais sem presumir RH.

Gravações são transacionais e auditadas com IDs/revisões, preservando histórico e controle otimista. Consultas/simulações usam conexões curtas e paginação, nunca sessão de banco de circuito. Planejamento de unidade não usa capacidade/saldo de outra filial implicitamente. Mudanças de calendário, tempo ou demanda não reescrevem roteiros/ordens liberados.

Migração futura é aditiva, sem atribuir prazos, tempos, calendários ou cargas a ordens antigas. OP sem esses dados permanece operacional e aparece como não programada/carga desconhecida. Preservar modelos 1/2/3, execução sequencial, empenho na liberação, consumo real parcial, perdas, entrada/qualidade, conciliação e estornos. Auditoria/rascunhos não passam a copiar nomes ou dados pessoais desnecessários. Retenção e RPO/RTO continuam nas decisões existentes; nenhuma política é executada por organizar PCP.

## Evolução posterior do ERP-101

Após esta base: programação com capacidade finita e horários; depois MRP temporal, estruturas multinível com detecção de ciclos e política fabricar/comprar explícita; então replanejamento/previsto × realizado com tempos medidos. Integrações com Vendas/Compras exigem contratos próprios quando esses módulos existirem. Retrabalho, paralelismo e terceirização são refinamentos separados, sem inclusão tácita no agendamento.

Referências conceituais públicas consultadas no planejamento: [Millennium — Produção Operacional](https://share.linx.com.br/download/attachments/339325459/Apostila_09_Produ%C3%A7%C3%A3o%20Operacional.pdf?api=v2&modificationDate=1664886811972&version=1), com previsão por estimativa/pedido e análise de necessidades; [Millennium — manual de APS](https://info.millennium.com.br/cms/images/stories/arquivos/Manual_do_APS.pdf), com recursos, calendários e análise de capacidade. O manual APS é legado; serve como orientação conceitual, sem alegação de equivalência atual de produto, API, telas ou regras do OFIR.
