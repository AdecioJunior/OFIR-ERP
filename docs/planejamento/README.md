# Backlog e Sprints — OFIR ERP

## Direção vigente — 27/11/2026

Usuário selecionou o documento do pedido aprovado e autorizou prévia, impressão pelo navegador, download direto de PDF e evolução do cadastro da empresa/unidades. Implementação local e verificação técnica concluídas, com revisão funcional desta nova fatia pendente. [Escopo e evidências](erp-103-compras.md#documento-do-pedido-e-cadastro-do-emitente--27112026). Cadastro do emitente não altera o comercial já aprovado; envio ao fornecedor continua posterior.

Usuário confirmou aprovação da entrega atual, incluindo aprovação/cópia de pedidos e últimos ajustes visuais de Compras, após informar validações manuais. Autorizou organizar e realizar os commits locais e escolheu continuar em **Compras**, levantando lacunas para fechamento. [Aceite, pendências e sequência proposta](erp-103-compras.md#aceite-e-direção-de-fechamento--27112026). Não presumir execução individual dos cenários. Pedidos de venda/PCP permanecem adiados; Financeiro não foi selecionado como próxima frente.

A empresa piloto ainda não deu aceite formal. Seguir desenvolvendo para entregar algo funcional quando houver esse aceite; não exigir agora um cenário industrial ainda inexistente. Homologação, infraestrutura/metas e autorização de uso real mantêm os marcos da [Sprint 06](sprints/06-piloto.md), sem impedir o desenvolvimento local.

## Validação e direção de evolução — 24/11/2026

Aprovação de pedidos autorizada, implementada localmente e tecnicamente verificada (32/32 testes, revisão visual e recuperação isolada): permissão específica, pedido aprovado imutável e correção por cancelamento/novo pedido com cópia rastreável. Aceite funcional confirmado em 27/11/2026, preservando os aceites anteriores. Pedidos anteriores mantêm processamento aceito, sem aprovação retroativa. Limites, alçadas e regras adicionais ficam para depois. [Escopo e evidências](erp-103-compras.md#aprovação-do-pedido--refinamento-de-24112026).

Após aprovar requisições e geração de pedido vinculado, usuário autorizou cotações com propostas por fornecedor, comparação e escolha manual que gera o pedido. Implementadas localmente, com verificação técnica aprovada (31/31 testes e revisão visual) e aceite funcional em 24/11/2026: o usuário confirmou aprovação após testes manuais. [Escopo, aceite e evidências ERP-103](erp-103-compras.md#cotações--continuidade-de-24112026). Substitui a pendência funcional dessa fatia, sem discriminar execução de cada cenário ou presumir integração/liberação industrial. Alçadas e demais evoluções permanecem posteriores.

Após o aceite de pedido/recebimento, usuário autorizou prosseguir com o ERP-103. Requisições internas e geração integral de pedido vinculado implementadas localmente, com permissões próprias, histórico e verificação técnica aprovada; em 24/11/2026, o usuário declarou a evolução testada e aprovada, registrando seu aceite funcional. [Escopo vigente e evidências](erp-103-compras.md#próxima-fatia--requisições-internas-24112026). O aceite substitui a pendência funcional dessa fatia, sem presumir execução individual dos roteiros ou integração/liberação industrial. Alçadas e demais evoluções continuam posteriores; pedidos de venda/PCP mantêm o adiamento.

Em 23/11/2026 o usuário declarou validado o item 1: base funcional atual de cadastros, acessos, estoque e produção por OP direta, incluindo materiais, apontamentos, perdas, qualidade e estornos implementados. Aceite funcional registrado nas Sprints 02/03/04; integração de código e liberação industrial seguem seus marcos próprios. Os registros anteriores de validação funcional pendente desses fluxos ficam históricos.

Pedidos e necessidades de produção não serão trabalhados agora. A retomada fica vinculada à futura evolução de **pedidos de venda**, sem sprint/data definida. O usuário autorizou prosseguir com o ERP-103. Primeira fatia: pedido direto de compra, recebimentos parciais/integral vinculados ao Estoque, acompanhamento e cancelamento de saldo. Excesso bloqueado e preços comerciais em R$ confirmados. Alçadas, tributos/frete e contas a pagar ficam posteriores; requisições foram selecionadas na continuidade acima. [Escopo e evidências](erp-103-compras.md); [operação e revisão humana](../validacao/compras.md). Em 24/11/2026 o usuário declarou fechados pedido de compra e recebimento de materiais: aceite funcional registrado para essa primeira entrega e seus leiautes aprovados; as evoluções posteriores de Suprimentos permanecem no backlog.

## Decisão vigente — 23/11/2026

PCP/Sprint 07 adiado para uso operacional por decisão do usuário. Produção segue por OP direta e acompanhamento manual da execução; carteira, calendários, tempos e carga saem da navegação principal. Necessidades de produção serão refinadas quando os pedidos forem incorporados ao fluxo. Base técnica e dados preservados, sem aceite ou exclusão presumidos. Fonte: [Sprint 07](sprints/07-pcp-basico.md#decisão-vigente--23112026). Os registros de 18/11 abaixo são históricos.

## Estado consolidado — 18/11/2026

Sprint 07 organizada a pedido do usuário em 18/11: primeira fatia do ERP-101, carteira manual de demandas, calendários, tempos versionados, carga diária e liberação vinculada à OP. [Escopo/histórias](sprints/07-pcp-basico.md) e [regras de PCP](../dominio/pcp.md). Implementação autorizada na sequência pelo usuário e desenvolvida localmente; verificação técnica aprovada (29/29 testes), com validação humana pendente. Programação automática com capacidade finita e MRP temporal seguem posteriores, sem datas comprometidas.

Sprint 06: preparação técnica para demonstração concluída localmente em 18/11. O usuário informou que a empresa avaliará a proposta em fevereiro e delegou o fechamento técnico sem cenário de piloto definido. Candidato reproduzido `0.1.0-demo.1`, 27/27 testes, recuperação reconciliada, diagnóstico/drenagem e ensaios sintéticos aprovados. [Estado e evidências](sprints/06-piloto.md). Metas e aceite industrial seguem posteriores à avaliação, preservando a pendência de RPO.

Em 18/11, o usuário autorizou iniciar a [Sprint 05](sprints/05-resiliencia.md), agora implementada localmente e em validação. Estado e evidências estão nessa fonte. Sprints anteriores, integração e aceite humano continuam pendentes; não há liberação do piloto.

Continuidade Foundry de 18/11: políticas de dados configuráveis na matriz e pesquisas paginadas de seletores/produção entregues localmente, com testes e verificação visual. Usuário assumiu provisoriamente as definições junto ao cliente; prazos/fundamentos e perda aceitável de dados permanecem pendentes. Ver [matriz Foundry](alinhamento-foundry.md). Essa adequação antecedeu a autorização funcional da Sprint 05, sem fechar seu aceite.

Sprints 02/03 com entregas locais e aceites humanos pendentes. Sprint 04 em validação: fluxo por fase configurada, processadas/aprovadas/perdas, empenho, consumo real parcial, entrada parcial, bloqueio/aprovação quantitativa, conciliação de sobras e estornos. Recebimento de estoque 1:N também implementado localmente. Ver fontes das sprints e domínio para o alcance exato; os trechos datados abaixo preservam a evolução histórica.

Antes de autorizar a Sprint 05, o usuário autorizou a [adequação ao Foundry](alinhamento-foundry.md), preservando .NET/Blazor/Dapper. Base preservada em `codex/foundry-alignment`; a entrega seguinte está em `codex/sprint-05-resiliencia`, sem merge ou aceite presumido. A liberação do piloto continua pendente.

## Objetivo e Premissas

Entregar um piloto de apontamento industrial com estoque e rastreabilidade, seguindo os [critérios do primeiro incremento](../validacao/primeiro-incremento.md). Este é o primeiro marco do ERP, não a conclusão de todos os módulos.

Planejamento inicial em seis sprints de duas semanas. As doze semanas são uma hipótese de sequência, não compromisso de prazo: equipe, dedicação, volume de dados e disponibilidade da fábrica ainda não foram informados. Não há datas fixas nem estimativas em pontos. Refinar esforço e capacidade antes de iniciar cada sprint; dividir histórias grandes sem remover seus critérios de integridade.

A base técnica da Sprint 01 foi integrada à main pelo PR 1. A Sprint 02 está em andamento; ERP-022 e ERP-023 estão concluídas tecnicamente, e ERP-021 segue em validação humana administrativa, agora com gestão de contas/permissões e troca de senha implementadas localmente. Em 15/11/2026, o usuário autorizou continuar o desenvolvimento preservando as validações humanas pendentes. ERP-012 continua em validação industrial e ERP-013 em refinamento; os estados permanecem nos arquivos de origem, sem declarar conclusão indevida. Nenhuma homologação industrial está concluída.

## Sequência de Entregas

A Sprint 03 foi iniciada em 15/11/2026 por autorização do usuário, preservando os aceites humanos pendentes. A primeira fatia reúne entradas/saídas, saldos/extrato, concorrência e idempotência; transferências com expedição, trânsito, parciais, avarias e recusas seguem na ERP-035. O estado e as evidências de cada história permanecem na fonte da sprint. Início do desenvolvimento não significa fechamento/integração da Sprint 02 ou liberação de produção.

A ERP-033 tem entrega técnica local de reservas manuais, consumo/liberação e estornos parciais, em validação humana. O [manual operacional](../validacao/reuniao-inicial.md) explica conceitos, procedimentos e conferência, além de orientar demonstração e eventual início controlado somente dos cadastros. Não há liberação automática para outros computadores ou produção.

O escopo funcional da Sprint 03 foi implementado localmente em 15/11/2026 com a ERP-035: expedição, trânsito, recebimentos parciais, avarias/recusas, nova entrega e retorno com avaliação, completando também a idempotência dos comandos da ERP-034. ERP-031 a ERP-035 estão em validação, com build e testes PostgreSQL/HTTP aprovados. Aceite humano e integração continuam pendentes; a base de estoque está disponível para a evolução do módulo de produção da Sprint 04, sem liberação presumida para operação real.

Em 16/11/2026, o usuário solicitou evolução do cadastro de lote e confirmou início Liberado. Metadados, validade e interdição/liberação antecipam parte da ERP-044 nos fluxos de estoque, sem concluir essa história ou iniciar o fluxo produtivo. Estado e pendências na [Sprint 04](sprints/04-producao.md).

| Sprint | Objetivo | Dependência de entrada | Backlog e aceite |
| --- | --- | --- | --- |
| 01 | Base executável e prova de interface na fábrica | Acesso a um terminal e ambiente de desenvolvimento | [Fundação e descoberta](sprints/01-fundacao.md) |
| 02 | Empresa, identidade e cadastros mínimos | Base da 01 | [Acesso e cadastros](sprints/02-acesso-e-cadastros.md) |
| 03 | Estoque confiável, reservas e idempotência | Cadastros e acesso da 02 | [Estoque](sprints/03-estoque.md) |
| 04 | Apontamento completo com produção e genealogia | Contratos de estoque da 03 | [Produção](sprints/04-producao.md) |
| 05 | Entrega durável e resiliência do fluxo | Fluxo completo da 04 | [Integrações e resiliência](sprints/05-resiliencia.md) |
| 06 | Homologação e preparação do piloto | Evidências das anteriores | [Piloto](sprints/06-piloto.md) |
| 07 | Carteira de produção e base de capacidade — ERP-101 | Fluxo de produção/estoque existente | [PCP básico — adoção adiada](sprints/07-pcp-basico.md) |

A descoberta da Sprint 01 pode alterar as seguintes: rede incompatível com Blazor Server ou necessidade real de offline exige rever escopo e estimativas antes de continuar a interface. A segurança e os testes acompanham as entregas; a última sprint reúne a evidência operacional.

Para branches, commits e fechamento, consultar [Versionamento por sprint](versionamento.md).

## Como Executar e Atualizar

* Leia este índice e somente o arquivo da sprint em trabalho; cada arquivo aponta para as fontes técnicas necessárias.
* Cada item tem ID estável, dependências e aceite. O arquivo da sprint é a fonte de seu estado; não duplicar histórias em outros documentos.
* Estados: Planejado → Em andamento → Em validação → Concluído. Use Bloqueado quando faltar uma dependência, registrando motivo e condição de desbloqueio.
* Antes de começar, registrar responsável, capacidade, escopo selecionado e datas reais no arquivo da sprint. Limitar trabalho simultâneo e concluir uma história antes de abrir outra quando possível.
* Concluído exige aceite demonstrado, verificações pertinentes aprovadas, documentação atualizada e referência à evidência (teste, execução de CI, captura ou relatório). Não marcar concluído apenas por existir código.
* Registrar decisões de negócio na fonte de domínio correspondente. O backlog referencia as decisões; não redefine a arquitetura.
* No fechamento, registrar itens concluídos, evidências, pendências e riscos. Itens incompletos mantêm ID e estado e recebem nova alocação explícita, sem serem presumidos concluídos.

## Backlog Posterior ao Piloto

Ordem candidata, sujeita ao levantamento com a fábrica. Esses itens não foram comprometidos nas seis sprints iniciais. A primeira fatia do ERP-101 foi selecionada para a Sprint 07; as demais continuam exigindo refinamento antes de receber escopo/datas.

| ID | Épico | Refinamento necessário |
| --- | --- | --- |
| ERP-101 | PCP ampliado | Primeira fatia na [Sprint 07](sprints/07-pcp-basico.md): carteira, calendário, tempos e carga diária; sequenciamento automático, MRP temporal e replanejamento posteriores. [Domínio de PCP](../dominio/pcp.md) |
| ERP-102 | Qualidade completa | Planos de inspeção, amostragem, não conformidade e destinação |
| ERP-103 | Compras e suprimentos | Requisição, cotação, pedido, aprovação e recebimento |
| ERP-104 | Financeiro | Contas a pagar/receber, caixa, conciliação, centros de custo e regras de integração; [levantamento financeiro gerencial](financeiro-gerencial.md) inclui resultados, orçamento, forecast e painel |
| ERP-105 | Custos industriais | Materiais, perdas, mão de obra, rateios e fechamento; dependências de margens e ponto de equilíbrio no [levantamento gerencial](financeiro-gerencial.md) |
| ERP-106 | Integrações físicas e externas | Protocolos de coletores, balanças e CLPs; contratos, simuladores e disponibilidade dos equipamentos |
| ERP-107 | Fiscal, contábil e requisitos locais | Confirmar escopo, obrigações e integração com os sistemas responsáveis; avaliar a [Calculadora de Tributos da Receita Federal](#calculadora-de-tributos-da-receita-federal--referência-futura-27112026) |
| ERP-108 | Migração de dados | Fontes, qualidade, reconciliação e estratégia de corte |
| ERP-109 | Offline e expansão de capacidade | Justificar por medições do piloto; sincronização e conflitos se houver requisito offline |

## Calculadora de Tributos da Receita Federal — referência futura, 27/11/2026

**Registro solicitado pelo usuário em 27/11/2026 para retomada na ERP-107**, quando forem refinados fiscal e faturamento. Avaliar a Calculadora de Tributos oficial como alternativa para cálculo da Reforma Tributária do Consumo. Esta referência não inicia implementação, define fornecedor/motor definitivo ou antecipa tributos no escopo atual de Compras.

Possíveis aplicações no OFIR:

* Vendas/faturamento: cálculo tributário antes da emissão do documento fiscal.
* Compras: apoio à conferência tributária das entradas, conforme regime e enquadramento da operação.
* Rastreabilidade: preservar entradas, resultados, memória de cálculo e versões do motor/tabelas utilizadas, para explicar e reproduzir o cálculo histórico.

Referências oficiais: [calculadora do regime regular](https://github.com/ReceitaFederal/calculadora-rtc-regime-regular), com CBS, IBS e Imposto Seletivo, consulta de tabelas e geração/validação dos grupos tributários de XML; [calculadora do Simples Nacional](https://github.com/ReceitaFederal/calculadora-rtc-simples-nacional), com CBS/IBS; e [publicação da Receita Federal](https://www.gov.br/receitafederal/pt-br/assuntos/noticias/2026/novembro/receita-federal-publica-primeiro-codigo-fonte-aberto-no-github-e-amplia-transparencia-da-reforma-tributaria). A [licença MIT](https://github.com/ReceitaFederal/calculadora-rtc-regime-regular/blob/main/LICENSE) permite uso comercial, preservando seus avisos e condições; conferir a licença da versão escolhida na avaliação.

**Hipótese técnica a avaliar:** consumir a API HTTP do motor oficial como serviço separado, com possibilidade de execução local, mantendo C#/.NET no OFIR. Ao retomar, verificar versão/cobertura vigentes, atualização das tabelas, operação e disponibilidade, enquadramentos/dados fiscais necessários e cenários representativos validados com o responsável fiscal. A integração completa de emissão/autorização de notas e as obrigações não cobertas pelo motor precisam de escopo próprio. Pedidos de venda/PCP e demais prioridades preservam as decisões existentes, sem sprint ou data de implantação comprometidas.

## Cobertura do Primeiro Incremento

| Critério de validação | Histórias que produzem a evidência |
| --- | --- |
| 1 — Sucesso e rollback integral | ERP-031, ERP-042 |
| 2 — Concorrência e reservas | ERP-032, ERP-033 |
| 3 — Reenvio e conflito | ERP-034, ERP-052 |
| 4 — Isolamento entre empresas | ERP-021, ERP-022, ERP-034 |
| 5 — Estorno rastreável | ERP-033, ERP-043 |
| 6 — Commit incerto e reconexão | ERP-012, ERP-052 |
| 7 — Outbox e reprocessamento | ERP-041, ERP-051 |
| 8 — Migrations e restauração | ERP-011, ERP-061 |

A homologação ERP-063 reúne todas essas evidências e decide a liberação do piloto.

## Incremento autorizado: parceiros e origem — 16/11/2026

Implementação local do cadastro mínimo de parceiros, fabricante estruturado do lote e fornecedor/documento na entrada, conforme [escopo](../dominio/parceiros.md). Não representa entrega de compras, fiscal ou financeiro, nem aceite de sprint. Validar operação humana junto às pendências existentes.

Evolução autorizada na sequência: PF/PJ e identificação fiscal opcional, com validação de CPF/CNPJ numérico/alfanumérico, unicidade empresarial e preservação de vínculos. Cadastros anteriores exigem conferência explícita do tipo. Escopo e tratamento dos dados em [parceiros](../dominio/parceiros.md#evolução-pfpj--16112026); aceite humano continua pendente.

Também acrescentado tipo operacional do produto (MP, PI, PA, MC, EM, RV, OT), consulta e filtro, conforme [cadastros](../dominio/cadastros.md#tipo-do-produto--16112026). Não representa implementação de produção, classificação fiscal ou aceite de sprint.


## Sprint 04 autorizada — 16/11/2026

Usuário autorizou início e desenvolvimento sequencial com revisão humana completa ao final, conforme a [Sprint 04](sprints/04-producao.md). Primeiro fluxo interno de produção implementado localmente e em validação: fases/postos, composição/roteiro, ordem preservada, responsáveis, apontamento parcial sequencial, estoque/genealogia/outbox na fase final e estorno. Convenções e limites em [produção](../dominio/producao.md); [manual e roteiro de revisão](../validacao/producao.md). Não presumir aceites ou integração das sprints anteriores nem fechamento da Sprint 04.
