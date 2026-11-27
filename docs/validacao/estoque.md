# Validação humana do estoque — entradas, reservas e estornos

**Aceite dos recebimentos — 24/11/2026:** usuário declarou fechados pedido de compra e recebimento de materiais, incluindo os leiautes aprovados. Substitui as pendências de revisão humana do recebimento descritas abaixo, sem registrar nova execução de cenários. [Fonte e escopo](../planejamento/erp-103-compras.md).

**Aceite funcional — 23/11/2026:** usuário declarou validados os fluxos atuais de cadastros, acessos, estoque e produção por OP direta (item 1 da revisão de evolução). A pendência funcional anterior desses fluxos está substituída por este aceite. O roteiro e as evidências anteriores ficam preservados; esta declaração não registra nova execução de cada cenário nem amplia a decisão de uso industrial. Fonte de estado nas Sprints 02/03/04 e em [planejamento](../planejamento/README.md).

**Estado: pendente.** Desenvolvimento iniciado em 15/11/2026 por autorização do usuário, sem aguardar nem presumir validação humana da Sprint 02. Este roteiro cobre entradas, saídas, saldo, extrato, reservas manuais, estornos e transferências.

## Preparação e execução

Adequação visual de recebimentos em 24/11/2026: revisar dados/itens e resumo lateral, totais separados por unidade, linhas versus materiais distintos, documento opcional, campos decimais sem setas e retomada com a mesma chave. Repetir **Conferir entrada → Voltar aos itens → Conferir entrada → Confirmar recebimento**, assegurando que conferência/edição não gravam e que confirmação registra uma única entrada. Revisão humana do novo leiaute pendente; aceite funcional de 23/11 acima permanece registrado. [Detalhes do padrão](../arquitetura/interface.md).

Detalhes do recebimento remodelados na mesma data: revisar situação/faixa Confirmado, Parcialmente estornado e Estornado em dados de validação; conferir recebido, estornado e líquido por item e por unidade, mantendo descrições e posições legíveis no computador/celular. Estorno parcial deve aparecer no histórico com executor/UTC e link para o movimento/motivo; estorno integral deve retirar as ações de estorno restantes e atualizar a faixa. Sem permissão de estorno, ações não devem aparecer. Paginação do histórico preserva empresa/unidade/recebimento e não mistura outros registros. Pedido de origem deve mostrar saldo atual com todos os recebimentos e estornos, inclusive cancelamento de saldo, somente para quem pode consultar Compras. Não presumir aceite humano do leiaute pelo teste técnico.

