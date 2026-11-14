# Sprint 01 — Fundação e Descoberta

**Estado:** Entrega técnica integrada; pendências reprogramadas · **Duração proposta:** 2 semanas · **Execução técnica:** Codex com o usuário · **Início:** 13/11/2026 · **Término:** a definir.

**Objetivo:** executar o host e reduzir os riscos de plataforma e operação na fábrica.

**Consultar:** [visão geral](../../arquitetura/visao-geral.md), [interface](../../arquitetura/interface.md), [operação](../../operacao/implantacao-e-recuperacao.md).

| ID / estado | Entrega | Dependência | Critério de aceite |
| --- | --- | --- | --- |
| ERP-011 · Concluído | Solução modular, host, PostgreSQL local em banco exclusivo, DbUp e CI inicial | Ambiente de desenvolvimento | Checkout limpo restaura e compila; versões fixadas; migrations criam banco vazio e reaplicação não duplica scripts; CI executa verificação básica e regra de dependências modulares; comandos reais documentados. |
| ERP-012 · Em validação | Protótipo Blazor/MudBlazor em terminal real | ERP-011; acesso à fábrica | Formulário demonstra entrada de dados, validação e reconexão; registrar rede, dispositivo e latência observada; classificar necessidade offline e decidir viabilidade antes de ampliar a UI. |
| ERP-013 · Em andamento | Refinamento do piloto com a operação | Disponibilidade dos responsáveis do negócio | Definir um cenário de ordem/apontamento, regras de perdas, lotes, unidades, qualidade mínima e reservas; registrar decisões nas fontes de domínio; identificar usuário de aceite, carga esperada e metas de latência, RPO e RTO. |

**Saída:** demonstração do host, decisão sobre rede/interface e cenário de negócio definido para as próximas sprints. Falta de acesso ao terminal ou ao negócio é bloqueio explícito, não aceite presumido.

## Registro de Preparação — 13/11/2026

* Ambiente local obrigatório, sem Docker, conforme [decisão operacional](../../operacao/implantacao-e-recuperacao.md#desenvolvimento-local).
* SDK, build Release e endpoints HTTP verificados; detalhes no [diagnóstico local](../../operacao/ambiente-local.md). Solução modular, banco exclusivo, migrations e dois testes implementados e verificados localmente. ERP-011 concluída com [CI aprovada](https://github.com/AdecioJunior/OFIR-ERP/actions/runs/43477667889), incluindo checkout limpo, restore bloqueado, build e testes no PostgreSQL 18 nativo do Linux. Código validado: `6d81ca4`.
* ERP-012: usuário informou não ter tablet por enquanto. Desenvolver protótipo no navegador do computador; aceite de dispositivo/rede reais permanece pendente. Não presumir validação industrial a partir do teste local.
* ERP-013: cenário do piloto, responsável pelo aceite e metas operacionais aguardam definição com o usuário.
## ERP-012 — 14/11/2026

Protótipo local implementado e verificado no navegador: campos obrigatórios, quantidade positiva, simulação sem persistência, medição de conexão e recuperação após reinício do host. [Evidências e roteiro industrial](../../validacao/prototipo-apontamento.md). Aceite na rede/dispositivo da fábrica permanece pendente; a história não está concluída.

## Consolidação do Apontamento — 14/11/2026

Fases, postos cadastrados por unidade, versão de roteiro, sequência e execução interna/terceirizada definidos em [produção](../../dominio/producao.md). ERP-012 adaptada com combos e catálogo fictício somente leitura. ERP-013 segue em andamento: organização real das filiais, regras de liberação/quantidade e responsável pelo aceite ainda pendentes. Não confundir definição de escopo e protótipo com cadastro funcional ou conclusão da Sprint 04.

## Transição para Sprint 02 — 14/11/2026

Base técnica integrada na main pelo [PR 1](https://github.com/AdecioJunior/OFIR-ERP/pull/1), com CI aprovada no código da entrega. ERP-012 continua em validação, com aceite industrial previsto para a homologação do piloto. ERP-013 segue em refinamento conforme os requisitos necessários às próximas histórias. Não foi criada tag de sprint concluída e nenhuma validação industrial foi presumida. Avanço à Sprint 02 autorizado pelo usuário.
