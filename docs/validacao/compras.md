# Compras — operação e revisão humana do ERP-103

Primeira fatia autorizada em 23/11/2026. **Aceite humano registrado em 24/11/2026:** usuário declarou fechados pedido de compra e recebimento de materiais, incluindo os leiautes aprovados. Pendências anteriores de revisão humana desses fluxos ficam substituídas por esse aceite. Evidências técnicas na [entrega ERP-103](../planejamento/erp-103-compras.md); a declaração não presume nova execução de cada cenário abaixo. A produção continua por OP direta; PCP e pedidos de venda permanecem adiados.

## Como usar

### Documento do pedido aprovado — 27/11/2026

Evolução autorizada: prévia, impressão no navegador, download direto de PDF e dados do emitente. Revisão funcional desta nova fatia pendente; aceites anteriores preservados.

1. Em **Administração → Empresa e filiais**, use **Configurar empresa** para razão social/nome fantasia. Edite a matriz ou filial para CNPJ, inscrição estadual, endereço e contato institucional. Dados são próprios da unidade; não repita o CNPJ da matriz nas filiais. Campos adicionais são opcionais, mas o documento sinaliza emitente incompleto. Erro de validação mantém os valores digitados.
2. Abra os detalhes de um pedido com aprovação registrada e use **Documento do pedido**. Confira emitente, fornecedor, previsão, itens, preços de seis casas e total. O comercial vem da aprovação; o bloco do emitente vem do cadastro atual, identificado com versões e data de geração.
3. Use **Imprimir** para abrir a impressão do navegador ou **Baixar PDF** para obter o arquivo diretamente. **Voltar ao pedido** retorna aos detalhes. Download exige a mesma consulta de Compras na unidade, inclusive após revogação; não exige gestão de Organização.
4. Documento de pedido cancelado recebe destaque **CANCELADO** e explica que preserva o pedido originalmente aprovado e que o saldo restante foi encerrado. Não usar como nova compra. Pedidos sem aprovação registrada, inclusive anteriores ao fluxo, não oferecem este documento; não criar aprovação retroativa.
5. Gerar, baixar ou imprimir não altera estoque, registra envio ou cria aceite do fornecedor. O emitente pode mudar em nova geração após atualização cadastral; itens/preços/fornecedor aprovados permanecem os mesmos. O PDF não representa nota fiscal nem assinatura digital certificada.

