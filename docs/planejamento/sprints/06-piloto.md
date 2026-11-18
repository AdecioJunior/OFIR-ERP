# Sprint 06 — Homologação e Piloto

**Estado:** Em implementação · **Início autorizado:** 18/11/2026 · **Implementação:** Codex · **Revisão/aceite:** usuário e operação responsável, pendentes · **Prazo:** não comprometido.

**Objetivo:** comprovar recuperação, capacidade e operação antes de liberar uso controlado.

**Consultar:** [operação](../../operacao/implantacao-e-recuperacao.md), [critérios de validação](../../validacao/primeiro-incremento.md), [segurança](../../arquitetura/seguranca.md).

| ID / estado | Entrega | Dependência | Critério de aceite |
| --- | --- | --- | --- |
| ERP-061 · Em implementação | Deploy reproduzível, backup e restauração | ERP-011, ERP-013; migrations das sprints anteriores | Homologação recebe artefato versionado e migrations exclusivas; credenciais separadas; backup restaura em ambiente separado com reconciliação; RPO/RTO medidos atendem às metas definidas; plano de recuperação documentado. |
| ERP-062 · Em implementação | Saúde, métricas e verificação de capacidade | ERP-013, ERP-051, ERP-052 | Readiness/liveness, correlação, alertas e encerramento exercitados; carga representativa atende às metas acordadas; registrar hardware, volume, concorrência e resultados; falhas têm responsável e procedimento. |
| ERP-063 · Em implementação | Homologação do fluxo e decisão de liberação | ERP-043, ERP-044, ERP-053, ERP-061, ERP-062 | Oito critérios do primeiro incremento têm evidência vinculada e aceite do responsável do negócio; bloqueadores resolvidos; roteiro operacional, treinamento e escopo do piloto registrados. |

**Saída:** decisão documentada de liberar ou adiar o piloto. Publicação/entrada em produção só ocorre após autorização explícita da operação responsável; terminar a sprint não significa liberação automática. Escopo do piloto identifica empresa, usuários, terminal e cenário habilitados.

Na ERP-063, a liberação com dados pessoais reais inclui evidência dos [critérios de privacidade](../../arquitetura/privacidade.md#estado-e-critérios-de-evolução), conforme a validação do primeiro incremento. Este requisito não declara essas capacidades implementadas.

## Escopo de execução autorizado

Orientação recebida durante a execução: a empresa avaliará a proposta em fevereiro; o usuário ainda não tem cenário de operação e delegou o fechamento técnico. O marco atual passa a ser **versão pronta para demonstração e avaliação**, com ensaios sintéticos de referência escolhidos pela implementação. Não exigir informações ainda inexistentes para concluir essa preparação. Homologação industrial, metas contratuais e autorização de uso real permanecem posteriores à avaliação da empresa.

Preparar e verificar artefato local, banco de homologação descartável, migração exclusiva, reconciliação da restauração, diagnóstico e carga sintética. Preservar o banco de uso e os aceites anteriores. Não publicar em produção nem aprovar o piloto pelo próprio relatório. RPO permanece pendente por decisão anterior do usuário; RTO, carga/metas representativas, terminais/rede, responsáveis operacionais e aceite do negócio devem ser registrados sem inventar valores aprovados. Ausências aparecem como bloqueadores da liberação, não como impedimento ao trabalho técnico local.
