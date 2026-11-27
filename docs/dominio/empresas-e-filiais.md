# Empresas, Matriz e Filiais

## Requisito Confirmado — 14/11/2026

O usuário informou que o cliente tem quatro filiais. Incluir cadastro de filiais e controle de acesso por unidade. Regra confirmada pelo usuário: filial sempre é extensão da empresa matriz, não outra empresa. Cada empresa tem um estabelecimento matriz e pode ter várias filiais. Não fixar o número de unidades no código. A estrutura de dados foi criada na migration 002; a gestão cadastral básica em tela foi implementada na ERP-022. Consultar [cadastros persistentes](cadastros.md).

## Identificação do emitente — 27/11/2026

Evolução autorizada junto ao documento do pedido aprovado. Código e IDs da empresa/unidades são preservados. O campo de nome da empresa passa a ser apresentado como **Razão social / nome da empresa**, com nome fantasia opcional compartilhado. Cada estabelecimento, matriz ou filial, possui CNPJ opcional, inscrição estadual, endereço (logradouro, número, complemento, bairro, município, UF, CEP) e e-mail/telefone comerciais próprios. O endereço identifica a unidade emitente; não presumir que seja o endereço específico de entrega de cada compra.

Configuração permanece restrita a `organizacao.gerir` na matriz, com versão otimista e auditoria mínima na mesma transação. Consulta inicial separa Configurar empresa e Editar matriz/filial; formulário usa cartões e resumo/ações lateral, abaixo no celular, preservando preenchimento em erro de validação. Não promover contas, criar outra empresa ou herdar permissões de filial.

Migration 028 aditiva deixa os novos campos nulos nos registros existentes, sem inferir CNPJ/endereço. CNPJ numérico e alfanumérico reutiliza a validação já existente; unicidade entre unidades da mesma empresa inclui inativas. CEP tem oito dígitos, UF brasileira e e-mail comercial são validados; inscrição estadual permanece texto, admitindo ISENTO sem alegar validação fiscal. Campos adicionais opcionais permitem completar o cadastro gradualmente. Não copiar CNPJ da matriz automaticamente para filiais. Listagem mostra apenas situação de preenchimento, sem documento integral ou contatos.

O contrato de consulta de Organização fornece identificação do emitente para o documento de Compras, somente após autorização comercial na unidade. Não concede administração cadastral a compradores nem consulta a outras unidades. Dados do emitente são atuais e sua origem/versões ficam explícitas no documento; dados comerciais da aprovação permanecem imutáveis. Novos campos não são copiados à auditoria geral. Política e exportação em [privacidade](../arquitetura/privacidade.md#cadastro-do-emitente-e-documento-comercial--27112026).

## Estrutura Definida

Empresa → estabelecimento (matriz ou filial) → depósitos e postos de trabalho.

Decisão de 16/11/2026: cada instalação atende uma única empresa, com uma matriz e suas filiais. A empresa padrão e sua unidade matriz começam denominadas Matriz para o usuário configurar. Novos cadastros pela aplicação são sempre filiais da mesma empresa; não há inclusão de outra empresa nem escolha de empresa por filial. IDs/escopos empresariais técnicos permanecem para integridade e autorização, sem introduzir um fluxo multiempresa na operação.

A tela abre em consulta: identificação da empresa com ação Configurar empresa e lista de matriz/filiais com Nova filial e Editar na linha. Nome da empresa identifica a organização inteira; nome da matriz identifica sua unidade principal. Depósitos pertencem à matriz ou a uma filial, vínculo obrigatório mostrado no formulário e na consulta; é definido pela unidade de trabalho autorizada e permanece fixo após criação. Para criar depósito em outra filial, primeiro trocar a unidade. A seleção do depósito na transferência deve corresponder à unidade de origem/destino indicada, validada na aplicação e por FKs compostas do banco.

Cada estabelecimento terá identificação própria, código, nome e situação ativo/inativo. Não fixar o número de unidades no código. A mesma estrutura representa matriz e filiais, evitando inventar uma filial fictícia para a matriz. Confirmar quais dados de identificação e endereço precisam ser mantidos.

* Usuários e integrações acessam somente empresas e estabelecimentos autorizados. A seleção da filial na tela não concede permissão; a aplicação valida o vínculo também na API e na recuperação de operações idempotentes.
* Depósitos e postos pertencem a um estabelecimento. Combos de apontamento e estoque respeitam empresa e unidade autorizadas. Unidades de medida, produtos e lotes são compartilhados pela empresa nesta entrega. Fases e configurações de produção seguem sua modelagem própria.
* Ordens, apontamentos e movimentos identificam o estabelecimento responsável. Consultas e relatórios podem mostrar uma unidade ou consolidar as unidades permitidas, sempre distinguindo saldos de depósitos diferentes.
* Transferências entre filiais preservam origem, destino e rastreabilidade. Em 15/11/2026, o usuário confirmou expedição na saída física, trânsito e recebimento separados. Efeitos, controles e refinamentos pendentes estão em [transferências entre unidades](estoque.md#transferências-entre-unidades--decisão-de-15112026). Não confundir esse fluxo da mesma empresa com operação entre empresas distintas.
* A posição de estoque continua vinculada ao depósito; sua filial deve ser inequívoca e protegida por integridade referencial. Definir FKs e eventuais campos redundantes de empresa/estabelecimento conjuntamente, antes de criar migrations de negócio. Não basta acrescentar um filtro de tela.

## Refinamento Antes da Sprint 02

1. Registrar nomes, códigos e demais dados reais da matriz e das quatro filiais; não gerar cadastros reais com nomes inventados.
2. Quais unidades produzem, armazenam ou terceirizam operações? Existe produção iniciada em uma filial e concluída em outra?
3. Quais cadastros são compartilhados e quais usuários podem consultar/consolidar ou operar em várias unidades?
4. Expedição, trânsito e recebimento separados, com recebimentos parciais, avarias e recusas, foram confirmados em 15/11/2026. Refinar os procedimentos de custódia, divergências, devoluções e responsabilidades conforme a fonte de estoque referenciada acima.

Estas regras complementam o levantamento da ERP-013 e precisam ser incorporadas à ERP-021 (acesso) e ERP-022 (cadastros) antes de sua implementação. Reestimar a capacidade das sprints caso a operação entre unidades amplie o escopo.

## Evidência local da revisão — 16/11/2026

Migration 012 aplicada e bootstrap local ajustado sem recriar registros configurados. Suíte `Test-Local.ps1` aprovada (14 testes, com cenários PostgreSQL/HTTP): aplicação não inclui outra empresa; Nova filial mantém empresa/matriz; depósito fica na unidade autorizada mesmo com campo de unidade forjado; edição por outra unidade é rejeitada; transferência com filial incompatível com depósito falha no caso de uso e na FK, sem confirmar chave idempotente. `CatalogUiChecks` verifica consulta/formulário separados nos cinco cadastros de estoque e nos usuários/filiais. Chrome conferiu telas desktop/500 px com dados sintéticos. Manual atualizado; aceite humano continua pendente em [acesso e cadastros](../validacao/acesso-e-cadastros.md).
