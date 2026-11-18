# Sprint 06 — Homologação e Piloto

**Estado:** Planejada · **Duração proposta:** 2 semanas · **Responsável/datas:** a definir antes do início.

**Objetivo:** comprovar recuperação, capacidade e operação antes de liberar uso controlado.

**Consultar:** [operação](../../operacao/implantacao-e-recuperacao.md), [critérios de validação](../../validacao/primeiro-incremento.md), [segurança](../../arquitetura/seguranca.md).

| ID / estado | Entrega | Dependência | Critério de aceite |
| --- | --- | --- | --- |
| ERP-061 · Planejado | Deploy reproduzível, backup e restauração | ERP-011, ERP-013; migrations das sprints anteriores | Homologação recebe artefato versionado e migrations exclusivas; credenciais separadas; backup restaura em ambiente separado com reconciliação; RPO/RTO medidos atendem às metas definidas; plano de recuperação documentado. |
| ERP-062 · Planejado | Saúde, métricas e verificação de capacidade | ERP-013, ERP-051, ERP-052 | Readiness/liveness, correlação, alertas e encerramento exercitados; carga representativa atende às metas acordadas; registrar hardware, volume, concorrência e resultados; falhas têm responsável e procedimento. |
| ERP-063 · Planejado | Homologação do fluxo e decisão de liberação | ERP-043, ERP-044, ERP-053, ERP-061, ERP-062 | Oito critérios do primeiro incremento têm evidência vinculada e aceite do responsável do negócio; bloqueadores resolvidos; roteiro operacional, treinamento e escopo do piloto registrados. |

**Saída:** decisão documentada de liberar ou adiar o piloto. Publicação/entrada em produção só ocorre após autorização explícita da operação responsável; terminar a sprint não significa liberação automática. Escopo do piloto identifica empresa, usuários, terminal e cenário habilitados.

Na ERP-063, a liberação com dados pessoais reais inclui evidência dos [critérios de privacidade](../../arquitetura/privacidade.md#estado-e-critérios-de-evolução), conforme a validação do primeiro incremento. Este requisito não declara essas capacidades implementadas.
