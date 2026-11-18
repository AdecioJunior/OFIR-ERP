# Financeiro gerencial — levantamento de 17/11/2026

Estado: proposta de refinamento dos épicos ERP-104 (Financeiro), ERP-105 (Custos industriais), ERP-106 (Integrações) e ERP-107 (Fiscal/contábil). Referência trazida pelo usuário: imagem “Financeiro moderno”, com doze temas. Este registro incorpora a ideia ao planejamento; não inicia uma sprint financeira, muda prioridades do piloto ou declara funcionalidades implementadas.

## Sequência candidata para o OFIR

| Etapa | Entrega a refinar | Dependências e evidência de aceite |
| --- | --- | --- |
| 1. Operação financeira | Contas a pagar/receber, parcelas, vencimentos, pagamentos/recebimentos, contas de caixa/bancos, categorias e centros de custo | Definir origens, valores, moedas, competência, vencimento, liquidação, estorno e permissões. Reconciliar títulos/baixas e saldo financeiro; provar autorização, idempotência e atomicidade. |
| 2. Conferência e caixa | Fluxo realizado/projetado, posição de caixa e conciliação bancária | Definir saldos iniciais e formatos de extrato. Importação deve reconhecer reenvios; conciliação precisa ligar os registros, preservar divergências e exigir confirmação para ajustes. |
| 3. Resultado e custos | DRE gerencial, margem de contribuição, ponto de equilíbrio, capital de giro e EBITDA | Refinar receitas/vendas, classificação contábil/gerencial, custo e valorização do estoque, despesas, tributos e depreciação/amortização. Cada indicador deve ter fórmula aprovada, período, origem e detalhamento até os registros. |
| 4. Planejamento e análise | Orçado × realizado, forecast e painel gerencial | Preservar versões do orçamento e projeções; mostrar data de corte, premissas e atualização. Conferir totais com os relatórios de origem e distinguir realizado de projeção. |

O painel pode evoluir junto às etapas: primeiro indicadores operacionais que já tenham dados financeiros confiáveis, depois resultados e planejamento. Não antecipar indicadores com dados fictícios ou inferir valores financeiros apenas de quantidades físicas.

## Os doze temas da referência

| Tema | Aplicação candidata no OFIR | Refinamento necessário |
| --- | --- | --- |
| DRE gerencial | Resultado por período, categoria, centro de custo e unidade | Estrutura e regime de reconhecimento, receitas/despesas, fechamento, rateios e reconciliação com a fonte contábil. |
| EBITDA | Indicador de resultado com memória de cálculo | Base de resultado e ajustes definidos, incluindo depreciação/amortização, com conciliação rastreável; não apresentá-lo como saldo de caixa. |
| Fluxo de caixa | Entradas/saídas realizadas e projeção por vencimento | Contas financeiras, liquidações, transferências, saldos iniciais, parcelas e títulos em aberto. |
| Capital de giro | Visão das necessidades e recursos da operação | Escolher conceito e fórmula; definir contas, prazo de análise, recebíveis, obrigações e estoque valorizado. |
| Ponto de equilíbrio | Apoio à análise de volume/resultado | Custos fixos/variáveis, margens e tratamento do mix de produtos. |
| Margem de contribuição | Análise por produto, pedido ou família | Receita e custos/despesas variáveis, com classificação e critérios aprovados. |
| Conciliação bancária | Conferência entre banco e financeiro | Formatos, identificadores, duplicidades, correspondência parcial, divergências, autorização e desfazimento. |
| Orçado × realizado | Comparação por período, categoria e centro de custo | Orçamento versionado e valores realizados no mesmo critério/perímetro. |
| Forecast | Revisão das projeções a partir de realizado e premissas | Cenários, versões, responsáveis e data de corte, preservando o orçamento original. |
| Power Query | Possível preparação de dados em integração com Excel/Power BI | Necessidade, contrato de leitura/exportação, atualização, permissões e reconciliação. |
| Medidas DAX | Possíveis cálculos em um modelo analítico Microsoft | Escolha de plataforma e governança do modelo; regras do ERP precisam permanecer rastreáveis e documentadas. |
| Dashboard | Painel de decisão com indicadores e pendências | Público, próxima ação, filtros, origem dos valores, atualização e acesso ao detalhe. |

Power Query e DAX são tecnologias de preparação/modelagem analítica, não módulos financeiros obrigatórios. A decisão de usar Power BI/Excel é posterior ao levantamento; painéis nativos do OFIR podem atender os fluxos definidos sem criar essa dependência.

## Ligação com as entregas atuais

* **Recebimento 1:N → contas a pagar:** o recebimento já identifica fornecedor/documento e itens físicos. Uma futura integração exige valores, condições e vencimentos, conferência da obrigação e vínculo idempotente entre os módulos. O recebimento atual continua sem criar títulos financeiros. Referência: [estoque](../dominio/estoque.md#recebimentos-com-vários-itens--17112026).
* **Produção/estoque → custos e margens:** consumo real, perdas e produção fornecem quantidades rastreáveis. A valorização exige critérios de custo, mão de obra, despesas/rateios e fechamento a refinar na ERP-105. Referência: [produção](../dominio/producao.md).
* **Receitas → contas a receber/resultados:** definir origem de vendas/faturamento ou integração externa e seus eventos de cancelamento/devolução antes de calcular resultados. Esse fluxo comercial ainda precisa de levantamento.
* **Financeiro → bancos/BI/contabilidade:** cada módulo escreve pelo seu contrato; integrações e consultas agregadas preservam empresa/unidade e permissões. Dados bancários, importações/exportações e retenção exigem o refinamento de [segurança](../arquitetura/seguranca.md) e [privacidade](../arquitetura/privacidade.md). Regras transacionais seguem [dados e transações](../arquitetura/dados-e-transacoes.md).

Antes de iniciar: selecionar a primeira fatia, levantar exemplos reais de documentos e relatórios com minimização de dados, definir usuários/permissões, critérios de reconhecimento/classificação, fórmulas e reconciliações com os responsáveis financeiro/contábil. Datas e capacidade continuam pendentes; a ordem candidata acima não é compromisso de prazo.

## Referências para refinamento

* [Microsoft — Power Query](https://learn.microsoft.com/pt-br/power-query/power-query-what-is-power-query) e [visão geral de DAX](https://learn.microsoft.com/pt-br/dax/dax-overview): finalidade das tecnologias e contexto analítico.
* [CVM — Resolução 156](https://conteudo.cvm.gov.br/legislacao/resolucoes/resol156.html): referência de LAJIDA/LAJIR e conciliação com demonstrações. Sua aplicação é às divulgações voluntárias de companhias abertas abrangidas pela norma; não presumir obrigação regulatória do cliente OFIR por usar o indicador.