Revisão sugerida (sem execução humana presumida): preencher empresa/matriz, conferir uma filial distinta, testar CNPJ/CEP/e-mail inválidos sem perder campos, comparar prévia/PDF com o pedido aprovado e nomes cadastrais alterados, imprimir pedido com várias páginas, conferir cancelamento e perfil somente consulta. [Regras](../dominio/compras.md#documento-do-pedido-aprovado--27112026).

### Aprovação e cópia de pedidos — evolução de 24/11/2026

Implementadas localmente e aprovadas funcionalmente pelo usuário em 27/11/2026, após informar as validações manuais e confirmar “Item 1 considere aprovado”. Inclui os últimos ajustes visuais de Compras. O aceite substitui a pendência desta evolução; não discrimina a execução individual dos cenários abaixo nem representa aceite formal da empresa piloto. [Registro](../planejamento/erp-103-compras.md#aceite-e-direção-de-fechamento--27112026) e [contrato e compatibilidade](../dominio/compras.md#contrato-da-implementação--24112026).

1. Em **Compras → Pedidos de compra**, salve um pedido direto ou gere pela requisição/cotação. Todo pedido novo inicia **Rascunho**. Confira os dados e use **Enviar para aprovação**.
2. Em **Usuários e permissões**, conceda **Aprovar pedidos de compra** (`compras.aprovar`) e consulta de compras na unidade ao profissional que decidirá. O administrador local conhecido recebe essa permissão pelo bootstrap; outras contas exigem concessão explícita. Gestão e aprovação são permissões separadas, sem restrição por valor ou autoria.
3. Abra o pedido **Aguardando aprovação** e use **Aprovar pedido** ou **Reprovar pedido**, conferindo composição, preços e total antes de confirmar. Reprovar exige motivo. Editar antes da aprovação devolve a Rascunho; a versão antiga não pode ser aprovada.
4. Após aprovar, confira responsável/data e faça os recebimentos pelo fluxo existente. O conteúdo aprovado fica imutável, inclusive se os nomes cadastrais mudarem. Para corrigir, **Cancelar saldo restante** com motivo e **Copiar pedido**. Recebimentos confirmados permanecem; correções do recebido exigem estorno no Estoque.
5. A cópia abre outro pedido em edição, com novo número e vínculo à fonte. Confira preços/prazo/cadastros, salve e envie para sua própria aprovação. Não herda aprovação, recebimentos ou vínculos de requisição/cotação. Cadastros copiados precisam estar ativos.
6. Pedidos anteriores à migration aparecem como **Anterior ao fluxo de aprovação** e conservam o processamento anterior, sem aprovação retroativa. Em desconexão use **Conferir resultado** antes de reenviar, preservando dados e chave.

Roteiro sugerido para revisão humana, ainda sem execução presumida: criar/enviar/aprovar/receber parcialmente; conferir bloqueio de edição e cancelar saldo; copiar e conferir novo rascunho sem recebimentos; reprovar outro pedido com motivo, editar e reenviar; testar perfil sem permissão de aprovação. Histórico mostra criação/alterações/envio/decisão/recebimento/cancelamento, dez eventos por página.

### Cotações — evolução de 24/11/2026

Adequação visual em 27/11/2026: comparação/detalhes organizam identificação e propostas em cartões, com resumo e botões gerais no painel direito, abaixo no tablet/celular. Registrar proposta, cancelar, abrir requisição/pedido e voltar usam botões; revisar/escolher ficam junto ao fornecedor. **Ver preços por item** e **Conferir proposta desta revisão** têm aparência de botão e expansão por teclado. Consulta, formulários e paginação também seguem o padrão de botões. Alertas de vencimento/inatividade e permissões permanecem preservados.

Fatia implementada localmente, com verificação técnica aprovada. **Aceite funcional em 24/11/2026:** o usuário confirmou “Então está aprovado, fiz os testes manuais”, aprovando a fatia entregue de cotações/propostas, comparação, revisões e escolha manual com geração de pedido vinculado. Substitui a pendência de revisão humana dessa evolução; a declaração não discrimina a execução de cada cenário. [Registro do aceite](../planejamento/erp-103-compras.md#aceite-funcional-das-cotações--24112026).

Exige `compras.consultar` e `compras.requisicoes.consultar`; manutenção/escolha exige também `compras.gerir`. Solicitantes sem consulta comercial continuam sem acesso a preços/propostas.

1. Abra **Compras → Cotações de compra → Nova cotação**, pesquise uma requisição aberta e confira seus itens. Também é possível abrir a cotação pelos detalhes da requisição. Informe referência e confirme a abertura.
2. Use **Registrar proposta** para cada fornecedor. Informe preços de todos os itens, previsão de entrega, referência/validade/condições opcionais. Materiais, unidades e quantidades são preservados. Condições de pagamento são informativas; não criam títulos financeiros.
3. Compare os cartões de fornecedor e expanda os preços por item. **Revisar proposta** conserva a versão anterior no histórico. Proposta vencida precisa de revisão antes de escolher; fornecedor precisa estar ativo.
4. Use **Escolher proposta**, confira composição/total/prazo e informe o motivo. A confirmação gera um único pedido vinculado à requisição e à proposta, agora em Rascunho; envie e aprove antes de receber. Nenhuma escolha é automática por menor preço.
5. Se a requisição for editada, cancelada ou convertida diretamente, a cotação conserva o contexto anterior e deixa de permitir propostas/escolha. Cancele com motivo para preparar outra da versão atual quando necessário. Cancelar cotação não cancela a requisição.
6. Em desconexão, mantenha dados/chave e use **Conferir resultado** antes de reenviar. Campos são recuperados na mesma conta/aba/contexto; recuperar não confirma operações.

Roteiro de referência para operação/regressão, sem afirmar execução individual dos cenários pelo aceite acima: abrir cotação de requisição, registrar dois fornecedores com preços/condições distintos, revisar uma proposta e conferir seu histórico, escolher com motivo e conferir o pedido, testar outro caso com requisição alterada e cancelamento de cotação. Alçadas/envio externo, parcial/consolidação, frete/tributos e financeiro ficam posteriores.

### Requisições internas — evolução de 24/11/2026

Adequação visual em 27/11/2026: nos detalhes, identificação/justificativa e materiais ficam à esquerda; resumo e botões de gerar/abrir pedido, editar, cancelar e voltar ficam no painel direito. Consulta/abertura de cotações têm um grupo próprio nesse painel. Em tablet/celular, o painel passa para baixo dos itens; histórico fica em cartão separado, com paginação por botões. Consulta e formulários também usam navegação por botões, conforme o [padrão de toque](../arquitetura/interface.md#botões-e-detalhes-para-toque--24112026). Ações continuam condicionadas ao estado e às permissões existentes.

Evolução implementada localmente e tecnicamente verificada. **Aceite funcional em 24/11/2026:** após a entrega, o usuário declarou “Perfeito, testado e aprovado”, aprovando requisições internas e geração integral de pedido vinculado no escopo implementado. Substitui a pendência de revisão humana dessa fatia, sem afirmar execução individual de todos os cenários. [Registro do aceite](../planejamento/erp-103-compras.md#aceite-funcional-das-requisições--24112026).

Consulta exige `compras.requisicoes.consultar`; Nova/Editar/Cancelar exigem também `compras.requisicoes.gerir`. Gerar pedido exige consulta da requisição e `compras.consultar`/`compras.gerir`. Conceder por unidade em Usuários e permissões; solicitantes não precisam consultar preços. [Evidências técnicas](../planejamento/erp-103-compras.md#evidências-técnicas-das-requisições--24112026).

1. Abra **Compras → Requisições de compra → Nova requisição**. Informe referência, data da necessidade, justificativa operacional e materiais/quantidades na unidade base. Pesquise no próprio combo e salve. A situação inicial é **Em aberto**; não há efeito no estoque.
2. Enquanto aberta, edite pela consulta ou cancele com motivo. O histórico conserva evento, versão, responsável técnico e UTC. Se outra operação alterar a requisição, atualize a consulta antes de confirmar.
3. Com acesso comercial, abra os detalhes e use **Gerar pedido de compra**. Selecione fornecedor e previsão, informe preços em R$ e confira o total. Todos os materiais/unidades/quantidades são preservados. A confirmação gera um único pedido vinculado e a situação **Pedido gerado**.
4. Abra o pedido em Rascunho, envie e aprove antes de receber. A requisição conserva a intenção original; alterações/cancelamento do pedido não a reabrem. O link para preços/detalhes do pedido aparece somente para quem pode consultar Compras.
5. Após desconexão, confira o resultado antes de reenviar e mantenha a mesma chave/dados. O rascunho permanece na mesma aba/conta por até 30 minutos. Nenhuma recuperação confirma automaticamente.

Roteiro de referência para operação/regressão desta evolução (o aceite acima não discrimina a execução de cada cenário): criar/editar uma requisição, conferir data/unidade/precisão, recuperar rascunho com duas linhas, cancelar outra com motivo, gerar pedido com preço de seis casas, conferir vínculos e separação de permissões, acompanhar recebimento pelo fluxo existente. Conversão parcial/consolidação e alçadas permanecem posteriores; cotações evoluem na seção acima.

### Pedido direto e recebimento — primeira entrega aceita

1. Abra **Compras → Pedidos de compra**. A tela começa na consulta; use **Novo pedido** para registrar fornecedor, referência operacional, previsão de entrega e materiais. Pesquise fornecedor/material no próprio combo. Quantidades usam a unidade base; preços comerciais são em R$, com até seis casas. Salvar o pedido não movimenta estoque.
2. Para pedidos novos, envie e aprove conforme a seção acima; depois abra **Detalhes → Receber materiais deste pedido**. O sistema traz fornecedor e saldo pendente. Informe o que chegou, depósito e, quando aplicáveis, lote/endereço. Remova linhas que ainda não chegaram. Para dividir um material entre lotes, adicione outra linha e escolha o mesmo item do pedido.
3. Use **Conferir entrada** e depois confirme. A entrada e o vínculo com a compra são gravados juntos. O pedido mostra recebido líquido e o que falta. Se o fornecedor entregar mais que o pendente, a tentativa inteira é bloqueada. Pedido aprovado não permite aumentar a quantidade; faça outra compra para o adicional.
4. A próxima entrega repete o recebimento a partir do pedido. Quando tudo chegar, a situação muda para **Recebido**. Para fechar uma sobra que não será entregue, use **Cancelar saldo restante** e informe motivo; entradas confirmadas permanecem no estoque.
5. Para corrigir entrada confirmada, use o estorno normal do Estoque. O pedido desconta esse estorno do recebido líquido. Se estiver ativo, o saldo volta a ficar pendente; se estiver cancelado, continua cancelado.

Pedidos novos permitem edição somente antes da aprovação. Para pedidos anteriores ao fluxo, mantém-se a regra aceita: antes de receber, fornecedor/composição podem mudar; após histórico de recebimento, fornecedor/material/unidade/linhas ficam preservados e quantidades/preços podem mudar sem ficar abaixo do recebido líquido. O preço de cada recebimento mantém seu valor histórico. **Total comercial** não representa custo fiscal, dívida ou total a pagar.

O preenchimento usa a recuperação local existente. Se a confirmação ficar incerta, use **Conferir resultado**, mantendo a mesma chave. Não inicie outra entrada para a mesma entrega até conferir. A cópia local não substitui o registro confirmado.

Leiaute de 24/11: dados do pedido ficam à esquerda e resumo à direita, com total atualizado e botão Salvar pedido. No celular, resumo vem depois dos itens. Subtotais são arredondados por item para centavos e depois somados; corrigir campos inválidos para conferir o total. O servidor revalida os valores ao salvar. Sem JavaScript, o total é mostrado após salvar. Cancelamento de saldo e resultado incerto mantêm suas confirmações próprias.

Recebimento adequado ao mesmo padrão em 24/11: dados/itens à esquerda e resumo à direita, abaixo no celular. Resumo mostra linhas, materiais distintos e quantidades por unidade, sem misturar kg/unidades/litros. Pedido vinculado aparece no topo e cada item mostra seu saldo pendente. Para dividir a entrega do mesmo item, use **Dividir item entre lotes/endereços**; para material fora do pedido, faça uma entrada avulsa separada. Documento de origem continua opcional. **Conferir entrada** revisa; somente **Confirmar recebimento** grava, e **Voltar aos itens** permite corrigir preservando a chave. Conferir duas parcelas da mesma linha acima do pendente: a prévia deve alertar e o servidor rejeitar o excesso. Conferir materiais em unidades diferentes: cada unidade deve manter seu total próprio. Essa conferência não aprova qualidade nem simula capacidade do depósito.

Detalhes do recebimento mostram recebido/estornado/líquido e histórico real. O cartão **Pedido de origem** apresenta o saldo atual da compra, considerando todas as suas entradas e estornos, agrupado por unidade. Se o saldo foi cancelado, exibir a situação e a quantidade cancelada; zero pendente não deve ser descrito como atendimento integral nesse caso. Consulta do recebimento continua disponível com permissão de Estoque, mas vínculo/saldo comercial exigem também consulta de Compras. Estorno permanece por item, na operação de Estoque existente.

## Roteiro de aceite

Em dados de validação, criar pedido de 10 unidades a R$ 2,50; conferir total R$ 25,00 e estoque inalterado; enviar e aprovar. Receber 6: estoque aumenta 6, recebido líquido 6 e pendente 4. Tentar receber 5: bloquear e preservar chave/campos, sem entrada. Receber 4: pedido Recebido. Estornar 1: pedido ativo volta a pendente 1. Cancelar essa sobra: não modificar físico; repetir consulta e verificar origem nos dois sentidos.

Conferir também divisão entre lotes, fornecedor/material pesquisáveis no combo, bloqueio de edição do aprovado, compatibilidade dos pedidos anteriores, tentativa em outra unidade, usuário somente consulta, falta de permissão de recebimento e retomada de rascunho após recarregar. Verificar desktop e celular sem campos cortados. Nenhum aceite é inferido desses testes técnicos.

Permissões: `compras.consultar`, `compras.gerir`, `compras.aprovar`, `compras.receber`; entrada também exige `estoque.movimentar` e consulta de estoque para a tela. Configurar por unidade na gestão de contas. O bootstrap só habilita o administrador local conhecido.

Regras completas e limites: [Compras](../dominio/compras.md). Escopo, evidências e [pendências para fechamento](../planejamento/erp-103-compras.md#pendências-de-compras--levantamento-de-27112026): [ERP-103](../planejamento/erp-103-compras.md). Requisições, cotações e aprovação simples já integram a entrega aceita. Divisão/consolidação, envio ao fornecedor e despesas comerciais continuam posteriores; alçadas adicionais são opcionais. Tributos e contas a pagar dependem dos módulos proprietários.
