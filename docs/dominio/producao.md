# Produção — Fases, Roteiros e Postos

## Requisitos Levantados — 14/11/2026

O usuário solicitou cadastros selecionáveis por combo no apontamento, identificação de fase inicial/final, sequência entre fases e distinção entre execução interna e serviço terceirizado fora da empresa. O campo livre de posto no protótipo ERP-012 não representa esses cadastros; ainda não há implementação funcional desses requisitos.

## Modelo Proposto para Refinamento da ERP-013

| Conceito | Responsabilidade |
| --- | --- |
| Fase / operação | O que é feito: corte, dobra, pintura, montagem. Cadastro reutilizável, sem próxima fase global. |
| Posto de trabalho | Onde ou com qual recurso interno a operação é executada: serra 01, dobradeira 02, bancada de montagem. Cadastro com postos habilitados para cada operação. |
| Roteiro de produção | Versão do processo de fabricação de um produto, contendo suas etapas ordenadas. |
| Etapa do roteiro | Ocorrência de uma operação no roteiro: sequência, modo de execução, recursos permitidos e dados de planejamento. A mesma operação pode aparecer mais de uma vez. |
| Operação da ordem | Cópia das etapas da versão liberada do roteiro, preservando planejamento e histórico da ordem. O apontamento referencia esta ocorrência, não apenas o cadastro genérico da fase. |

Para o fluxo sequencial inicial proposto, numerar etapas com intervalos (10, 20, 30...). Essa numeração pertence ao roteiro, não ao cadastro da fase. A primeira/última etapa na ordem define início/fim; não manter flags manuais redundantes. A próxima etapa é derivada da sequência. A alternativa com precedências explícitas fica para eventual necessidade de paralelismo, bifurcação ou retrabalho, a confirmar com o negócio.

A ordem liberada preserva a versão do roteiro e os executores planejados. Alterar um cadastro ou o roteiro não deve reescrever etapas já executadas nem alterar silenciosamente ordens em andamento.

## Apontamento Proposto

1. Selecionar a ordem de produção.
2. Selecionar a etapa disponível dessa ordem, exibindo sequência e fase (ex.: `20 — Dobra`).
3. Se interna, selecionar um posto cadastrado e habilitado para a operação; se terceirizada, identificar fornecedor e serviço/ordem de terceirização.
4. Registrar lote, quantidades e dados aplicáveis à etapa. Consumo intermediário e entrada de produto acabado não são automaticamente equivalentes: definir quando cada movimento ocorre no refinamento.

Não listar todas as fases e postos indiscriminadamente. A aplicação deve validar os vínculos, empresa, estado da ordem e elegibilidade da etapa, além de filtrar os combos na interface. Para regras técnicas, consultar [transações](../arquitetura/dados-e-transacoes.md) e [segurança](../arquitetura/seguranca.md).

## Terceirização Proposta

O modo de execução é definido na etapa do roteiro/ordem: interno ou terceirizado. Uma fase como pintura pode ser interna em um roteiro e terceirizada em outro. O local da execução deve ser identificado; os requisitos atuais incluem execução fora da empresa, mas contratação e local não são conceitos equivalentes.

Para etapa terceirizada, prever fornecedor, serviço, prazo, quantidades enviadas, retornadas, aceitas e perdidas, e rastreabilidade dos lotes. O envio não encerra a etapa: o retorno e o aceite determinam a quantidade liberada para continuidade. Material em poder do terceiro permanece rastreável, sem ser confundido com consumo ou venda automática. Detalhes de custos, compras e documentos de remessa/retorno dependem de refinamento próprio.

## Decisões Pendentes

* Quais fases, postos e fornecedores reais compõem o piloto e se o roteiro varia por produto.
* Se a etapa seguinte pode receber quantidades parciais ou deve aguardar encerramento integral da anterior; como perdas e qualidade afetam a liberação.
* Se fase inicial/final significa somente posição no roteiro ou se há operações específicas obrigatórias de abertura/encerramento.
* Se haverá execução paralela, repetição de fase, retrabalho e terceirização nas instalações da própria empresa.
* Quem cadastra/aprova roteiros e como tratar mudança de roteiro em ordem liberada.

Estas decisões são propostas para a ERP-013, não regras de produção já homologadas. A ERP-041 deve usar este levantamento ao refinar os cadastros e o apontamento funcional. O controle completo da terceirização pode ampliar o escopo e exige reestimativa antes de entrar em uma sprint.

## Referências

* [Microsoft — roteiros e operações](https://learn.microsoft.com/en-us/dynamics365/supply-chain/production-control/routes-operations).
* [Microsoft — recursos operacionais](https://learn.microsoft.com/en-us/dynamics365/supply-chain/production-control/operations-resources).
* [Microsoft — trabalho terceirizado na produção](https://learn.microsoft.com/en-us/dynamics365/supply-chain/production-control/manage-subcontract-work-production).
