# Documentação do OFIR ERP

Consulte apenas os assuntos envolvidos na tarefa. Cadastros, estoque e produção por OP direta tiveram aceite funcional em 23/11/2026; pedido de compra e recebimento foram declarados fechados pelo usuário em 24/11/2026. O estado consolidado e as evidências estão no planejamento; não presumir conclusão pelo código existente.

| Quando consultar | Fonte principal |
| --- | --- |
| Adequação ao Foundry e decisões da stack preservada | [Adequação](planejamento/alinhamento-foundry.md) e [ADR-001](adr/ADR-001-stack-e-perfil-foundry.md) |
| Logs, métricas, configuração e contrato HTTP interno | [Diagnóstico e contratos](arquitetura/diagnostico-e-contratos.md) |
| Worker de eventos, resultado incerto, API bearer e simulador | [Integrações e recuperação](arquitetura/integracoes-e-resiliencia.md) e [revisão](validacao/integracoes-e-resiliencia.md) |
| Candidato de demonstração, carga, alertas, drenagem e decisão de uso real | [Operação da demonstração](operacao/demonstracao-e-qualificacao.md) e [roteiro/decisão](validacao/demonstracao-e-piloto.md) |
| Medida de restauração e decisões de retenção | [Ensaio](operacao/ensaio-recuperacao.md) e [quadro de privacidade](validacao/decisoes-de-privacidade.md) |
| Prioridades, sprints, dependências e estado das entregas | [Planejamento](planejamento/README.md) |
| Stack, host, fronteiras entre módulos, eventos e outbox | [Visão geral](arquitetura/visao-geral.md) |
| Conexões, SQL, transações, concorrência técnica e reenvios | [Dados e transações](arquitetura/dados-e-transacoes.md) |
| Telas, Blazor, MudBlazor e terminais da fábrica | [Interface](arquitetura/interface.md) |
| Organização de empresas, matriz, filiais e unidades | [Empresas e filiais — levantamento](dominio/empresas-e-filiais.md) |
| Fases, roteiros, postos e terceirização na produção | [Produção — definições e pendências](dominio/producao.md) |
| Demandas, calendários, tempos e capacidade prevista do PCP | [PCP — uso adiado, base preservada](dominio/pcp.md) e [Sprint 07](planejamento/sprints/07-pcp-basico.md) |
| Manter empresa/filiais, unidades, produtos, depósitos, endereços e lotes | [Cadastros persistentes](dominio/cadastros.md) |
| Saldos, reservas, baixas, estornos e genealogia | [Estoque](dominio/estoque.md) |
| Requisições internas, cotações/propostas, pedidos de compra, recebimentos vinculados e saldo do fornecedor | [Compras](dominio/compras.md), [ERP-103](planejamento/erp-103-compras.md) e [manual/revisão](validacao/compras.md) |
| Autenticação, permissões, empresas e auditoria | [Segurança](arquitetura/seguranca.md) |
| Dados pessoais, LGPD, retenção e evolução dos cadastros | [Privacidade e LGPD](arquitetura/privacidade.md) |
| Setup, execução e testes no computador local | [Ambiente local](operacao/ambiente-local.md) |
| Deploy, migrations, backups, saúde e monitoramento | [Implantação e recuperação](operacao/implantacao-e-recuperacao.md) |
| Escopo e evidências para aceitar o primeiro fluxo completo | [Primeiro incremento](validacao/primeiro-incremento.md) |
| Aceite humano de login, permissões e cadastros locais | [Acesso e cadastros](validacao/acesso-e-cadastros.md) |
| Aceite humano de entradas, reservas, estornos e consultas de estoque | [Estoque](validacao/estoque.md) |
| Uso e treinamento: conceitos, procedimentos e conferência de cadastros/estoque | [Manual operacional](validacao/reuniao-inicial.md) |

## Manutenção e Contexto

* Cada assunto tem uma fonte principal. Atualize-a e use links nos demais documentos, em vez de copiar regras e exemplos.
* Comece pela fonte correspondente à tarefa; siga referências adicionais quando a mudança afetar seus contratos ou invariantes. Não leia toda a árvore por padrão.
* Para localizar um detalhe, pesquise por título ou termo com `rg -n` e leia o trecho relevante. Uma revisão arquitetural completa pode exigir vários documentos.
* Novos módulos ganham documentos quando suas regras forem definidas. A documentação atual não especifica integralmente PCP, compras, financeiro ou qualidade.
* Skills serão criadas para procedimentos repetíveis validados na implementação, com instruções curtas e referências a estas fontes. O conteúdo técnico não deve ser copiado integralmente para uma skill.

## Referências Técnicas

Consultadas na revisão de 13/11/2026. A reorganização preserva as decisões dessa revisão.

* [.NET — política oficial de suporte](https://dotnet.microsoft.com/en-us/platform/support/policy).
* [PostgreSQL — versões e suporte](https://www.postgresql.org/support/versioning/).
* [PostgreSQL — bloqueios explícitos e deadlocks](https://www.postgresql.org/docs/18/explicit-locking.html).
* [ASP.NET Core — modos de renderização do Blazor](https://learn.microsoft.com/en-us/aspnet/core/blazor/components/render-modes?view=aspnetcore-10.0).
* [AWS — padrão Transactional Outbox](https://docs.aws.amazon.com/prescriptive-guidance/latest/cloud-design-patterns/transactional-outbox.html).

Parceiros comerciais, papéis de fornecedor/fabricante e vínculos de origem têm fonte principal em [Parceiros](dominio/parceiros.md).

* [Produção — operação e roteiro de revisão da Sprint 04](validacao/producao.md).
* [Auditoria do OFIR frente ao Foundry — relatório Draft de 17/11/2026](validacao/auditoria-foundry-2026-11-17.md).
