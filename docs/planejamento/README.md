# Backlog e Sprints — OFIR ERP

## Objetivo e Premissas

Entregar um piloto de apontamento industrial com estoque e rastreabilidade, seguindo os [critérios do primeiro incremento](../validacao/primeiro-incremento.md). Este é o primeiro marco do ERP, não a conclusão de todos os módulos.

Planejamento inicial em seis sprints de duas semanas. As doze semanas são uma hipótese de sequência, não compromisso de prazo: equipe, dedicação, volume de dados e disponibilidade da fábrica ainda não foram informados. Não há datas fixas nem estimativas em pontos. Refinar esforço e capacidade antes de iniciar cada sprint; dividir histórias grandes sem remover seus critérios de integridade.

A base técnica da Sprint 01 foi integrada à main pelo PR 1. A Sprint 02 está em andamento; ERP-022 e ERP-023 estão concluídas tecnicamente, e ERP-021 segue em validação administrativa. ERP-012 continua em validação industrial e ERP-013 em refinamento; os estados permanecem nos arquivos de origem, sem declarar conclusão indevida. Nenhuma homologação industrial está concluída.

## Sequência de Entregas

| Sprint | Objetivo | Dependência de entrada | Backlog e aceite |
| --- | --- | --- | --- |
| 01 | Base executável e prova de interface na fábrica | Acesso a um terminal e ambiente de desenvolvimento | [Fundação e descoberta](sprints/01-fundacao.md) |
| 02 | Empresa, identidade e cadastros mínimos | Base da 01 | [Acesso e cadastros](sprints/02-acesso-e-cadastros.md) |
| 03 | Estoque confiável, reservas e idempotência | Cadastros e acesso da 02 | [Estoque](sprints/03-estoque.md) |
| 04 | Apontamento completo com produção e genealogia | Contratos de estoque da 03 | [Produção](sprints/04-producao.md) |
| 05 | Entrega durável e resiliência do fluxo | Fluxo completo da 04 | [Integrações e resiliência](sprints/05-resiliencia.md) |
| 06 | Homologação e preparação do piloto | Evidências das anteriores | [Piloto](sprints/06-piloto.md) |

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

Ordem candidata, sujeita ao levantamento com a fábrica. Esses itens não estão comprometidos nas seis sprints e precisam ser refinados antes de receber datas.

| ID | Épico | Refinamento necessário |
| --- | --- | --- |
| ERP-101 | PCP ampliado | Roteiros, capacidade, calendário, sequenciamento, MRP e replanejamento |
| ERP-102 | Qualidade completa | Planos de inspeção, amostragem, não conformidade e destinação |
| ERP-103 | Compras e suprimentos | Requisição, cotação, pedido, aprovação e recebimento |
| ERP-104 | Financeiro | Contas a pagar/receber, caixa, conciliação, centros de custo e regras de integração |
| ERP-105 | Custos industriais | Materiais, perdas, mão de obra, rateios e fechamento |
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