Usar o [ambiente local](../operacao/ambiente-local.md#reservas-e-estornos--erp-033), migrations 005/006 e dados sintéticos. As quantidades são informadas na unidade base do produto, sem conversão nesta fase. Não executar os exemplos em dados reais; estorno preserva histórico e não apaga um teste já registrado.

1. Entrar na unidade autorizada e abrir Estoque pelo menu. Conferir empresa/unidade no cabeçalho e abertura em consulta, com filtros/saldos/extrato e botão Nova movimentação, sem formulário de lançamento. Se o menu não aparecer, conferir `estoque.consultar`; para lançar, também é necessário `estoque.movimentar`.
2. Preparar produto sem lote controlado e depósito sem endereçamento. Abrir Nova movimentação e entrar 10,5 unidades usando a digitação decimal aceita pelo navegador. Confirmar o retorno à consulta com os filtros preservados e conferir que saldo/extrato registram exatamente 10,5, sem multiplicar a quantidade por causa do separador regional. Lote/endereço padrão devem ser automáticos. Abrir novamente e cancelar: deve retornar à consulta sem novo lançamento.
3. Sair 3 unidades da mesma posição e conferir saldo de 7,5. Tentar uma saída acima do disponível: deve ser rejeitada, sem movimento nem mudança de saldo.
4. Preparar produto/lote controlados e depósito/endereço controlados. Conferir os seletores de vínculo e rejeição quando faltar lote/endereço obrigatório. Confirmar que os depósitos de outra unidade não aparecem.
5. Conferir posição e extrato com os filtros e a navegação de páginas. O extrato mostra horário em UTC explicitamente; comparar as quantidades na unidade indicada, sem somar produtos/unidades diferentes.
6. Com conta de consulta, conferir ausência do formulário e rejeição de tentativa direta de escrita. Revogar acesso de estoque e confirmar que a sessão já aberta não permite recuperar resultados nem acessar a área.
7. Conferir que o envio de uma mesma operação não a duplica. Em falha de confirmação, a tela conserva os dados e oferece reenvio da mesma operação. Não criar outro lançamento para resolver uma confirmação indefinida; consultar o responsável caso não consiga recuperar o resultado. Cenários de falha/concorrência são também cobertos pelos testes técnicos em banco descartável, sem necessidade de interromper o banco de uso local para simular erro.

## Reservas e estornos — ERP-033

1. Usar a sequência numérica do [exercício do manual operacional](reuniao-inicial.md#exercício-completo-com-conferência-dos-números) numa posição inicialmente vazia. Conferir físico, reservado e disponível a cada passo, sem misturar unidades ou produtos.
2. Em Minhas reservas, criar reserva manual com referência, quantidade e motivo. Conferir consulta por titular e a possibilidade de consumir/liberar parcelas. Tentar exceder o remanescente e usar a reserva de outra conta: ambas as operações devem ser rejeitadas.
3. No extrato, abrir Detalhes e depois Estornar. Estornar parte de entrada/saída e conferir o movimento compensatório, o motivo e a quantidade ainda estornável. O registro original deve continuar íntegro.
4. Estornar parte de um consumo reservado: o físico e o reservado aumentam juntos, preservando o titular; o disponível não aumenta até liberar a reserva explicitamente.
5. Tentar estorno acima do remanescente, estorno de compensatório e estorno de entrada que invada reserva/bloqueio. Nenhum deve produzir efeito parcial.
6. Conferir as permissões separadas: criar/liberar reserva exige reservar; consumir também exige movimentar; corrigir exige estornar. Uma conta apenas de cadastros deve manter acesso aos cadastros e não conseguir operar estoque.
7. Em falha de confirmação, conferir preservação da chave/dados e reenvio da mesma operação, sem editar ou reiniciar o lançamento enquanto o resultado estiver indefinido. Testes técnicos em banco descartável cobrem falhas induzidas e concorrência; não interromper o banco de uso para reproduzi-las.

## Transferências — ERP-035

Usar migration 007 e duas unidades/contas sintéticas da mesma empresa. Preparar permissão de expedir na origem e receber no destino; a destinação exige permissão própria em cada unidade responsável. Não conceder acesso à outra ponta apenas para viabilizar o teste.

1. Na origem, abrir Transferências entre unidades: deve começar em consulta, sem inclusão aberta. Expedir 100 de uma posição com 100 livres. Conferir origem zero, trânsito 100 e destino sem entrada. Cancelar um formulário não gera expedição.
2. No destino, receber 70, acolher 10 com avaria e recusar 20, informando localização e custódia. Conferir físico 80, bloqueado 10, disponível 70; trânsito zero e recusa pendente 20. A transferência continua pendente.
3. Tentar receber acima do pendente, consumir a parcela bloqueada e executar recebimento pela unidade de origem: rejeitar sem efeito parcial. O extrato deve oferecer vínculo aos detalhes da transferência e não estorno isolado dos movimentos logísticos.
4. Expedir retorno das 20 recusadas, sem repor a origem. Confirmar somente parte da chegada na origem: o restante continua em trânsito de retorno, e a parte chegada fica bloqueada. Confirmar a outra parcela. Avaliar/liberar ocorrências na unidade correspondente; conclusão somente após resolver todas as pendências.
5. Em outro cenário, destinar parte de uma recusa para nova entrega e conferir sua nova chegada. Destinar parte de avaria acolhida para retorno e liberar outra parte após avaliação. Conferir limites por ocorrência, sem misturar custódias de ocorrências diferentes.
6. Reenviar a mesma confirmação sem duplicação; em falha de resposta, conferir recuperação mantendo chave, dados, transferência e ocorrência. Revogar permissão e confirmar que o replay também é recusado. Testes técnicos em PostgreSQL descartável cobrem concorrência e rollback induzido; não interromper a base de uso.
7. Conferir o [exemplo operacional](reuniao-inicial.md#transferir-entre-unidades): físico da empresa + trânsito de ida + recusa pendente + trânsito de retorno conserva a quantidade. Bloqueado não entra como saldo adicional. Validar com a equipe os locais, responsabilidades e critérios de avaliação; descarte/perda e documentos fiscais não são gerados por este fluxo.

## Lotes ampliados — 16/11/2026

Estado: **validação humana pendente**. Usar migration 008, produtos/lotes sintéticos e permissão de qualidade explicitamente concedida ao responsável.

1. Abrir Lotes: deve começar em consulta. Incluir por Novo lote, informando produto controlado, número, descrição, datas, lote do fabricante, fabricante e observações. Conferir os dados na consulta/edição, inclusive formato das datas. Validade anterior à fabricação deve ser rejeitada. Os campos opcionais podem ficar vazios e não criam saldo.
2. Conferir a situação inicial Liberado, conforme decisão do usuário. Sem permissão de qualidade, dados básicos podem ser mantidos, mas datas existentes ficam preservadas e tentativa direta de alterá-las deve ser rejeitada.
3. Com estoque/reserva de treinamento, bloquear o lote em Qualidade e histórico e informar motivo. Físico e reservas permanecem; disponível para uso fica zero. Tentar saída, nova reserva, consumo e nova expedição: devem ser rejeitados. Liberar compromisso da reserva continua possível.
4. Confirmar que a decisão afeta o mesmo lote também na outra unidade autorizada. Não duplicar quantidade de bloqueio integral na coluna de bloqueio por parcela. Reabrir o lote para Liberado: as parcelas avariadas continuam segregadas.
5. Conferir Quarentena e Reprovado, histórico anterior/novo, UTC e motivo. Reenvio da mesma decisão não duplica evento; versão antiga é rejeitada. Acesso revogado deve impedir inclusive replay.
6. Informar validade vencida em lote sintético, com permissão apropriada: o disponível para uso deve zerar sem desaparecer o físico. Validade igual ao dia corrente de Brasília ainda permite uso. Entrada, chegada e estorno continuam representando o físico, sem tornar o lote inapto disponível.
7. Conferir os botões “?” e os exemplos. Fabricante deve identificar a empresa produtora, não um contato pessoal. Não presumir fornecedor estruturado, documento fiscal, FEFO ou genealogia produtiva por preencher esses textos.

Registrar data, responsável, versão/commit, navegador/cultura, unidades sintéticas, cenários e resultados, sem senhas ou dados pessoais reais. Vincular as evidências de lotes à [evolução da ERP-044](../planejamento/sprints/04-producao.md), preservando os aceites anteriores da [Sprint 03](../planejamento/sprints/03-estoque.md). A liberação do piloto continua dependendo dos demais critérios e das validações pendentes.

## Parceiros e origem — validação humana pendente

- [ ] Cadastrar parceiros fornecedor, fabricante e ambos; conferir consulta, edição, inativação e permissões por unidade/empresa.
- [ ] Selecionar fabricante no lote e fornecedor diferente na entrada; conferir documento em Detalhes.
- [ ] Receber o mesmo lote por dois fornecedores e filtrar as respectivas entradas; conferir que o saldo continua por posição e não é atribuído ao fornecedor.
- [ ] Conferir texto legado sem associação automática e vincular explicitamente após confrontar etiqueta/documentação.
- [ ] Tentar trocar fabricante de lote já movimentado; a alteração deve ser impedida.
- [ ] Inativar parceiro e conferir histórico preservado, novas associações impedidas e reenvio sem duplicação.
- [ ] Estornar uma entrada: origem original preservada, compensação vinculada sem inventar fornecedor.

Regras principais em [parceiros](../dominio/parceiros.md).

### Pessoa física e jurídica — validação humana pendente

- [ ] Cadastrar fornecedor PF e PJ, com e sem documento; conferir nome completo/razão social e fantasia exclusiva de PJ.
- [ ] Conferir validação de CPF, CNPJ numérico e CNPJ com letras; corrigir erro sem perder o formulário.
- [ ] Tentar documento repetido com outro código, inclusive após inativar o primeiro registro; deve orientar conferir o cadastro existente.
- [ ] Conferir que registros antigos seguem com tipo não informado até edição explícita, sem perder lotes/entradas.
- [ ] Registrar entrada com fornecedor PF e consultar Detalhes; o vínculo deve permanecer após correção do nome.
- [ ] Consultar lista e seletores com usuário sem manutenção; CPF/CNPJ não deve ser exposto e edição deve ser negada.

### Tipo do produto — validação humana pendente

- [ ] Classificar exemplos reais de matéria-prima, intermediário, acabado, consumo, embalagem e revenda; conferir os conceitos na ajuda “?”.
- [ ] Conferir produtos anteriores como Não informado, sem classificação automática; distinguir de Outros.
- [ ] Filtrar a lista por tipo, incluindo Não informado, e conferir edição permitida apenas a quem mantém cadastros.
- [ ] Corrigir um tipo e conferir que unidade, lote, saldo e movimentos continuam preservados.

### Filial nova como destino — validação humana pendente

- [ ] Cadastrar filial ativa e conferir que aparece na unidade de destino mesmo antes de ter depósito, indicada como sem depósito ativo.
- [ ] Com acesso cadastral concedido nessa filial, usar Trocar unidade e cadastrar/ativar depósito em Cadastros → Depósitos; reabrir a expedição e conferir o destino.
- [ ] Conferir que depósitos/endereços de outra filial não ficam selecionados após trocar a unidade de destino; empresa externa, filial inativa e a própria origem não são opções de destino.


## Destino previsto e posição efetiva — validação pendente

- Expedir com depósito previsto e endereço sugerido vazio, inclusive depósito controlado: saldo somente na origem/trânsito.
- Na filial autorizada, receber parcialmente em outro depósito/endereço local e conferir saldo e posição efetiva no evento, preservando a previsão.
- Receber outra parcela em posição diferente; rejeitar endereço de outro depósito/unidade/empresa e quantidade acima do trânsito.
- Receber avaria em posição alternativa; liberar/retornar parcialmente e conferir os efeitos na posição da ocorrência.
- Reenviar a mesma operação: não duplicar. Mudar o local com a mesma chave: rejeitar conflito.
- Confirmar recusa sem posição de estoque; registrar local/custódia e conferir ausência de entrada física.
- Matriz → Usuários e permissões → selecionar filial → conceder consulta/recebimento explicitamente; conferir menu e ação na filial. Não conceder automaticamente a outras filiais.
- Conferir migração do histórico anterior sem mudar saldos, previsão, custódia ou motivos.

Evidência técnica de 16/11/2026: build Release sem avisos/erros e suíte completa aprovada (14 testes, cenários internos PostgreSQL/HTTP). Inclui migração 012→013 com ocorrências antigas de avaria/retorno/recusa, posições efetivas por parcela, endereço obrigatório no recebimento controlado, rejeição de vínculos incompatíveis, replay/conflito de chave e destinação da avaria no local efetivo. Chrome confirmou endereço previsto opcional, endereço efetivo obrigatório quando controlado e ausência de transbordamento em 500 px. Migration 013 aplicada localmente; prontidão HTTP 200. Nenhum recebimento real foi lançado por essas verificações. Aceite humano permanece pendente.


## Recebimento 1:N — 17/11/2026

1. Em **Estoque → Recebimentos de materiais**, abrir Nova entrada. Informar fornecedor, referência do documento, depósito padrão e motivo uma única vez.
2. Adicionar dez materiais, com suas quantidades/unidades. Repetir material em duas linhas para dividir lotes/endereço. Conferir a obrigatoriedade de lote e endereço controlados e o depósito próprio de um item.
3. Usar Conferir entrada. Validar a lista e retornar aos itens para corrigir sem perder dados/chave. A conferência não deve alterar saldo ou criar recebimento.
4. Confirmar uma vez; conferir um recebimento com dez movimentos vinculados. Um item inválido deve impedir a gravação de todo o conjunto. Reenvio da mesma operação deve retornar o mesmo recebimento sem duplicar saldo.
5. Nos detalhes, abrir um movimento e retornar ao recebimento. Estornar um item com permissão, conferindo saldo e situação parcialmente/totalmente estornada, sem alterar o cabeçalho original.
6. Antes da confirmação, adicionar/remover itens e recarregar a página. Conferir recuperação de todas as linhas e quantidades na mesma aba/conta/unidade. Rascunho e revisão não representam recebimento confirmado.

Evidência técnica: build Release sem avisos/erros; os 14 demais testes da suíte passaram, e `DatabaseTests` foi reexecutado com sucesso após corrigir a identificação PJ do fornecedor sintético. PostgreSQL isolado verifica dez materiais, posições distintas, conferência sem efeitos, concorrência/replay, autorização antes de replay, fornecedor inativo, limite de itens, falha após movimento com rollback integral, estorno individual e imutabilidade. HTTP verifica consulta/inclusão, CSRF, acesso, retorno externo recusado, erro por item com chave preservada, adicionar sem JavaScript, revisão/correção e confirmação única. Chrome aprovou desktop/390 px, dez linhas, remoção/reindexação, lotes/endereços, recuperação após recarga com chave e sem token; a prévia não enviou formulários de negócio. Migration 018 aplicada localmente e host pronto; entradas anteriores não foram reagrupadas nem alteradas. Aceite humano permanece pendente.

## Recuperação após autenticação — 16/11/2026

Evidência técnica: build Release sem avisos/erros, 14 testes aprovados em PostgreSQL/HTTP. Cenário HTTP verifica que POST sem sessão não cria transferência, login conserva destino local e bloqueia redirecionamentos externos. Chrome reproduziu na aplicação local: formulário completo → perda do cookie de sessão → envio → autenticação → mesmo contexto, campos e chave originais, sem reenvio automático; cancelamento descartou a cópia e nenhuma transferência foi criada. Conferência isolada cobre token atual, confirmação reconhecida, outra conta, expiração da cópia e armazenamento indisponível. Host atualizado e prontidão HTTP 200.

Aceite humano pendente: repetir em ambiente de treinamento, confirmar aviso de recuperação, conferir campos/posição/chave e confirmar uma única vez; verificar uma única transferência no histórico. Repetir para movimentação, reserva e estorno. A cópia é temporária e por aba; não recupera preenchimento perdido antes da implantação nem substitui rascunho durável. Contrato e inventário em [segurança](../arquitetura/seguranca.md#retomada-após-autenticação--16112026) e [privacidade](../arquitetura/privacidade.md).
