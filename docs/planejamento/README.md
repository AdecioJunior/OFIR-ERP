# Backlog e Sprints — OFIR ERP

## Estado consolidado — 18/11/2026

Sprint 07 organizada a pedido do usuário em 18/11: primeira fatia do ERP-101, carteira manual de demandas, calendários, tempos versionados, carga diária e liberação vinculada à OP. [Escopo/histórias](sprints/07-pcp-basico.md) e [regras planejadas](../dominio/pcp.md). Estado planejado; implementação ainda não iniciada. Programação automática com capacidade finita e MRP temporal seguem posteriores, sem datas comprometidas.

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
| 07 | Carteira de produção e base de capacidade — ERP-101 | Fluxo de produção/estoque existente | [PCP básico — planejada](sprints/07-pcp-basico.md) |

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
| ERP-101 | PCP ampliado | Primeira fatia na [Sprint 07](sprints/07-pcp-basico.md): carteira, calendário, tempos e carga diária; sequenciamento automático, MRP temporal e replanejamento posteriores. [Domínio planejado](../dominio/pcp.md) |
| ERP-102 | Qualidade completa | Planos de inspeção, amostragem, não conformidade e destinação |
| ERP-103 | Compras e suprimentos | Requisição, cotação, pedido, aprovação e recebimento |
| ERP-104 | Financeiro | Contas a pagar/receber, caixa, conciliação, centros de custo e regras de integração; [levantamento financeiro gerencial](financeiro-gerencial.md) inclui resultados, orçamento, forecast e painel |
| ERP-105 | Custos industriais | Materiais, perdas, mão de obra, rateios e fechamento; dependências de margens e ponto de equilíbrio no [levantamento gerencial](financeiro-gerencial.md) |
| ERP-106 | Integrações físicas e externas | Protocolos de coletores, balanças e CLPs; contratos, simuladores e disponibilidade dos equipamentos |
| ERP-107 | Fiscal, contábil e requisitos locais | Confirmar escopo, obrigações e integração com os sistemas responsáveis |
| ERP-108 | Migração de dados | Fontes, qualidade, reconciliação e estratégia de corte |
| ERP-109 | Offline e expansão de capacidade | Justificar por medições do piloto; sincronização e conflitos se houver requisito offline |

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
