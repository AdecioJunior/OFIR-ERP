# Sprint 06 — Homologação e Piloto

**Estado:** Preparação técnica da demonstração concluída; validação industrial posterior · **Início autorizado:** 18/11/2026 · **Implementação:** Codex · **Revisão/aceite de uso real:** usuário/empresa, posteriores à avaliação da proposta · **Prazo:** não comprometido.

**Objetivo:** comprovar recuperação, capacidade e operação antes de liberar uso controlado.

**Direção reafirmada em 27/11/2026:** a empresa piloto ainda não deu aceite formal. O usuário orientou continuar o desenvolvimento funcional, atualmente em Compras, para dispor de uma entrega quando houver esse aceite. Não tratar sua ausência como bloqueio do desenvolvimento local nem converter o aceite funcional do usuário em homologação industrial. Permanecem os marcos de avaliação, metas e autorização operacional abaixo.

**Consultar:** [operação](../../operacao/implantacao-e-recuperacao.md), [critérios de validação](../../validacao/primeiro-incremento.md), [segurança](../../arquitetura/seguranca.md).

| ID / estado | Entrega | Dependência | Critério de aceite |
| --- | --- | --- | --- |
| ERP-061 · Preparação local concluída; metas reais posteriores | Deploy reproduzível, backup e restauração | ERP-011, ERP-013; migrations das sprints anteriores | Homologação recebe artefato versionado e migrations exclusivas; credenciais separadas; backup restaura em ambiente separado com reconciliação; RPO/RTO medidos atendem às metas definidas; plano de recuperação documentado. |
| ERP-062 · Ensaios locais concluídos; metas reais posteriores | Saúde, métricas e verificação de capacidade | ERP-013, ERP-051, ERP-052 | Readiness/liveness, correlação, alertas e encerramento exercitados; carga representativa atende às metas acordadas; registrar hardware, volume, concorrência e resultados; falhas têm responsável e procedimento. |
| ERP-063 · Demonstração preparada; aceite industrial posterior | Homologação do fluxo e decisão de liberação | ERP-043, ERP-044, ERP-053, ERP-061, ERP-062 | Oito critérios do primeiro incremento têm evidência vinculada e aceite do responsável do negócio; bloqueadores resolvidos; roteiro operacional, treinamento e escopo do piloto registrados. |

**Saída:** decisão documentada de liberar ou adiar o piloto. Publicação/entrada em produção só ocorre após autorização explícita da operação responsável; terminar a sprint não significa liberação automática. Escopo do piloto identifica empresa, usuários, terminal e cenário habilitados.

