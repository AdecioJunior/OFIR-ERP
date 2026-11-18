# Manual operacional do OFIR — cadastros, estoque e produção

**Público:** equipe de cadastros, almoxarifado, operadores e responsáveis pela conferência.<br/>
**Referência desta edição:** funcionalidades locais de estoque, cadastros ampliados e primeira execução interna da Sprint 04, em 16/11/2026.<br/>
**Situação:** uso para orientação, treinamento e validação humana; este manual não representa liberação automática de produção.

## Como usar este manual

Quem está começando deve ler primeiro os conceitos de saldo e posição de estoque. Para executar uma tarefa, consulte o procedimento correspondente e confira o resultado esperado antes de passar à próxima ação.

Os exemplos são de treinamento. Use produtos e posições identificados como DEMO, separados dos dados reais. Os números só podem ser comparados diretamente quando a posição inicial e as demais operações forem as mesmas do exemplo.

Salvo nos exemplos que demonstram interdição, os cálculos das operações pressupõem lote liberado e dentro da validade informada, além de cadastros ativos.

### Consulta rápida

| Preciso… | Onde consultar |
| --- | --- |
| Entender físico, reservado, bloqueado e disponível | [Ler os saldos](#ler-os-saldos-e-o-extrato) |
| Registrar material que entrou | [Registrar uma entrada](#registrar-uma-entrada) |
| Registrar retirada de material livre | [Registrar uma saída livre](#registrar-uma-saída-livre) |
| Separar disponibilidade para uma necessidade | [Criar uma reserva](#criar-uma-reserva) |
| Retirar material de uma reserva | [Consumir uma reserva](#consumir-uma-reserva) |
| Desfazer um compromisso ainda não consumido | [Liberar uma reserva](#liberar-uma-reserva) |
| Desfazer total ou parcialmente os efeitos de uma movimentação | [Detalhes e estornos](#conferir-detalhes-e-estornar-uma-movimentação) |
| Comparar os números de ponta a ponta | [Exercício completo](#exercício-completo-com-conferência-dos-números) |
| Investigar diferença ou mensagem de erro | [Conferência](#como-conferir-o-estoque) e [tratamento de problemas](#mensagens-e-situações-do-dia-a-dia) |
| Enviar material a outra unidade e conferir a chegada | [Transferências entre unidades](#transferir-entre-unidades) |
| Cadastrar fabricação, validade e origem ou bloquear um lote | [Lotes e qualidade](#cadastrar-e-controlar-um-lote) |
| Planejar e executar uma fabricação | [Produção com ordem e roteiro](#produzir-com-ordem-e-roteiro) |

## O que o OFIR ajuda a controlar

O controle de estoque precisa responder a quatro perguntas: **o que temos, onde está, quanto pode ser usado e por que a quantidade mudou**.

Sem essa separação, é comum prometer um material já reservado, retirar de um lote diferente, repetir um lançamento após uma falha de conexão ou corrigir um número sem deixar claro o que aconteceu. O OFIR organiza essas informações por posição de estoque e preserva o histórico das movimentações.

| Dificuldade da operação | Como o processo ajuda |
| --- | --- |
| “O sistema diz que há material, mas ele já está comprometido.” | O saldo disponível desconta reservas e bloqueios. |
| “Temos o produto, mas em qual depósito ou lote?” | Cada posição distingue depósito, produto, lote e endereço. |
| “Por que o saldo mudou?” | O extrato identifica entradas, saídas e estornos; Detalhes mostra o motivo e os vínculos. |
| “Precisamos desfazer os efeitos de uma movimentação.” | O estorno desfaz total ou parcialmente seus efeitos e mantém o registro original para conferência, independentemente do motivo. |
| “Não sei se o envio foi confirmado e tenho medo de duplicar.” | O reenvio da mesma operação recupera o resultado já confirmado, quando existir. |

**O físico exibido é o saldo físico registrado no sistema.** Ele não substitui a contagem da mercadoria no local. O registro precisa acompanhar os fatos da operação; divergências exigem conferência.

## Acesso e contexto de trabalho

Entre com sua conta individual. Se for o primeiro acesso, troque a senha inicial quando solicitado. Com uma única unidade autorizada, o sistema abre o Início; com várias, escolha em qual deseja trabalhar.

Antes de cadastrar ou lançar, confira no cabeçalho a **empresa** e a **unidade**. Matriz e filiais são estabelecimentos da mesma empresa, mas o acesso a cada uma é explícito. Use **Trocar unidade** para mudar de contexto.

Abas diferentes podem estar em unidades diferentes. Confira o cabeçalho da aba em que vai confirmar a ação, mesmo que tenha acabado de usar outra aba.

O menu depende das suas permissões. Se uma área ou ação não estiver disponível, procure o responsável pelos acessos; a conta administrativa não deve ser compartilhada.

## Preparar os cadastros básicos

O cadastro identifica o material e os locais. **Cadastrar um produto não cria saldo.** A quantidade passa a existir na posição quando uma entrada válida é confirmada.

Todos os cadastros abrem em **consulta**. Use o botão **Novo/Nova** para incluir e **Editar** na linha para manter um registro. Salvar retorna à consulta; **Cancelar e voltar à consulta** encerra o formulário. Abrir a consulta não inicia uma inclusão.

### Ordem recomendada

| Cadastro | Conceito e finalidade | O que conferir |
| --- | --- | --- |
| Empresa, matriz e filiais | Define a organização em que a equipe trabalha. A manutenção fica com o responsável autorizado. | Empresa correta, códigos e nomes combinados e unidade selecionada. |
| Unidade de medida | Define como a quantidade do produto será registrada, por exemplo UN ou KG. | Código, significado e padrão de uso pela equipe. |
| Produto | Identifica o material e sua unidade base; pode exigir controle de lote. | Produto já existente, unidade base e necessidade de controlar lote. |
| Depósito | Representa o local de estoque de uma unidade; pode exigir endereçamento. | Filial correta e necessidade de identificar posições internas. |
| Lote, quando controlado | Distingue grupos de material do mesmo produto. | Produto ao qual o lote pertence e código do lote. |
| Endereço, quando controlado | Identifica uma posição dentro do depósito. | Depósito e unidade aos quais pertence. |

Produtos, unidades de medida e lotes são compartilhados pela empresa. Depósitos e endereços pertencem à unidade. Uma alteração em cadastro compartilhado pode ser percebida por outras filiais.

Escolha com cuidado a unidade base, o controle de lote e o controle de endereço na criação. Esses vínculos e opções estruturais ficam preservados depois de criados; a tela permite manutenção de código, nome e situação conforme o cadastro, mas não uma troca livre de sua estrutura.

Quando não há controle de lote, o sistema cria o lote **SEM-LOTE**. Quando não há endereçamento, cria o endereço padrão do depósito. Esses registros são usados para manter uma posição identificável e não devem ser confundidos com informações faltantes. São protegidos de edição/inativação individual.

### Como conferir o cadastro

Depois de salvar, localize o registro na consulta. Confira código, nome, vínculo e situação. Antes de criar outro item por não encontrar o primeiro, verifique o tipo de cadastro e a unidade selecionada.

Cadastros utilizados são inativados, preservando os registros anteriores. Uma inativação não apaga o histórico nem inativa silenciosamente todos os cadastros ligados a ele. Se um vínculo estiver incorreto ou uma opção estrutural tiver sido definida errada, encaminhe ao responsável antes de criar substitutos e continuar os lançamentos.

## Configurar empresa, matriz e filiais

O OFIR atende **uma empresa nesta instalação**, com uma matriz e suas filiais. A identificação inicial é **Matriz**, para configuração. Empresa é a organização inteira; matriz e filiais são suas unidades de trabalho. Uma nova filial não é outra empresa.

1. Na matriz, abra **Administração → Empresa e filiais**. A abertura apresenta a identificação da empresa e a consulta das unidades.
2. Use **Configurar empresa** para informar código e nome da sua organização. Isso configura a empresa existente.
3. Na linha da matriz, use **Editar** para definir o nome da unidade principal. O nome da empresa pode ser diferente do nome desse local.
4. Use **Nova filial** para incluir outra unidade da mesma empresa. Confira código, nome e as opções de acesso inicial; o sistema não concede acesso por herança da matriz.
5. Para preparar o estoque dessa filial, entre nela por **Trocar unidade**, com acesso de manutenção cadastral autorizado.

### Vincular o depósito à unidade correta

Em **Cadastros → Depósitos**, a consulta mostra a unidade proprietária. Ao clicar em **Novo depósito**, o formulário exibe **Unidade do depósito**: é a matriz ou filial em que você está trabalhando. Esse vínculo é obrigatório e fica preservado após salvar. Para criar em outra filial, volte e troque a unidade antes de incluir.

Exemplo: depósito **Recebimento** cadastrado na Filial Norte pertence à Filial Norte. Não basta colocar “Norte” no nome de um depósito criado na matriz: o vínculo real seria com a matriz. Confira a unidade exibida, além do nome do depósito.

Na transferência, escolha primeiro a unidade de destino e depois um depósito dela. O sistema valida essa combinação na tela, na aplicação e no banco. Um depósito da Filial Sul não pode receber uma transferência cujo destino foi informado como Filial Norte. Cadastrar a filial não cria depósito automaticamente; quando não há depósito ativo, a seleção informa essa pendência.

## Classificar os produtos

O **Tipo do produto** descreve a finalidade principal do item na empresa. Ele ajuda a distinguir o que será transformado, o que ainda está em fabricação, o que está concluído e o que serve de apoio à operação.

| Tipo | Conceito e exemplo |
| --- | --- |
| Matéria-prima | Material transformado ou incorporado na fabricação, como chapa de aço ou resina. |
| Produto intermediário / semielaborado | Item que ainda seguirá para outra etapa, como peça cortada antes da montagem. |
| Produto acabado | Item concluído conforme o processo da empresa, como conjunto pronto para entrega. |
| Material de consumo | Material de apoio consumido na operação, como produto de limpeza ou lubrificante de manutenção. |
| Embalagem | Item para acondicionar ou proteger, como caixa ou filme. |
| Mercadoria para revenda | Item comprado para revender sem transformação pela empresa. |
| Outros | Finalidade conhecida que não se enquadra nas opções anteriores. |

1. Abra **Cadastros → Produtos** e localize o item antes de criar outro cadastro.
2. Na inclusão ou edição, escolha **Tipo do produto** conforme seu uso principal. A ajuda **“?”** explica os conceitos e exemplos.
3. Confira unidade base e controle de lote separadamente; classificar como matéria-prima não ativa controle de lote automaticamente.
4. Salve e confira o tipo na linha do registro. Use o filtro da consulta para separar os tipos ou localizar **Não informado**.

Os produtos anteriores ficam como **Não informado** até serem conferidos. Isso significa classificação pendente; é diferente de escolher Outros. O campo permanece opcional nesta etapa para permitir cadastro preliminar sem inventar uma finalidade.

Uma correção de tipo não gera entrada/saída, não recalcula saldo e não reescreve movimentos. O tipo também não substitui NCM, classificação fiscal ou grupo/família. Ele não autoriza nem impede sozinho comprar, vender ou consumir: um produto acabado pode ser componente de outro processo. As regras produtivas serão definidas nos processos próprios.

## Cadastrar parceiros e identificar a origem

O fabricante é quem produziu o material. O fornecedor é quem o forneceu na entrada registrada. Uma distribuidora pode vender um material fabricado por outra empresa; por isso esses vínculos ficam separados. Essa distinção ajuda a investigar avarias, reclamações e a origem do material.

1. Abra **Cadastros → Parceiros** e consulte antes de incluir para evitar duplicidade.
2. Clique em **Novo parceiro**, informe código e escolha **Pessoa física** ou **Pessoa jurídica**. Para PF, informe nome completo; para PJ, razão social e, se conhecido, nome fantasia.
3. Marque **Fornecedor**, **Fabricante** ou ambos, conforme a atuação real, e salve. Esses papéis não criam conta de acesso.
4. No lote, selecione quem fabricou. Na entrada, selecione quem forneceu e informe a referência do documento quando conhecida.

CPF/CNPJ é opcional no cadastro preliminar. Quando necessário e conhecido, informe no campo próprio, com ou sem pontuação. CNPJ aceita letras nas 12 primeiras posições. O sistema confere o formato e os dígitos verificadores; isso não comprova identidade ou regularidade fiscal. Confira o documento com a fonte fornecida pelo parceiro. Não é feita consulta externa automática.

Documento repetido na mesma empresa é impedido, inclusive se o parceiro anterior estiver inativo. Consulte o cadastro existente; não crie outra pessoa para contornar a mensagem. O mesmo parceiro pode ser fornecedor e fabricante. Cadastros antigos ficam como **Não informado** até a conferência, sem alterar os vínculos das entradas. CPF/CNPJ integral fica na manutenção do cadastro e não aparece nos seletores de estoque nem no histórico de movimentos.

Exemplo: lote fabricado por Indústria A, adquirido em duas entregas das distribuidoras B e C. O lote mantém A; cada entrada registra B ou C. Confira a etiqueta do fabricante e o documento da entrega, depois abra **Detalhes** da entrada para comparar.

Fabricante e origem desconhecidos podem ficar vazios; não invente parceiros. Texto de fabricante antigo aparece como referência legada e exige conferência antes do vínculo manual. Depois de vinculado e movimentado, o fabricante não pode ser trocado pelo formulário comum. Inativar um parceiro impede novas associações e conserva o histórico; papéis já utilizados não podem ser retirados. Não informe CPF em motivo, observações ou outros textos livres; utilize apenas o campo próprio quando necessário.

## Cadastrar e controlar um lote

### Identificação, datas e origem

O lote identifica um grupo de material do mesmo produto. Ele ajuda a conferir de onde o material veio, qual identificação consta na etiqueta e até quando pode ser usado, quando houver validade informada. O mesmo lote pode existir em depósitos e unidades diferentes da empresa.

1. Abra **Cadastros → Lotes**. A abertura é uma consulta, com filtros de identificação, produto e qualidade/validade.
2. Clique em **Novo lote** e escolha um produto que tenha controle de lote habilitado.
3. Informe o **Número interno do lote** e uma descrição que ajude a equipe a reconhecê-lo.
4. Quando conhecidos, registre fabricação, validade e lote do fabricante, e selecione o fabricante cadastrado em Parceiros, conforme etiqueta ou documentação. O fabricante pode ser diferente do fornecedor que vendeu o material. Observações complementam a conferência, sem dados pessoais desnecessários.
5. Confira e salve. A criação inicia o lote **Liberado**, mas não cria quantidade em estoque. A entrada de material continua sendo um lançamento próprio.

O número interno aceita até 20 caracteres e é único por produto na empresa. O lote do fabricante aceita até 80 caracteres e pode ser diferente do número interno. A descrição aceita até 120 caracteres, e as observações até 1000. O fabricante é selecionado no cadastro de parceiros. Use os botões **“?”** para consultar conceitos e exemplos sem perder o formulário.

Datas são opcionais nesta versão: não invente um prazo quando ele for desconhecido. Ausência de validade não comprova prazo ilimitado; a equipe precisa conferir o requisito do produto. Quando ambas existirem, a validade não pode ser anterior à fabricação. O lote é considerado válido até o fim da data informada, usando a data de Brasília.

Para corrigir um lote, localize-o e use **Editar**. O produto permanece vinculado. Corrigir datas de um lote existente exige também permissão de qualidade, pois pode modificar sua autorização de uso. Produtos sem controle continuam utilizando SEM-LOTE automático, protegido de edição individual.

### Autorizar ou impedir o uso

Na linha, abra **Qualidade e histórico**. Confira produto, lote e validade antes da decisão. A alteração vale para **todo o lote na empresa**, inclusive material em outras unidades; não use essa ação para indicar apenas uma parcela avariada de uma transferência.

| Situação | Conceito | Resultado esperado |
| --- | --- | --- |
| Liberado | Material autorizado para uso, conforme a decisão registrada. | Saída, reserva, consumo e expedição podem ocorrer se estiver na validade, ativo e com quantidade disponível. |
| Em quarentena | Material aguardando avaliação. | Uso impedido; físico e histórico permanecem visíveis. |
| Bloqueado | Uso suspenso por uma decisão operacional. | Uso impedido em todas as unidades para aquele lote. |
| Reprovado | Material considerado inadequado para uso. | Uso impedido; não há descarte ou baixa automática. |

Quem possui a permissão **Alterar a qualidade dos lotes da empresa** escolhe a nova situação, informa o motivo e confirma. O histórico registra anterior, novo estado, data/hora UTC e motivo. Reenviar a mesma confirmação não duplica a mudança. Em confirmação pendente, conserve a mesma operação; não reabra outra inclusão para repetir a decisão.

### Conferir os efeitos

Exemplo: lote liberado e na validade, físico 100, reservado 20 e bloqueado por parcela 10. Há 70 disponíveis para uso. Interditar o lote faz o disponível para uso cair para zero, mantendo físico 100, reservado 20 e bloqueado por parcela 10. Reservas antigas continuam identificadas e podem ser liberadas, mas não consumidas enquanto o lote estiver impedido.

Voltar a **Liberado** não estende uma validade vencida nem remove aquelas 10 bloqueadas por parcela. Entrada, chegada física e estorno continuam representando a mercadoria mesmo quando o lote está impedido, sem torná-la disponível indevidamente.

Confira qualidade/validade junto à posição de estoque e os eventos em Qualidade e histórico. Uma inativação cadastral e uma reprovação de qualidade têm finalidades diferentes: inativar retira o cadastro do uso novo; a qualidade registra a decisão sobre o material. Esta versão não cria inspeção de laboratório, FEFO automático, documento fiscal ou genealogia de produção a partir dos textos de origem. Fornecedores são identificados no cadastro de parceiros e vinculados às entradas.

## Ler os saldos e o extrato

Abra **Estoque → Saldos e movimentações**. A tela começa em consulta: filtros, posições de estoque e extrato. O botão **Nova movimentação** abre a inclusão para quem tem autorização.

### O que é uma posição de estoque

Uma posição combina empresa/unidade, depósito, produto, lote e endereço. O saldo pertence a essa combinação, não apenas ao nome do produto.

Por exemplo: 10 peças no depósito A e 8 no depósito B são duas posições. Uma saída de 12 peças do depósito A não pode usar automaticamente as 8 do depósito B. O mesmo cuidado vale para lotes e endereços diferentes.

Antes de comparar quantidades ou investigar uma falta, confirme que está olhando **a mesma posição e a mesma unidade de medida**. Não some KG com UN nem trate o saldo de outra filial como disponível no local da retirada.

### O significado de cada saldo

| Coluna | O que significa | Como interpretar |
| --- | --- | --- |
| **Físico** | Quantidade registrada na posição após entradas, saídas e correções. | É o total registrado, incluindo partes reservadas ou bloqueadas. |
| **Reservado** | Parte do físico comprometida por reservas ainda pendentes. | Continua no estoque, mas não pode ser retirada como material livre. |
| **Bloqueado** | Parte do físico segregada e indisponível para uso. | Não deve ser usada em saída livre ou nova reserva. Nas transferências, inclui avarias acolhidas e retornos recebidos que aguardam avaliação/liberação. |
| **Disponível para uso** | Parte livre do físico quando o lote está liberado e dentro da validade informada. | É zero se o lote estiver vencido, em quarentena, bloqueado ou reprovado, mesmo que exista quantidade livre. |

**Quantidade livre = Físico − Reservado − Bloqueado por parcela.** Quando o lote está liberado e dentro da validade, essa quantidade é o disponível para uso. Se o lote estiver impedido pela qualidade ou vencido, o disponível para uso é zero; os demais saldos continuam visíveis.

Exemplo conceitual com lote apto: físico de 100, reservado de 25 e bloqueado de 5 representam **70 disponíveis**. Não são 130 peças: reservado e bloqueado já fazem parte das 100 do físico. Se o lote inteiro for interditado, o disponível para uso passa a zero sem somar novamente as 100 peças à coluna Bloqueado. Essa coluna representa a segregação por parcela, como avarias de transferência.

Um saldo físico positivo não garante disponibilidade. Físico de 20 e reservado de 20 significam disponível zero.

### O que o extrato mostra

O extrato explica as alterações do físico. Ele apresenta data/hora, operação, posição, quantidade, unidade, motivo e ações de consulta/estorno. Os registros mais recentes aparecem primeiro.

A quantidade da linha é positiva; quem determina o sentido é a operação:

| Operação exibida | Efeito no físico |
| --- | --- |
| Entrada | Aumenta. |
| Saída | Diminui. |
| Estorno · Entrada | Aumenta para compensar uma saída anterior. |
| Estorno · Saída | Diminui para compensar uma entrada anterior. |

Criar ou liberar uma reserva não altera o físico, portanto essas ações não aparecem como entradas ou saídas no extrato. Confira seus efeitos em **Minhas reservas** e nas colunas reservado/disponível. O consumo de reserva gera saída e aparece no extrato.

As telas identificam os horários como **UTC**. Use o mesmo padrão ao comparar registros; não presuma que o horário exibido já é o horário local.

### Consultar e conferir uma posição

1. Confira empresa e unidade no cabeçalho.
2. Selecione depósito e/ou produto nos filtros e clique em **Consultar**.
3. Localize a linha com o lote e o endereço corretos.
4. Confira a unidade de medida e leia físico, reservado, bloqueado e disponível em conjunto.
5. Use o extrato e **Detalhes** para entender alterações recentes. Depósito e produto filtram posições e extrato. O filtro Fornecedor consulta apenas as entradas; não atribui o saldo atual a um fornecedor, pois um mesmo lote pode ter várias origens.
6. Percorra as páginas quando necessário. Saldos e extrato têm paginações próprias; a primeira página do extrato não contém necessariamente todo o histórico.

“Nenhuma posição encontrada” não comprova que o material acabou. Pode ser uma posição ainda sem lançamentos, filtro incompatível ou unidade diferente. Uma posição que chegou a zero pode continuar na consulta para preservar o histórico.

## Escolher a ação correta

| Situação | Ação | Efeito esperado |
| --- | --- | --- |
| Material entrou na posição e a quantidade foi conferida. | Entrada | Aumenta físico e disponível. |
| Material livre saiu da posição. | Saída | Diminui físico e disponível, sem usar reservas. |
| É necessário comprometer quantidade para um uso futuro. | Nova reserva | Aumenta reservado e diminui disponível; físico não muda. |
| Material de uma reserva foi efetivamente retirado. | Consumir, na reserva | Diminui físico e reservado; disponível não muda só por esse consumo. |
| Parte da necessidade reservada deixou de existir, antes do consumo. | Liberar, na reserva | Diminui reservado e aumenta disponível; físico não muda. |
| É necessário desfazer total ou parcialmente os efeitos de um movimento confirmado, independentemente do motivo. | Estornar o movimento original | Desfaz os efeitos da parcela informada com uma compensação vinculada à origem, mantendo o histórico. |

Cada lançamento representa um fato, um desfazimento ou uma correção autorizada. Não use uma entrada fictícia para contornar falta de disponibilidade. Para enviar material entre filiais, use **Transferências entre unidades**: saídas/entradas manuais isoladas não mantêm seu controle de trânsito e recebimento.

## Registrar uma entrada

### Finalidade

Registrar o aumento da quantidade física de uma posição. Isso evita que a mercadoria exista no local, mas não possa ser localizada ou utilizada pelo controle do sistema.

Antes de começar, confirme o fato que justifica a entrada, a quantidade conferida e a posição. Nesta versão, o lançamento de estoque não cria compra, nota fiscal ou recebimento logístico entre unidades automaticamente.

### Como fazer

1. Na consulta de estoque, clique em **Nova movimentação**.
2. Selecione **Entrada** em Operação.
3. Informe a quantidade na unidade base do produto.
4. Selecione produto, lote quando exigido, depósito e endereço quando exigido.
5. Quando conhecida, informe a origem: fornecedor e referência do documento da entrega. Ambos são opcionais; entradas internas podem não ter fornecedor. A referência aceita até 120 caracteres e não emite documento fiscal.
6. Preencha o motivo de forma que outra pessoa consiga entender o fato registrado, sem dados pessoais desnecessários.
7. Revise e clique em **Confirmar movimentação**.

A quantidade deve ser positiva, com até seis casas decimais. Não há conversão automática: se o produto está em UN, não informe “1” pensando em uma caixa com várias unidades. Confirme quantas unidades base foram recebidas.

### Resultado esperado e conferência

O sistema retorna à consulta com confirmação, preservando os filtros de origem. O extrato ganha uma entrada e o físico da posição aumenta pela quantidade informada. Reservado e bloqueado não mudam; o disponível aumenta pelo mesmo valor.

Exemplo independente: físico 20, reservado zero e disponível 20. Entrada de 5 resulta em físico 25 e disponível 25.

Confira no extrato tipo, quantidade, unidade e posição; abra **Detalhes** para conferir fornecedor e documento com a entrega física. A origem confirmada fica preservada; estornos não a apagam. Não registre outra entrada apenas porque o filtro atual não mostra a linha recém-incluída.

## Registrar uma saída livre

### Finalidade

Registrar uma retirada física usando material ainda disponível, sem consumir a quantidade comprometida em reservas de outras necessidades.

Use esta ação para material livre. Se a retirada pertence a uma reserva, siga [Consumir uma reserva](#consumir-uma-reserva); não registre também uma saída manual para o mesmo fato.

### Como fazer

1. Confira a posição e a disponibilidade na consulta.
2. Clique em **Nova movimentação** e selecione **Saída**.
3. Informe quantidade, produto, lote, depósito, endereço e motivo.
4. Confira se a posição corresponde à retirada e confirme.

### Resultado esperado e conferência

O extrato ganha uma saída; físico e disponível diminuem pela quantidade informada. O reservado permanece igual.

Exemplo independente: físico 20, reservado 8, bloqueado zero e disponível 12. Uma saída livre de 4 resulta em físico 16, reservado 8 e disponível 8.

Tentar sair 13 nessa condição inicial é rejeitado, embora o físico seja 20. As 8 reservadas continuam protegidas. A conferência de disponibilidade feita antes do preenchimento é uma referência: outro operador pode utilizar material enquanto você preenche; o sistema valida novamente ao confirmar.

## Criar uma reserva

### Conceito e necessidade atendida

Reserva é um compromisso sobre uma quantidade existente. Ela ajuda a evitar que um material necessário a um trabalho seja utilizado por outra retirada livre antes do uso previsto. **Reservar não significa que a mercadoria saiu do depósito.**

O fluxo atual é de reserva manual. O usuário autenticado é o titular, e a referência identifica a necessidade de trabalho, por exemplo `REQ-INTERNA-015`. Digitar uma referência não cria nem vincula automaticamente uma ordem de produção.

### Como fazer

1. Abra **Estoque → Minhas reservas**.
2. Clique em **Nova reserva**.
3. Preencha referência operacional, produto/posição, quantidade e motivo.
4. Confira a unidade base e confirme.

### Resultado esperado e conferência

A reserva aparece na sua consulta. O físico fica igual, o reservado aumenta e o disponível diminui.

Exemplo independente: físico 20 e disponível 20. Reservar 8 resulta em físico 20, reservado 8 e disponível 12.

Confira referência, produto, depósito, lote, endereço e quantidade. A coluna **Restante** mostra o compromisso ainda pendente daquela reserva. Ela é diferente do **Disponível** da posição: restante é o que você ainda pode consumir/liberar; disponível é o que está livre para outras necessidades.

A tela apresenta suas próprias reservas na unidade. Duas reservas com a mesma referência não são automaticamente a mesma operação. Antes de abrir uma segunda inclusão, confira se a necessidade já foi registrada.

## Consumir uma reserva

### Conceito e necessidade atendida

Consumo é a retirada efetiva da quantidade que estava comprometida. O vínculo com a reserva demonstra qual necessidade foi atendida e evita descontar a mesma retirada duas vezes.

Consumir exige autorização para operar reservas e movimentar estoque. Nesta versão, você só consome reservas do seu próprio usuário.

### Como fazer

1. Em **Minhas reservas**, localize a referência e confira a posição e o restante.
2. Na linha, clique em **Consumir**.
3. Informe a quantidade efetivamente retirada e o motivo.
4. Revise e confirme.

### Resultado esperado e conferência

Físico e reservado diminuem juntos. O disponível não muda apenas pelo consumo, porque a quantidade já estava excluída do uso livre desde a criação da reserva.

Exemplo independente: físico 20, reservado 8 e disponível 12. Consumir 3 resulta em físico 17, reservado 5 e disponível 12. O restante daquela reserva cai de 8 para 5, e o extrato ganha uma saída vinculada à reserva.

Confira os números nas duas consultas: **Minhas reservas** explica o compromisso; **Saldos e movimentações** mostra o efeito físico. **Não registre outra saída manual para a mesma retirada.**

## Liberar uma reserva

### Conceito e necessidade atendida

Liberação desfaz um compromisso que ainda não foi consumido. É útil quando a necessidade diminui ou deixa de existir, permitindo atender outros usos com a quantidade que ficou livre.

Liberar não registra retorno físico de mercadoria. Se o material já foi consumido, não há como devolvê-lo ao saldo apenas liberando a reserva; para desfazer os efeitos do consumo, use o tratamento de estorno correspondente.

### Como fazer

1. Em **Minhas reservas**, localize a linha e confira o restante.
2. Clique em **Liberar**.
3. Informe a parte que não precisa mais ficar comprometida e o motivo.
4. Revise e confirme.

### Resultado esperado e conferência

O físico fica igual, o reservado diminui e o disponível aumenta.

Exemplo independente: físico 17, reservado 5 e disponível 12. Liberar 2 resulta em físico 17, reservado 3 e disponível 14.

Na reserva, **Liberada** aumenta e **Restante** diminui. Não é possível liberar mais do que o remanescente nem liberar a reserva de outro titular. Quando não há restante, não há quantidade pendente para consumir/liberar.

## Conferir detalhes e estornar uma movimentação

### O conceito de estorno

**Estorno é o desfazimento total ou parcial dos efeitos de uma movimentação, independentemente do motivo.** O movimento original pode ter sido válido e corretamente registrado. Para manter a rastreabilidade, ele é preservado e recebe um movimento compensatório vinculado à origem, com a quantidade estornada e o motivo.

O saldo é revertido na medida dos efeitos desfeitos. Essa reversão é consequência do estorno; ela não significa, por si só, que o saldo anterior estava incorreto. Por exemplo, uma saída de 10 corretamente registrada pode ter seus efeitos desfeitos em 4: o físico aumenta em 4 e permanecem os efeitos líquidos de uma saída de 6.

O processo atende à necessidade de desfazer uma operação mantendo sua história. Um cadastro pode oferecer **Editar**, mas uma movimentação confirmada não é alterada diretamente para desfazer seus efeitos. O motivo explica a decisão de estornar; não precisa indicar um erro no lançamento.

O estorno não prova devolução física, não transporta material para outro depósito e não substitui o fluxo logístico. Antes de confirmar, confira o contexto operacional, a movimentação de origem e a quantidade cujos efeitos devem ser desfeitos. Movimentos vinculados a transferências não oferecem estorno isolado: use os procedimentos da transferência para preservar trânsito e custódia.

### Como fazer

1. Na linha do extrato, clique em **Detalhes** e confira operação, quantidade, posição, motivo e estornos já vinculados.
2. Se houver autorização e quantidade remanescente, use **Estornar** na linha ou nos detalhes.
3. Confira a **quantidade ainda estornável**; informe a parcela cujos efeitos deseja desfazer e o motivo.
4. Revise e clique em **Confirmar estorno**.
5. Nos detalhes, confira **Já estornado** e **Estornos vinculados**. No estoque, confira a posição atingida.

É possível estornar parcelas. Movimento original de 10 com 4 já estornados deixa 6 estornáveis. Um pedido de 7 é rejeitado, mesmo que exista saldo físico suficiente.

### O efeito depende da origem

| Movimento de origem | Compensação registrada | O que esperar |
| --- | --- | --- |
| Entrada | Estorno · Saída | Físico e disponível diminuem. É necessário ter disponibilidade para retirar a parcela, sem invadir reservas/bloqueios. |
| Saída livre | Estorno · Entrada | Físico e disponível aumentam. |
| Consumo de reserva | Estorno · Entrada vinculado à reserva original | Físico e reservado aumentam juntos. A quantidade retorna ao compromisso do titular original; não fica livre automaticamente. |

**Caso importante:** físico 17, reservado 5 e disponível 12 após consumir 3 de uma reserva. Estornar 1 desse consumo resulta em físico 18, reservado 6 e disponível 12. Para deixar essa unidade livre, o titular precisa depois liberá-la na reserva.

A coluna **Consumida**, em Minhas reservas, passa a refletir o consumo líquido após os estornos. O consumo original continua no extrato, acompanhado de sua compensação.

Se a posição escolhida no lançamento estiver errada, o estorno atinge a posição original. Ele não altera produto, depósito, lote ou endereço para uma posição nova. O responsável deve avaliar a correção da origem e o novo lançamento correto conforme o fato ocorrido.

Um movimento que já é compensatório não pode ser estornado novamente nesta versão. Se uma correção também estiver errada, encaminhe ao responsável antes de fazer outros lançamentos. Criar/liberar reserva não é uma entrada/saída com botão Estornar; avalie a necessidade remanescente nas ações de reserva.

Se uma reserva foi criada por engano, libere a parte ainda pendente. Se uma quantidade foi liberada e depois voltou a ser necessária, avalie com o responsável uma nova reserva: ela depende da disponibilidade atual e não apaga a liberação anterior. Quantidade já consumida exige conferir o movimento de consumo antes de decidir a correção.

## Exercício completo com conferência dos números

Este exercício usa **uma única posição inicialmente vazia**, unidade base UN, bloqueado zero e nenhuma outra operação simultânea. Todas as etapas pertencem ao mesmo cenário; execute cada uma apenas uma vez.

Prepare um produto e um depósito identificados como DEMO. Se não houver controle de lote/endereço, utilize os padrões automáticos. Não execute o exercício numa posição real que já tenha saldo.

| Etapa | Ação | Físico | Reservado | Disponível | Conferência principal |
| --- | --- | --- | --- | --- | --- |
| A | Entrada de 20 | 20 | 0 | 20 | Há uma entrada de 20 no extrato. |
| B | Reserva manual de 8, referência DEMO-REUNIAO | 20 | 8 | 12 | O físico não mudou; a reserva tem 8 restantes. |
| C | Consumir 3 da reserva B | 17 | 5 | 12 | Há uma saída de 3 vinculada à reserva. |
| D | Estornar 1 do consumo C | 18 | 6 | 12 | O consumo original permanece; há estorno de entrada de 1. |
| E | Liberar 2 da reserva B | 18 | 4 | 14 | Não há entrada física; o compromisso diminuiu. |
| F | Saída livre de 4 | 14 | 4 | 10 | A reserva continua com 4 restantes. |
| G | Estornar 2 da saída livre F | 16 | 4 | 12 | Retorno ao físico disponível, sem aumentar reserva. |
| H | Estornar 5 da entrada A | 11 | 4 | 7 | A compensação retira só material disponível. |
| I | Liberar os 4 restantes da reserva B | 11 | 0 | 11 | A reserva fica sem pendência, sem alterar o físico. |

Ao final, a reserva original de 8 tem consumo líquido de 2 e liberação acumulada de 6: **8 − 2 − 6 = zero restante**.

O físico final pode ser reconstruído pelo extrato: **20 − 3 + 1 − 4 + 2 − 5 = 11**. Criação e liberação de reserva não entram nessa soma porque não alteraram o físico.

A fórmula do saldo também fecha: **11 físico − zero reservado − zero bloqueado = 11 disponíveis**.

## Como conferir o estoque

### Conferência antes de confirmar

Confira empresa/unidade, depósito, produto, lote, endereço, unidade de medida, quantidade e motivo. Para consumo/liberação, confirme também a reserva e seu restante. Para estorno, confirme o movimento original e o total ainda estornável.

Não use somente o nome do produto ou uma quantidade isolada para decidir. O material pode estar em outra posição ou comprometido.

### Conferência depois da confirmação

| Operação realizada | Evidência a procurar |
| --- | --- |
| Entrada ou saída livre | Linha no extrato e alteração correspondente no físico/disponível da mesma posição. |
| Criar ou liberar reserva | Alteração da reserva e de reservado/disponível, com físico igual. |
| Consumir reserva | Saída vinculada no extrato, redução do físico e redução do restante da reserva. |
| Estornar | Compensatório nos detalhes da origem, total já estornado atualizado e efeito de saldo coerente com a tabela anterior. |

Mensagens de sucesso devem ser acompanhadas pela conferência do resultado. Se outra pessoa operou no intervalo, o saldo final pode incluir outras movimentações; examine o histórico antes de concluir que houve erro.

### Reconstruir o físico pelo histórico

Para a mesma posição e um histórico completo desde seu início, some entradas e subtraia saídas, incluindo os compensatórios no sentido em que aparecem. O resultado deve corresponder ao físico registrado. Não some apenas a página atual do extrato como se fosse todo o histórico.

O saldo reservado da posição pode incluir reservas de vários titulares. **Minhas reservas** mostra apenas as suas. Se suas reservas somam menos que o reservado total, isso não prova erro nem autoriza liberar o compromisso de outro usuário. A visão de supervisão de reservas alheias ainda não está disponível; encaminhe a conferência agregada ao responsável quando necessário.

### Conferir contra a mercadoria no local

Identifique a mesma posição física, use a unidade base correta e registre a quantidade encontrada na contagem. Compare com o físico registrado, distinguindo material comprometido e segregado quando aplicável.

Se houver diferença, confira posição, unidades, lançamentos recentes, filtros e pendências de confirmação. Registre o que foi observado e encaminhe ao responsável para definir a correção. Não existe nesta versão uma tela de inventário ou um campo para editar livremente o saldo.

## Mensagens e situações do dia a dia

| Situação | O que pode explicar | Como proceder |
| --- | --- | --- |
| Há físico, mas a saída é rejeitada. | Parte está reservada/bloqueada, a posição é diferente ou outro lançamento consumiu disponibilidade. | Confira disponível e posição. Se a retirada é de uma reserva sua, use Consumir nessa reserva. |
| “Nenhuma posição encontrada.” | Filtros, unidade incorreta ou posição ainda sem lançamentos. | Revise contexto e filtros antes de criar qualquer entrada. |
| Produto, lote ou endereço não aparece/é recusado. | Vínculo incompatível, cadastro inativo ou controle obrigatório. | Confira o cadastro e seu vínculo. Não crie duplicatas para contornar a mensagem. |
| Nova movimentação, Nova reserva ou Estornar não aparece. | Falta de permissão ou, no estorno, ausência de remanescente/origem compensatória. | Confira a situação com o responsável pelo acesso e, para estorno, os detalhes da origem. |
| Reserva não aparece na sua consulta. | Outra unidade, outro titular ou necessidade ainda não registrada. | Confira contexto e sua referência; não tente operar com a conta de outra pessoa. |
| A quantidade excede o restante da reserva ou do movimento. | Consumo/liberação/estorno anterior já utilizou parte do limite. | Atualize a consulta e confira o histórico antes de ajustar a quantidade. |
| “Confirmação pendente” ou falha de comunicação após enviar. | A confirmação pode ter ocorrido, mesmo sem chegar a resposta. | Use o botão de reenvio da mesma operação, mantendo seus dados. Não abra outra inclusão para repetir o fato. Se a página foi perdida e houver dúvida, confira o extrato/reserva e procure o responsável. |
| A mesma operação já foi confirmada com outros dados. | O identificador do envio já pertence a uma confirmação diferente. | Confira o resultado existente. Não tente substituir o histórico mudando os campos do envio anterior. |
| O motivo está vazio ou a quantidade é inválida. | Falta de informação, zero/negativo ou precisão além de seis casas. | Corrija os campos no formulário e revise a unidade base. |
| Apareceu bloqueado, mas não há ação para liberar no saldo. | Nas transferências, a liberação é feita na ocorrência correspondente e exige permissão de destinação na unidade. | Abra os detalhes da transferência e procure o responsável pela avaliação; não compense com entrada fictícia. Não há manutenção genérica de bloqueios fora desse fluxo. |

A proteção contra duplicidade vale para o **reenvio da mesma operação**. Abrir uma inclusão nova cria outra operação; o sistema não pode presumir que duas entradas iguais, feitas separadamente, representam o mesmo fato.

## Início controlado da equipe nos cadastros

Para quem apenas prepara os cadastros, o administrador deve conceder **Consultar cadastros** e **Manter cadastros**, nas unidades necessárias, sem liberar estoque ou administração por conveniência. A manutenção de empresa/filiais fica com o responsável autorizado na matriz.

Antes de começar, combine o padrão de códigos/nomes, quem confere os vínculos e como tratar duplicidades. Teste o primeiro login e um cadastro com a conta de cada conjunto de permissões. Não compartilhe a conta administrativa nem a senha inicial de outra pessoa.

O ambiente atual está em **127.0.0.1:5180**, neste computador. Para acesso por outros computadores, é necessário preparar instalação/rede/HTTPS e validar os acessos; esse acesso não ocorre automaticamente por existir uma conta.

## Transferir entre unidades

### Conceito e necessidade atendida

Uma transferência mantém o material rastreável entre a saída de uma unidade e a chegada a outra. **Expedir não significa receber.** Separar as etapas evita que o destino prometa material que ainda está na estrada ou que a origem continue oferecendo uma quantidade já enviada.

Abra **Estoque → Transferências entre unidades**. A consulta mostra os envios da unidade e os materiais destinados a ela. Use **Detalhes** na linha para conferir as posições, os saldos logísticos, as ocorrências e o histórico. A situação é calculada: enquanto houver trânsito, recusa sem destinação, avaria bloqueada ou retorno pendente de avaliação, a transferência continua **Com pendências**.

Cada expedição contém um produto/lote e uma quantidade na unidade base. Para outro item ou outra saída posterior, registre outra expedição com a referência operacional adequada. Não há agrupamento automático por referência nem reserva de preparação; confirme a expedição quando o material sair fisicamente.


### Habilitar o recebimento em uma filial

Se o menu Estoque não aparecer na filial, confira as permissões dessa unidade. Estar autorizado na matriz não concede acesso automaticamente às filiais.

1. Na **Matriz**, abra **Usuários e permissões** com uma conta autorizada a administrar acessos e a organização.
2. Em **Unidade cujos acessos serão administrados**, escolha a filial e clique em **Consultar acessos**.
3. Na conta do responsável, clique em **Editar permissões**. Marque **Consultar saldos e extrato de estoque** e **Receber transferências e retornos**. Preserve os demais acessos necessários.
4. Salve, entre na filial por **Trocar unidade** e abra **Estoque → Transferências entre unidades → Detalhes**. Use a ação de recebimento e confirme o local efetivo após a conferência física.

A administração central permite configurar inclusive o acesso do próprio administrador à filial sem alterar seu vínculo na matriz. Só é possível conceder permissões que o administrador possui na matriz. A permissão de decidir a destinação de avarias/recusas/retornos é separada e deve ser concedida apenas ao responsável por essa decisão.

### Expedir na origem

1. Confira a unidade de origem no cabeçalho e a disponibilidade da posição.
2. Clique em **Nova expedição**. Informe referência, produto, lote, depósito/endereço de origem, unidade e depósito previstos de destino, quantidade e motivo. O endereço de destino é uma sugestão opcional; pode ser definido no recebimento.
3. Confira se a mercadoria efetivamente saiu e confirme.
4. Nos detalhes, confira **Expedido** e **Em trânsito ao destino**. Na origem, confira a saída e a redução de físico/disponível. O destino ainda não recebe saldo.

O destino precisa ser outra unidade ativa da mesma empresa. O expedidor pode selecionar o local de entrega sem ganhar autorização para consultar ou movimentar o estoque daquela unidade. Quantidades reservadas ou bloqueadas não podem ser expedidas como material livre.

### Receber e conferir parcelas no destino

1. Entre na unidade de destino e abra os detalhes da transferência.
2. Confira produto, lote, unidade base, previsão de entrega e quantidade efetivamente chegada.
3. Use **Receber e liberar** para a parcela conferida e apta ao uso. Confirme o **depósito de recebimento** e o **endereço de recebimento** efetivos, quantidade e motivo. O endereço é obrigatório quando o depósito controla endereçamento. O local pode ser diferente do previsto, mas deve pertencer à unidade de destino.
4. Confira a redução do trânsito e a entrada no físico/disponível do destino. Se chegou apenas parte, repita a conferência nas próximas chegadas, cada uma como uma nova operação.

Cada parcela pode ser recebida em um local diferente. Confira a **Posição efetiva** no histórico e consulte o saldo desse depósito/endereço; a previsão da expedição permanece preservada.

Não receba o total expedido se somente parte chegou. O restante permanece em trânsito. O sistema rejeita quantidade acima do pendente e não troca produto/lote durante o recebimento.

### Acolher avaria ou registrar recusa

**Receber com avaria** significa que o destino acolheu fisicamente aquela parcela, mas ela ainda não pode ser usada. A quantidade sai do trânsito e entra no físico **bloqueado** do depósito/endereço efetivamente confirmado no recebimento. A ocorrência conserva essa posição para liberação ou retorno posterior. Separe-a fisicamente conforme o procedimento da equipe e confira a ocorrência pendente nos detalhes.

**Registrar recusa** significa que a parcela não foi acolhida no depósito de estoque. Informe a quantidade, o motivo, o **local onde permanece** e a **custódia operacional** (transportador ou unidade de destino). A parcela deixa o trânsito de ida e passa a **recusa em pendência**, sem saldo disponível em nenhuma ponta. Mesmo que esteja na doca do destino, ela fica explicitamente na pendência logística até sua destinação; não conte também como estoque disponível do depósito.

Uma recusa pode atingir parte ou todo o restante em trânsito. Se o material está avariado e não foi acolhido, registre a recusa e explique a avaria no motivo; não use Receber com avaria para indicar uma chegada que não ocorreu.

### Dar destinação e conferir o retorno

O responsável com permissão de destinação opera a **linha da ocorrência**, em parcelas quando necessário:

| Ocorrência | Ação | Resultado e conferência |
| --- | --- | --- |
| Avaria acolhida | Liberar avaria após avaliação | Reduz bloqueado e aumenta disponível no destino; físico não muda. Confirmar somente após avaliação operacional. |
| Avaria acolhida | Expedir retorno da avaria | Na saída física, reduz físico/bloqueado no destino e abre trânsito de retorno; origem ainda não recebe saldo. |
| Recusa | Encaminhar para nova entrega | Na retomada da entrega, reduz a pendência daquela ocorrência e reabre trânsito ao destino. A próxima chegada exige nova conferência. |
| Recusa | Expedir retorno da recusa | Na saída para a origem, reduz a pendência e abre trânsito de retorno; não repõe saldo automaticamente. |
| Retorno recebido e bloqueado | Liberar retorno após avaliação | Na origem, reduz bloqueado e aumenta disponível somente na parcela avaliada; físico não muda. |

Para confirmar a chegada de um retorno, selecione a unidade de **origem**, abra os detalhes e use **Confirmar retorno na origem**. Confira a quantidade realmente chegada: ela sai do trânsito de retorno e entra no físico **bloqueado** da posição original. Uma nova ocorrência aguarda avaliação/liberação na origem. Assim, uma avaria não desaparece do controle apenas por ter voltado no transporte.

Não há descarte ou baixa de perda definitiva neste fluxo. Se a parcela não puder ser liberada, mantenha a pendência identificada e encaminhe ao responsável pelo procedimento; não confirme uma liberação fictícia para encerrar a transferência.

### Exemplo e como conferir as quantidades

Em uma posição de treinamento inicialmente com 100 UN livres na origem e zero no destino:

1. Expedir 100: origem físico zero, destino zero, trânsito de ida 100.
2. Receber e liberar 70: destino físico/disponível 70, trânsito 30.
3. Receber com avaria 10: destino físico 80, bloqueado 10, disponível 70; trânsito 20.
4. Recusar 20: trânsito de ida zero, recusa pendente 20; destino continua físico 80 e disponível 70. **80 no destino + 20 na pendência = 100**, sem dupla contagem.
5. Expedir retorno das 20 recusadas: recusa pendente zero, trânsito de retorno 20. Origem continua sem saldo.
6. Confirmar chegada das 20 na origem: origem físico 20 e bloqueado 20; destino físico 80 e bloqueado 10. Total físico da empresa 100, sem trânsito.
7. Após avaliação, liberar as 10 avariadas no destino e as 20 retornadas na origem: os físicos não mudam; disponíveis passam a 80 no destino e 20 na origem. Sem outras pendências, a transferência fica concluída.

Para conferir o consolidado, some **físico nos depósitos + trânsito de ida + recusa pendente + trânsito de retorno**. Bloqueado já faz parte do físico; não o some novamente. O histórico da transferência registra decisões e custódia; o extrato do estoque registra somente as etapas que mudaram o físico.

As permissões são por unidade: **Expedir transferências**, **Receber transferências e retornos** e **Decidir destinação de avarias, recusas e retornos**, além de consulta de estoque para usar as telas. Não compartilhar conta administrativa para atuar na outra ponta. Falhas de confirmação seguem a mesma regra do restante do estoque: reenviar a mesma operação com a mesma chave e dados.

## Produzir com ordem e roteiro

A produção associa uma ordem ao produto e à quantidade planejada. A composição define os insumos por unidade produzida e o roteiro organiza as fases em sequência. Essa primeira entrega interna está em validação; o [manual de produção](producao.md) detalha o procedimento e o exercício de revisão.

1. Em **Produção → Fases de produção**, cadastre o que é feito, como Corte e Montagem. Em **Postos de trabalho**, cadastre os recursos da unidade e suas fases habilitadas.
2. Em **Composição e roteiros**, escolha o produto, informe os insumos por unidade, a etapa de consumo de cada um e adicione as etapas com sequência, fase, posto e responsável. A menor sequência é inicial, a maior é final; a mesma fase pode ocupar posições diferentes em roteiros distintos. Confira e libere a versão.
3. Em **Ordens e apontamentos → Nova ordem**, selecione a versão liberada, referência, quantidade e posição de entrada do produto. A ordem preserva composição, etapas e unidades. Liberar não reserva nem movimenta estoque automaticamente.
4. O responsável autenticado inicia a fase disponível e registra suas parcelas. Uma fase de 5 UN pode ser apontada em 2 e depois 3. A próxima aguarda a conclusão integral da anterior. O histórico identifica quem executou cada apontamento.
5. Antes de executar, o gestor pode usar **Empenhar materiais** na fase: reserva quantidades e posições para a ordem sem baixar o físico. No apontamento, confira o previsto e informe o consumo real dos insumos daquela etapa. O empenho da própria etapa/posição é usado primeiro; excedente exige saldo livre. Explique diferenças no motivo. Ao concluir a fase, confirme a liberação de eventual sobra de empenho. A fase final também dá entrada no produto, sem repetir consumos anteriores. Qualquer falha desfaz a confirmação inteira.
6. Confira andamento, composição preservada, histórico, lotes consumidos/gerados e os movimentos de estoque. O percentual de fases não equivale ao estoque disponível: o produto entra somente no apontamento final.
7. Para desfazer, use **Estornar apontamento** na ordem. O estorno integral preserva o original, devolve o consumo real às posições originais e recompõe os empenhos utilizados/liberados pelo apontamento; na fase final também retira o produto. Exige disponibilidade para recompor as reservas/retirar produto e ausência de execução posterior. Não estorne isoladamente um movimento gerado pela produção.

Exemplo: a ficha prevê 20 kg de matéria-prima para a etapa, e o gestor empenha 20 kg. Se o consumo real for 21 kg, o físico diminui 21 kg, o empenho aberto diminui 20 kg e o excedente de 1 kg utiliza saldo livre. O previsto permanece em 20 kg; o real fica em 21 kg, com desvio de +1 kg (+5%). Se o real for 19 kg ao concluir a fase, confirmar a liberação da sobra de 1 kg. Compare os valores por etapa nos detalhes da ordem e confira posições/lotes no extrato. Quantidade processada pela fase e quantidade de material consumido são medidas diferentes.

Ordens e versões anteriores preservam o modelo de consumo proporcional na fase final. Copie a versão, configure as etapas de consumo e libere a nova versão para novos planejamentos; não alterar o histórico de uma ordem em andamento.

As permissões de consultar, gerir, apontar e estornar produção são separadas e por unidade. Responsável planejado não substitui autorização. Outras contas/filiais exigem concessão explícita. Perdas, retrabalho, paralelismo, terceirização, custos industriais ainda exigem evolução própria; não lançar perda como produto produzido.

## Limites desta versão e validação

Estão disponíveis o primeiro fluxo interno de produção em validação, cadastros básicos, lotes com datas/origem e controle integral de qualidade, entradas/saídas, consultas, reservas manuais por titular, estornos parciais e transferências com expedição, trânsito, recebimentos parciais, avarias, recusas e retorno. Ainda não estão disponíveis manutenção genérica de bloqueios por parcela fora das transferências, inspeção completa, FEFO automático, descarte/perda definitiva, conversão automática de unidades, produção com perdas/terceirização ou supervisão de reservas de outros titulares.

Uma reserva manual não é uma ordem de produção. Um estorno não substitui a confirmação de um transporte ou retorno físico. O protótipo de apontamento permanece separado das operações persistentes.

Para registrar o treinamento e o aceite humano, use os roteiros de [acesso e cadastros](acesso-e-cadastros.md) [estoque](estoque.md) e [produção](producao.md). Registre responsável, data, versão validada, cenários, resultados e problemas, sem senhas ou dados pessoais desnecessários. A leitura deste manual ou o êxito de uma demonstração não conclui as validações pendentes automaticamente.

Este manual explica a operação. As regras de referência e a evolução do produto permanecem em [cadastros](../dominio/cadastros.md), [estoque](../dominio/estoque.md) e [segurança](../arquitetura/seguranca.md).
