# Produção — manual operacional e revisão da Sprint 04

**Aceite funcional — 23/11/2026:** usuário declarou validados os fluxos atuais de cadastros, acessos, estoque e produção por OP direta (item 1 da revisão de evolução). A pendência funcional anterior desses fluxos está substituída por este aceite. O roteiro e as evidências anteriores ficam preservados; esta declaração não registra nova execução de cada cenário nem amplia a decisão de uso industrial. Fonte de estado nas Sprints 02/03/04 e em [planejamento](../planejamento/README.md).

**Fluxo atual — 23/11/2026:** abrir Produção → Ordens e apontamentos → Nova ordem, selecionar o roteiro e informar referência, quantidade e posição do acabado. Conferir materiais e confirmar liberação, depois acompanhar/apontar as fases. PCP adiado por decisão do usuário: não configurar carteira, calendários ou tempos para usar a OP direta. Necessidades de produção ficam para refinamento com os pedidos. [Decisão](../planejamento/sprints/07-pcp-basico.md#decisão-vigente--23112026).

Estado: primeira entrega interna em validação. Revisão humana autorizada para o final; não representa homologação industrial ou liberação de produção real.

## Novo fluxo configurado — 17/11/2026

O preenchimento dos formulários transacionais da OP e do estoque é salvo automaticamente nesta aba durante a digitação, com indicação de rascunho salvo. Reabrir o mesmo contexto recupera campos e chave, sujeitos a expiração de 30 minutos e disponibilidade do armazenamento do navegador. Rascunho não é confirmação de operação.

Fase com os quatro controles desmarcados: use **Iniciar fase** e, ao terminar o trabalho, **Concluir fase**. A confirmação pede somente observações opcionais. Não informa quantidade, perdas ou consumo e não movimenta estoque. A próxima etapa recebe o saldo de continuidade da ordem automaticamente. A regra também atende fases já iniciadas do modelo 3, sem recriar a OP ou alterar sua configuração preservada. Fases com controle de quantidades, consumo ou entrada mantêm os apontamentos aplicáveis; modelos antigos conservam seu comportamento.

Verificação da conclusão sem quantidade em 17/11/2026: build Release sem avisos/erros e 15 testes aprovados com PostgreSQL isolado e HTTP. Inclui recusa de conclusão antes de iniciar e em fase com controles, autorização antes de replay, chave/conteúdo, rollback após falha na outbox, transmissão do saldo para a próxima etapa, ausência de movimento de estoque, estorno e formulário sem campo de quantidade. Chrome conferiu a confirmação com HTML sintético em 1440 e 390 px, sem transbordamento horizontal. Host local pronto (HTTP 200); nenhuma ordem do banco de uso foi executada ou alterada nessa verificação. Aceite humano permanece pendente.

Antes de liberar, informe a quantidade e use **Conferir materiais**. A tabela mostra material/unidade, necessário, disponível para reservar e falta; **Entender a disponibilidade dos materiais** explica físico, reservado, bloqueado e não utilizável. Se faltar, ajuste a quantidade e confira novamente ou regularize os materiais antes de liberar. **Conferir estoque deste material** abre um painel lateral quando permitido, mantendo a OP preenchida. Fechar ou pressionar Escape devolve o foco ao material. **Registrar entrada em outra aba** abre uma operação completa com o material já selecionado; **Voltar à OP** retorna à origem e atualiza os saldos sem reenviar a ordem. O depósito/lote/endereço de entrada referem-se ao produto acabado; não selecionam a origem dos insumos. A conferência não reserva estoque, e alterar a quantidade exige atualizá-la. Se a liberação encontrar insuficiência, nada é gravado e a tela reapresenta os saldos atuais por material, preservando campos e chave da tentativa.

Conferência técnica desta melhoria: build Release sem avisos/erros, 15 testes gerais aprovados e regressão HTTP posterior aprovada, incluindo quantidade vazia/zero, consulta antes do destino, manutenção da chave, falta por material e tentativa rejeitada sem reserva. PostgreSQL isolado verifica soma de material em etapas diferentes, saldo comprometido, interdição, autorização e ausência de efeitos da consulta. Chrome headless, com HTML sintético e perfil isolado, conferiu layout em 1440 e 500 px, cartões legíveis nos detalhes de saldo e ocultação da conferência anterior após mudar a quantidade. Não foram enviados lançamentos ao banco de uso; aceite humano permanece pendente.

Evidência técnica em 17/11/2026: build Release sem avisos/erros e suíte completa aprovada (15 testes, PostgreSQL real isolado e HTTP). `ProductionFlowChecks` verifica empenho na liberação/replay, disputa de saldo entre OPs, falha posterior ao empenho com rollback integral, insuficiência sem ordem/chave residual, cópia preservada de configuração, consumo parcial com perdas e conciliação, meta da próxima etapa, perda integral, entrada imediata ou bloqueada, aprovação parcial/autorização/replay, impedimento de uso de quantidade bloqueada, rollback após entrada/bloqueio, estorno com aprovação parcial, encerramento/cancelamento e reconciliação física/reservada/bloqueada. HTTP verifica flags de fase, roteiro, liberação/empenho, consumo, perda, qualidade parcial, estorno e cancelamento. Migration 017 aplicada em `ofir_dev` com host parado, sem alteração retroativa de ordens/saldos; host local iniciado com prontidão HTTP 200. A ferramenta de navegador apresentou falha de inicialização nesta sessão; a conferência visual e o aceite humano permanecem pendentes.

Este é o roteiro vigente para novas versões (modelo 3), conforme [regras de produção](../dominio/producao.md#fluxo-vigente-autorizado--17112026). As seções anteriores de evolução e exemplos abaixo continuam úteis para ordens dos modelos 1/2; onde houver diferença, seguir este roteiro.

1. **Fases de produção:** editar somente as fases que precisam de controles especiais e marcar as opções de consumo, quantidades/perdas, entrada e qualidade aplicáveis. As demais fases seguem com andamento básico e não exigem confirmação adicional. Só marcar entrada na fase final; qualidade só pode ser exigida em uma fase que gera entrada. Uma fase sem insumos não precisa exigir consumo. A aprovação para continuidade será calculada como processada menos perda; ela não substitui a avaliação da qualidade do produto.
2. **Composição e roteiros:** copiar a versão existente ou preparar uma nova, mantendo controles especiais somente nas fases em que forem necessários. Fases sem controles especiais também podem participar e não bloqueiam a gravação. Preencher primeiro a **Sequência de fabricação**, antes da composição. Depois associar cada material à sua etapa de consumo: a lista mostra somente etapas com fase escolhida e consumo habilitado. Uma linha sem fase não aparece como “10 · Selecione”. Conferir nos detalhes as configurações preservadas e liberar a versão. A nova ordem mostra todos os roteiros liberados. Os anteriores aparecem com Atualizar roteiro e, ao selecionar, exibem o produto, o acesso à nova versão. A liberação da OP exige a versão atualizada.
3. **Nova ordem:** informar quantidade e posição do produto. Ao confirmar, o sistema empenha a composição inteira em posições ativas e utilizáveis da unidade, priorizando vencimento próximo e podendo usar mais de um lote. Falta de qualquer material rejeita toda a liberação. Conferir o quadro de posições dos empenhos: físico preservado, reservado aumentado, livre reduzido.
4. **Andamento:** iniciar e apontar parcelas. Se habilitado, informar quantidade processada, perda/refugo e motivo obrigatório da perda. A quantidade que segue é processada menos perdas. Informar consumo real e posição de cada material, com observação se divergir do previsto. Para usar lotes diferentes do mesmo material, fazer parcelas separadas. O sistema baixa físico e empenho juntos; ao completar a etapa, libera sobras dela automaticamente. O previsto original permanece preservado. Perda integral deixa a próxima etapa sem saldo; iniciar essa etapa registra sua conclusão sem gerar produto.
5. **Entrada parcial:** cada apontamento da fase geradora recebe somente a quantidade sem perdas. Sem exigência de qualidade, fica disponível de imediato, respeitadas validade/interdição do lote. Com qualidade, físico e bloqueado aumentam juntos; não há produto livre antes da aprovação.
6. **Qualidade do produto produzido:** usuário com consulta de produção e permissão de qualidade na unidade clica **Aprovar quantidade** no apontamento. Informar quantidade e motivo. Pode aprovar parte: só a parte aprovada sai do bloqueado e o restante continua indisponível. Não há outra entrada física. Produto sem aprovação permanece bloqueado mesmo após conclusão/cancelamento da OP. Não usar a liberação global do lote para substituir essa ação.
7. **Encerrar OP e conciliar empenhos / Cancelar OP e liberar empenhos:** conferir e informar motivo. Libera reservas remanescentes; consumos/entradas/histórico e pendências de qualidade permanecem. A execução é encerrada. Para desfazer efeitos, estornar os apontamentos elegíveis antes do encerramento gerencial. A conclusão normal da última fase já concilia todas as sobras.

Exercício: preparar 20 kg de material e uma OP de 10 unidades, com 2 kg/unidade na primeira fase e entrada com qualidade na segunda. Na liberação, físico=20, reservado=20, livre=0. Apontar 10 processadas, 1 perdida e consumo real=19 kg com justificativa: físico=1, reservado=0 após conciliar 1 kg de sobra, próxima fase recebe 9. Na final, apontar 4: produto físico=4, bloqueado=4, livre=0. Aprovar 2: físico=4, bloqueado=2, livre=2. Finalizar as outras 5 e conferir as parcelas/pendências separadas. Em outra OP parcialmente consumida, cancelar e verificar que só as reservas abertas voltam ao livre. Repetir com saldo insuficiente, conta sem qualidade, lote interditado/vencido e reenvio da mesma chave.

## Operação dos modelos anteriores e evolução

Os detalhes a seguir registram os modelos anteriores. Liberação sem reserva automática, confirmação de liberação de sobra e ausência de perdas são comportamentos legados; não se aplicam ao novo fluxo acima.

## O que este processo controla

A ordem responde o que fabricar, em qual unidade, quanto, seguindo qual composição e sequência de fases. O andamento mostra quanto de cada fase já foi executado e quem fez cada apontamento. A composição informa os insumos necessários por unidade produzida. A rastreabilidade liga os lotes efetivamente consumidos ao lote do produto gerado.

Cadastros não criam quantidade em estoque. Liberar uma ordem também não cria saldo nem reserva automaticamente materiais. Nesta entrega, os efeitos de estoque acontecem em cada apontamento da **fase final**, com baixa proporcional dos insumos e entrada da parcela produzida na mesma confirmação. Fases anteriores registram andamento; não simulam estoque intermediário ou custos.

## Preparação e permissões

Na unidade onde a ordem será executada, conceder explicitamente as permissões necessárias em Usuários e permissões:

- **Consultar produção, roteiros e ordens**: acesso às consultas e opções cadastrais necessárias ao fluxo.
- **Manter fases, postos, roteiros e liberar ordens**: planejamento e alteração do responsável de etapa ainda não iniciada.
- **Iniciar e apontar minhas fases de produção**: execução das fases atribuídas à própria conta.
- **Estornar apontamentos de produção**: compensação integral de um apontamento, respeitando dependências e estoque.

Uma permissão na matriz não é herdada pela filial. A matriz pode administrar esses acessos selecionando explicitamente a filial. O bootstrap local habilita somente o administrador conhecido na matriz, preservando a senha; outras contas/unidades continuam exigindo concessão explícita. Ser responsável por uma fase não substitui a autorização atual para apontar.

## 1. Cadastrar fases

Abra **Produção → Fases de produção**. Consulte antes de incluir. Exemplos: Corte, Dobra, Montagem, Conferência. Cadastre código e nome e mantenha a situação ativa.

A fase é reutilizável. Corte pode ser a primeira etapa de um produto e a segunda de outro. A sequência pertence ao roteiro do produto; não escolha uma próxima fase global nesse cadastro.

## 2. Cadastrar postos

Abra **Produção → Postos de trabalho**. Inclua código e nome do recurso desta unidade e marque as fases que ele pode executar. Exemplos: Serra 01 para Corte, Bancada 02 para Montagem e Conferência.

O posto pertence à unidade ativa. Uma ordem da matriz não pode usar um posto cadastrado em outra filial. A fase e o posto precisam estar ativos e habilitados entre si para preparar/liberar o roteiro.

## 3. Preparar composição e roteiro

Abra **Produção → Composição e roteiros → Novo roteiro**. Selecione o produto a fabricar e descreva a versão do processo.

Na composição, selecione a etapa de consumo de cada insumo e informe quanto é necessário para fabricar **1 unidade base do produto**. Exemplo: para fabricar 1 UN de conjunto, consumir 2 UN do componente A e 3 UN do componente B. As unidades podem diferir entre os componentes; cada quantidade é expressa na unidade base do respectivo item. O sistema não faz conversão de unidade nem arredonda silenciosamente.

Na sequência, adicione as etapas e informe sequência, fase, posto habilitado e responsável. Use 10, 20, 30… para facilitar a inclusão de etapas intermediárias. A menor sequência é a inicial, a maior é a final; com uma única etapa, ela cumpre os dois papéis. Uma fase pode repetir em posições diferentes, mas a sequência não pode se repetir.

Os responsáveis disponíveis são contas ativas autorizadas a apontar nesta unidade. Não use a conta de outra pessoa para registrar uma conclusão: o executor real será sempre o usuário autenticado.

Salve o rascunho, confira os itens/quantidades e a sequência e clique em **Liberar esta versão**. Depois de liberada, a versão não é editada. Para evoluir, use **Criar nova versão a partir desta**. Ordens já liberadas preservam sua cópia; mudar a fase, a composição ou um roteiro futuro não altera seu histórico.

## 4. Liberar a ordem

Abra **Produção → Ordens e apontamentos → Nova ordem**. Escolha uma versão liberada e clique em **Preparar ordem**. Informe a referência da ordem, a quantidade planejada e a posição de entrada do produto: depósito, lote e endereço quando controlados. Cadastre o lote antes, quando necessário.

Confira e clique em **Liberar ordem**. A ordem nasce Liberada, com todas as etapas aguardando execução. Confira a composição preservada e os responsáveis antes de fabricar. A referência deve ser única na unidade.

A composição, as identificações operacionais e as unidades base são preservadas. Se a unidade base mudar após a liberação do roteiro, o sistema exige conferência e nova versão, evitando mudar o significado das quantidades.

## 5. Iniciar e apontar as fases

**Observações** são opcionais ao iniciar/apontar no andamento normal. Se a fase não tem insumos, a tela não mostra informações de consumo. Quando há insumos e o real difere do previsto, explique a diferença nas observações para confirmar. Estorno e empenho/liberação gerencial continuam pedindo motivo obrigatório.


Nos detalhes da ordem, o responsável autenticado encontra **Iniciar fase** na primeira etapa disponível. Confirme quando o trabalho começar. Depois, use **Apontar quantidade** para registrar a quantidade concluída na parcela atual.

Uma ordem de 5 UN pode receber apontamentos de 2 UN e depois 3 UN na mesma fase. O acumulado não pode ultrapassar 5. Quando atingir 5, a fase é concluída e a próxima pode começar. Antes disso, a próxima continua aguardando. O início/fim e os apontamentos preservam usuário e instante.

A gestão pode alterar o responsável de uma fase ainda não iniciada; isso fica no histórico. Não é possível declarar que outro usuário executou o apontamento. Trocas de executor durante uma fase já iniciada, perdas, paralelismo e retrabalho ainda exigem refinamento próprio.

O percentual de andamento distribui o progresso entre as fases e considera a parcela apontada na etapa atual. **50% de andamento não significa necessariamente 50% de produto disponível no estoque**: a disponibilidade depende dos apontamentos da fase final.

## 6. Empenhar, consumir e conferir o estoque

Nos detalhes da ordem, cada fase aberta com insumos oferece **Empenhar materiais** ao gestor de produção. A sugestão desconta consumo já realizado e empenhos abertos do previsto total; confira e ajuste quanto realmente deseja reservar. Selecione depósito/lote/endereço e confirme com motivo. O físico não muda: a quantidade vai para reservado e sai do disponível livre. **Liberar empenhos** devolve o aberto da etapa ao livre, sem estornar consumos.

Ao **Apontar quantidade**, confira os insumos daquela etapa e o previsto proporcional à parcela executada. Informe o consumo real na unidade de cada item e as posições físicas dos consumos positivos. Explique diferenças nas observações. O mesmo produto pode ser utilizado em etapas distintas. O apontamento baixa o real, utiliza o empenho da própria etapa e posição, e exige saldo livre para qualquer excedente. Não utiliza reservas manuais nem as de outras ordens/etapas. Sem empenho, pode utilizar saldo livre autorizado.

Exemplo: previsto e empenhado de 20 kg, consumo real de 21 kg. O físico diminui 21 kg, o empenho aberto diminui 20 kg e há 1 kg de consumo excedente, com desvio de +1 kg sobre o previsto executado. Com apenas 20 kg disponíveis para essa ordem, o excedente é rejeitado sem gravar parcialmente. Se consumir 19 kg ao completar a fase, marque a confirmação de liberação do restante: baixa 19 kg e libera 1 kg de empenho. Sem marcar, o apontamento é rejeitado inteiro para conferência.

A fase final também dá entrada na parcela do produto; não baixa novamente materiais já consumidos em fases anteriores. Lote/endereço são obrigatórios onde houver controle. Cada componente usa uma posição por parcela; para usar outros lotes/locais, dividir em parcelas compatíveis.

Confira nos detalhes **Previsto, empenhado e consumido por etapa**: previsto total, empenhado acumulado, empenho aberto, consumo real e desvio sobre as parcelas executadas. Empenhado acumulado inclui reservas que depois foram utilizadas/liberadas; não deve ser somado ao físico. Confira posições dos empenhos, rastreabilidade dos lotes e extrato. O saldo reservado do estoque inclui reservas manuais e empenhos de produção; Minhas reservas continua mostrando somente reservas manuais do titular.

Falha de estoque/qualidade ou de confirmação desfaz a operação inteira, inclusive andamento e empenhos. Reenvie a mesma chave em caso de resultado indefinido; não criar movimentos manuais para completar uma confirmação. Ordens antigas exibem aviso e preservam consumo proporcional final. Para novas fichas por etapa, copie a versão antiga, configure as etapas e libere a nova versão.

## 7. Estornar um apontamento

Estornar desfaz os efeitos daquele apontamento, independentemente do motivo, preservando seu registro original. Nesta entrega, o estorno é integral de um apontamento, começando pelo último vigente da fase. Não confundir com apagar a ordem ou corrigir diretamente seu saldo.

Nos detalhes, clique em **Estornar apontamento**, confira e informe o motivo. Não pode existir execução em fase posterior. O estorno devolve os consumos reais daquela etapa e recompõe os empenhos utilizados/liberados por aquele apontamento; na fase final também retira a quantidade produzida, atomicamente. Recompor uma sobra liberada exige disponibilidade. Se o produto já foi consumido/reservado/bloqueado e faltar saldo livre, o estorno é rejeitado inteiro.

Após estornar, confira o original marcado como estornado, os movimentos compensatórios e o retorno da fase/ordem ao andamento. Não estorne isoladamente uma entrada ou baixa gerada pela produção pelo extrato de estoque: use o apontamento para preservar todos os efeitos e vínculos.

## Exercício de revisão sugerido

Em uma unidade de treinamento, prepare 30 UN de A e 30 UN de B, sem reservas/bloqueios, e zero do conjunto. Defina 2 A + 3 B por conjunto, ambos na etapa final, e três fases. Depois repita associando A à primeira etapa: sua baixa deve ocorrer ali, sem repetir na final. Libere uma ordem de 5 conjuntos.

- Primeira fase: apontar 2 e depois 3. A fase seguinte só abre após o total de 5.
- Segunda fase: apontar 5. Os saldos de materiais continuam iguais; ainda não houve apontamento final.
- Fase final: apontar 2. Esperar A=26, B=24 e conjunto=2.
- Apontar as 3 restantes. Esperar A=20, B=15 e conjunto=5; ordem concluída.
- Estornar o último apontamento de 3. Esperar A=26, B=24 e conjunto=2; ordem em andamento e histórico preservado.

Repetir testes com outra conta responsável, filial sem autorização, lote bloqueado/vencido, saldo reservado e reenvio da mesma operação. Registrar responsável, data, resultado e pendências. Não usar dados pessoais desnecessários nos motivos.

## Limites e aceite

Esta é a primeira execução interna sequencial. Ainda não inclui MRP, programação de capacidade, perdas, sucata, retrabalho, fases paralelas, terceirização funcional, custos industriais ou consumo de reservas manuais por titular. A outbox é gravada com a operação; o worker de entrega é escopo da Sprint 05.

A revisão humana e a validação em terminal/rede industrial continuam pendentes. O desenvolvimento autorizado não fecha automaticamente as Sprints 02/03/04 nem libera o ambiente para produção real.

## Apoio à OP e preservação do preenchimento — 17/11/2026

Build Release sem avisos/erros e integração HTTP com PostgreSQL isolado aprovados. A integração verifica consulta de posições por material da composição, autorização, rejeição de material alheio ao roteiro e de retorno externo, entrada de apoio com produto selecionado e conferência parcial dos materiais sem emitir operação de estoque.

Chrome com dados sintéticos aprovou 12 cenários tanto em desktop quanto em 500 px: salvamento durante a digitação sem copiar token, preservação de campos/chave ao consultar estoque, retorno de foco/rolagem ao fechar, conferência sem navegação, entrada em aba de apoio com retorno e atualização, recuperação após recarga, isolamento entre usuários, expiração, cancelamento restrito ao contexto atual, impedimento de confirmação quando o armazenamento falha, limpeza no logout e ausência de comandos críticos enviados. A conferência visual cobriu o painel lateral no desktop e o diálogo em tela estreita. As evidências estão em `output/produto-selecao/`; o servidor de prévias não grava dados de negócio. Aceite humano permanece pendente.


## Evidências técnicas — 16/11/2026

Evolução por etapa: migration 015 aplicada localmente após build Release sem avisos/erros e 15 testes aprovados. `ProductionConsumptionChecks` cobre material em duas etapas, empenho/replay/autorização, disputa entre ordens, consumo excedente, saldo insuficiente, falha induzida após efeitos com rollback integral, consumo menor e liberação explícita, estorno restaurando empenhos e entrada somente na etapa final. `ProductionHttpChecks` exercita empenho e apontamento pela aplicação. Reconciliação confere físico e reservado; runtime não altera os novos históricos. Chrome conferiu vínculo dinâmico da etapa, cálculo decimal exato, preservação do real editado, consumo zero, recuperação do real/checkbox sem corromper fallback falso e adaptação em 500 px, sem enviar lançamentos no banco de uso. Servidor local pronto (HTTP 200); revisão humana continua pendente.

Build Release sem avisos/erros e suíte completa aprovada (15 testes; cenários internos PostgreSQL/HTTP). Inclui banco descartável próprio, migração/reaplicação, proteção dos históricos, fluxo completo com dois responsáveis, cópia preservada, parciais, mesma chave com quantidade equivalente, interdição/validade, bloqueio concorrente do lote, disputa de quantidade da mesma ordem e de insumo por duas ordens, falha induzida após movimentos/genealogia e rollback integral, compensação de estoque e reconciliação. HTTP exercita cadastro, composição, publicação, ordem, avanço, produção final e estorno, sem depender do protótipo.

Chrome conferiu prévias sintéticas: adição/remoção e reindexação de itens/etapas, seleção de posto habilitado, responsável, endereço obrigatório em posição controlada, visualização da ordem concluída/genealogia e adaptação em 500 px. Dados de demonstração pertencem exclusivamente aos bancos descartáveis. Aceite humano continua pendente.
## Usabilidade do painel e dos cadastros

Conferência técnica desta evolução em 16/11/2026: build Release sem avisos/erros, 15 testes aprovados e Chrome com persistência dos blocos, próxima ação, ajuda sem tabstop preservando o rascunho, validação/edição/reindexação das etapas e telas de 500 px. Consulta do painel exercitada contra PostgreSQL isolado para progresso parcial, troca de responsável e impedimento de acesso a outra unidade. Conferência visual local sem enviar formulários de negócio; aceite humano permanece pendente.

No **Início**, use **Configurar painel** para escolher **Ordens em aberto**, **Minhas fases disponíveis** e **Atalhos das áreas**. A seleção fica salva neste navegador para sua conta e unidade. Os blocos mostram até 12 ordens recentes em aberto e são atualizados ao abrir/recarregar a página; **Consultar todas as ordens** abre a consulta completa. Minhas fases mostra apenas a fase atualmente disponível atribuída a você. Ocultar um bloco não muda permissões nem interrompe uma ordem.

Nos cadastros de fases e postos, clique em **?** ao lado de Código ou Nome para consultar conceito e exemplos. A ajuda preserva os campos e não entra na sequência de Tab. No roteiro, cada etapa preenchida fica numa linha resumida. Clique em **Editar** para expandir; **Concluir edição da etapa** recolhe a linha. **Adicionar etapa** confere a etapa atual e abre a próxima, sem manter todos os formulários expandidos. O roteiro continua sendo salvo por **Salvar rascunho**; concluir uma linha não grava a versão no banco.

Para dar andamento, abra a ordem e use o quadro **Próximo passo**. O responsável autenticado clica em **Iniciar fase**, confere e confirma o início. Depois utiliza **Apontar quantidade** para registrar quanto realmente foi executado, em uma ou mais parcelas. O restante diminui a cada apontamento; ao completar a quantidade planejada, a próxima fase fica disponível para o responsável dela. Cada apontamento consome os insumos previstos naquela etapa, pelo real informado. A fase final também acrescenta o produto ao estoque. O percentual do painel mede as fases, não a quantidade de produto já disponível. Sem botão de execução, confira a conta responsável e a permissão de apontamento na unidade; o gestor pode alterar o responsável antes do início.