Na ERP-063, a liberação com dados pessoais reais inclui evidência dos [critérios de privacidade](../../arquitetura/privacidade.md#estado-e-critérios-de-evolução), conforme a validação do primeiro incremento. Este requisito não declara essas capacidades implementadas.

## Escopo de execução autorizado

Orientação recebida durante a execução: a empresa avaliará a proposta em fevereiro; o usuário ainda não tem cenário de operação e delegou o fechamento técnico. O marco atual passa a ser **versão pronta para demonstração e avaliação**, com ensaios sintéticos de referência escolhidos pela implementação. Não exigir informações ainda inexistentes para concluir essa preparação. Homologação industrial, metas contratuais e autorização de uso real permanecem posteriores à avaliação da empresa.

Preparar e verificar artefato local, banco de homologação descartável, migração exclusiva, reconciliação da restauração, diagnóstico e carga sintética. Preservar o banco de uso e os aceites anteriores. Não publicar em produção nem aprovar o piloto pelo próprio relatório. RPO permanece pendente por decisão anterior do usuário; RTO, carga/metas representativas, terminais/rede, responsáveis operacionais e aceite do negócio devem ser registrados sem inventar valores aprovados. Ausências aparecem como bloqueadores da liberação, não como impedimento ao trabalho técnico local.

## Evidência de fechamento do marco técnico — 18/11/2026

Base executável: commit `89ee12b37e39889c4adbc55e68bec81fbd3c991a`, versão `0.1.0-demo.1`, árvore limpa. Dois builds produziram ZIPs idênticos, SHA-256 `442b7bf849d6b50510a334dd18d03866a62a58ac0904da1142432fe66a085a11`. Entrega local em `output/releases/OFIR-0.1.0-demo.1.zip`, com manifesto e checksum ao lado; 173 arquivos verificados e 22 migrations embarcadas. Pacote alterado ou com arquivo extra foi recusado. Dados, chaves e credenciais ficam fora do pacote. Isso é candidato de demonstração, sem tag/release ou merge produtivo.

Build Release sem avisos/erros; **27/27 testes aprovados contra o host publicado do commit limpo**, aproximadamente **3 min 45 s**. Registro `output/sprint06/test-results/sprint06-final-clean.trx`. Inclui arquitetura, permissões, saldo/reservas, rollback, qualidade, idempotência, resposta perdida/outbox e detecção de divergências físicas, de reservas e de qualidade na restauração. Dependências transitivas sem vulnerabilidades reportadas na consulta local. Workflow de CI preparado para publicar/verificar/testar/qualificar o candidato; execução remota não foi alegada.

Qualificador publicado criou/removou banco exclusivo; exclusão mútua e reaplicação das migrations aprovadas. Exercitou 502 produtos e 10 operadores sintéticos, com estágios de 1/5/10 concorrentes, **80 apontamentos**, **16 reenvios sem efeito duplicado** e 16 conflitos esperados. Resultado: sem divergência de físico/reservas/qualidade. Indisponibilidade desse banco manteve live=200 e ready=503; voltou a ficar pronto. Drenagem rejeitou novas requisições com correlação, preservou uma operação já em andamento e encerrou normalmente. Mesmo pacote iniciou em Production/HTTPS com certificado efêmero validado por pin; integração de desenvolvimento permaneceu desabilitada nesse smoke.

| Operadores concorrentes | Ordens no estágio | Requisições/s | p95 do apontamento (ms) |
| --- | --- | --- | --- |
| 1 | 5 | 15,92 | 177,32 |
| 5 | 25 | 108,56 | 123,88 |
| 10 | 50 | 122,87 | 291,13 |

Referência pequena em Windows 10.0.19045, .NET 10.0.14/PostgreSQL 18.3, quatro processadores lógicos disponíveis ao processo e aproximadamente 15,9 GiB disponíveis ao GC. Aplicação/banco na mesma máquina; consulta/início/apontamento/reenvio/conflito incluídos, preparação fora da janela. HTTP loopback em Development; HTTPS verificado separadamente. A primeira amostra inclui aquecimento. Não são metas, capacidade sustentada ou medição da rede/terminal do cliente. Detalhes p50/p95/p99 e ambiente em `output/sprint06/qualification.json`; snapshot agregado em `operations.json` e reprodução em `reproducibility.json`.

Recuperação pelo executável publicado aprovada: **51 tabelas/341 registros, 1,80 s** para restaurar/conferir, assinaturas iguais e reconciliação zero. Relatório privado `.local/backups/ofir_dev_a160140812044d4cbf8e14b7481ac0c0.json`. Cópia anterior à 022 também aprovada: 51/340, 2,03 s. Comparação dos hashes das tabelas mostrou mudança somente em `public.schemaversions`; dados operacionais preservados. Banco de restauração removido. Medição não define RPO/RTO ou inclui nova máquina/transporte/chaves.

OFIR local atualizado, prontidão HTTP 200 e Check operacional sem alertas. Diagnóstico/drenagem usam chave privada própria, loopback e HTTPS fora de Development; contadores Npgsql e dimensões conferidos, sem string de conexão. Sem envio de alertas a terceiros ou agendamento implícito. Roteiro, incidentes, atualização/recuperação e matriz dos oito critérios em [operação](../../operacao/demonstracao-e-qualificacao.md) e [demonstração/decisão](../../validacao/demonstracao-e-piloto.md).

**Decisão do marco atual:** versão preparada para demonstração e avaliação da proposta. Uso industrial, metas/infraestrutura/dados pessoais do cliente, revisão/integração remota e aceite do negócio permanecem posteriores à avaliação. A pendência de RPO foi preservada; nenhuma assinatura ou aprovação produtiva foi gerada pelo ensaio.
