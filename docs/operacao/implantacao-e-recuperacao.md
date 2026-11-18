# Implantação e Recuperação

Sprint 06: [pacote verificável, qualificação, alertas e encerramento](demonstracao-e-qualificacao.md). Foco atual autorizado é demonstração/avaliação da proposta em fevereiro. Preparação técnica não presume liberação industrial. A restauração confere também reconciliação física, reservas/empenhos e qualidade, sem reparo automático. RPO permanece pendente; amostras de carga e recuperação são referências locais, sem meta contratual aprovada.

Para a Sprint 05, seguir a [configuração de integração e entrega](../arquitetura/integracoes-e-resiliencia.md). Fora de Development, usar emissor OIDC HTTPS e audiência própria; não usar as chaves locais de simulação. Worker permanece desativado por padrão; ativação atual entrega somente ao simulador local. Retomada por reivindicação vencida e histórico não substituem backup: preservar outbox, tentativas, recebimentos/deduplicação e perfis na restauração consistente. Não apagar recebimentos para “reenviar” eventos. Migrações aditivas 020/021 exigem cópia e verificação de restauração. RPO e metas de recuperação continuam sem definição aprovada.

Dados reais exigem aplicar os [requisitos de privacidade](../arquitetura/privacidade.md#cópias-auditoria-e-operação), incluindo expiração de cópias e reaplicação de destinações/restrições após restauração antes de liberar acesso. A escolha de hospedagem não substitui esses controles.

* **Topologia Inicial:** Uma instância do host como serviço com reinício supervisionado e PostgreSQL persistente, que pode ficar em outro servidor. Falhas do host afetam todos os módulos. Múltiplas instâncias exigem revisar afinidade de sessões Blazor, chaves de proteção de dados compartilhadas e coordenação dos workers.
* **Migrations:** DbUp executa scripts ordenados em etapa exclusiva do deploy antes de liberar tráfego, com histórico e exclusão mútua entre deploys. Não executar migrations concorrentes na inicialização de cada host. Scripts aplicados não são editados. Alterações destrutivas exigem migração de dados e plano de recuperação validado.
* **Recuperação:** Backups automatizados, protegidos e fora do servidor principal, com retenção definida. Quando a perda máxima tolerada exigir recuperação entre backups, habilitar arquivamento de WAL e PITR. RPO (perda máxima de dados) e RTO (tempo máximo de recuperação) são definidos com a operação antes da produção, comprovados por restauração em ambiente separado e revalidados periodicamente.
* **Observabilidade:** Logs estruturados com correlação, sem segredos. Medir duração e falhas dos casos de uso, espera de locks, deadlocks, uso do pool, circuitos Blazor e atraso/falhas da outbox. Alertas têm responsável e procedimento de resposta.
* **Saúde e Encerramento:** Liveness verifica o processo; readiness verifica dependências necessárias para atender. Encerramento interrompe novas operações e permite concluir ou reverter as em andamento dentro de prazo limitado. Trabalho durável pendente permanece na outbox.

## Desenvolvimento Local

Procedimento executável e medida inicial: [ensaio local de recuperação](ensaio-recuperacao.md). Metas de perda de dados e tempo de recuperação continuam pendentes após a medição, por decisão do usuário em 17/11/2026.

Decisão do usuário em 13/11/2026: executar diretamente no Windows, sem Docker, Compose ou Testcontainers. Usar o SDK .NET e o PostgreSQL 18 locais. Isolamento significa banco e usuário exclusivos do OFIR, com banco separado e descartável para testes; não implica containers. Não reutilizar ou limpar bancos de outros projetos.

[Diagnóstico do ambiente](ambiente-local.md) registra as verificações e pendências de preparação.
