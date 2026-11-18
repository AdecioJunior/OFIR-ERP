# Revisão da Sprint 05 — integrações e recuperação

Implementação local autorizada em 18/11/2026; aceite humano e integração pendentes. [Contrato e operação](../arquitetura/integracoes-e-resiliencia.md), [sprint](../planejamento/sprints/05-resiliencia.md). RPO, metas de recuperação e liberação do piloto permanecem decisões separadas.

Rodada final registrada: **25/25 aprovados**, aproximadamente 3 min 58 s; `output/sprint05/test-results/sprint05-final-serial.trx`. Build Release sem avisos/erros e ambiente local com prontidão HTTP 200. A ausência inicial do PostgreSQL e a falha de sincronização na rodada paralela foram seguidas de recuperação do ambiente, diagnóstico, aprovação isolada de estoque e repetição completa sequenciada; não são resultados de aceite humano.

## Evidência automatizada

`scripts/Test-Local.ps1` usa PostgreSQL real exclusivo, com bancos descartáveis. `ProductionChecks` conserva os testes de consumo, perdas, qualidade, estoque, sequenciamento, concorrência, rollback, genealogia e estorno; sua continuação `ResilienceChecks` verifica a nova entrega. `Sprint5HttpChecks` inicia o host real em porta loopback temporária e banco descartável, com par RSA efêmero mantido em memória.

Os dois testes grandes de PostgreSQL compartilham uma coleção de execução sequencial, pois usam a mesma instância nativa local. Bancos continuam exclusivos por teste; disputas com `Task.WhenAll`, bloqueios controlados, hosts HTTP e worker continuam exercitando concorrência real. A revisão do cenário de reservas passa a revelar também se uma ação termina antes de atingir o bloqueio esperado, sem ocultar sua exceção original.

- Consulta do UUID conhecido encontra comprovante; UUID desconhecido não cria confirmação. Ordem/etapa de outro contexto não revela resultado.
- Token válido consulta; assinatura, emissor, audiência, expiração e sujeito não cadastrado são rejeitados. Bearer não autentica endpoints internos por cookie. Perfil não concede gestão de integrações e não funciona em outra unidade. Revogação é respeitada inclusive no reenvio de chave já confirmada.
- POST sem chave é recusado; um apontamento é confirmado pelo servidor real, mas um proxy de teste corta a resposta ao chamador. Consulta posterior encontra a confirmação; reenvio retorna o mesmo resultado, com exatamente um apontamento e auditoria de origem API. Mesmo UUID com outro conteúdo retorna 409.
- Duas reivindicações concorrentes não tomam o mesmo evento. Recebimento confirmado seguido de perda da reivindicação simula queda antes do ack: retomada gera recebimento duplicado reconhecido, sem segundo efeito. Ack antigo é recusado.
- Falhas transitórias atingem limite e ficam para revisão; reprocessamento exige versão atual, preserva total e histórico e permite nova entrega. Última reivindicação vencida não retenta infinitamente. Runtime não altera payload/histórico/hash ou elimina perfis.
- Falha antes do commit já exercitada pelo gatilho sintético de produção não deixa estoque, apontamento, idempotência ou evento parcial.
- Comprovantes de movimento, consumo/liberação de reserva e recebimento 1:N respeitam permissão/titularidade e não mudam saldos ou auditoria. Tentativa revertida continua sem comprovante.

Conferência de navegador: Chrome isolado, desktop 1440 px e celular 390 px, consultas administrativas e Novo acesso sem transbordamento horizontal. A recuperação preservou campos/UUID, tolerou consulta indisponível, reconheceu confirmação, ocultou o botão de consulta, impediu novo envio e removeu somente o rascunho correspondente. Respostas de status foram controladas no navegador para esses estados, sem POST de negócio; a perda real de resposta foi verificada separadamente no host/banco descartáveis pelo proxy HTTP. Nenhuma exceção JavaScript foi observada. Capturas/roteiros locais ficam em `output/sprint05/`, fora do Git; perfis temporários de navegador e token não autorizado de conferência foram removidos.

Logs/token/segredos não são colocados no relatório; só os resultados das verificações. O simulador não comprova comunicação com equipamento ou ERP externo. Recuperação de rede nos dispositivos reais permanece parte da homologação.

## Revisão humana proposta

1. Com perfil autorizado e o worker ativo, abrir Administração → Entregas da produção. Conferir destino simulador, recebimento e histórico sem efeitos extras em estoque. Uma falha deve permitir revisão e reprocessamento, preservando tentativas anteriores.
2. Abrir Acessos de integração: a consulta é a tela inicial; Novo exige identificador técnico, permissões e validade. Conferir que só concede privilégios da própria conta/unidade. Revogar e tentar nova requisição com token ainda válido: deve ser recusada.
3. Em ambiente descartável, confirmar operação durante corte da resposta. Retomar a tela e conferir resultado. Se confirmado, abrir o resultado sem novo lançamento. Se a consulta não puder concluir, preservar a tela/UUID; não abandonar para abrir outra operação equivalente.
4. Testar reconexão e restauração do preenchimento no terminal/tablet real: nenhuma retomada pode apontar automaticamente. Conferir teclado, foco, leitura e ausência de transbordamento.
5. Revisar o OpenAPI com o consumidor pretendido. Antes de produção externa, selecionar o provedor OIDC, sua audiência e sujeito, mapear responsabilidade por fases e definir contrato/deduplicação/ordenação do destinatário. Nenhuma credencial de desenvolvimento deve migrar para produção.

Registrar resultado, dispositivo, executor e pendências na sprint. Não marcar aceite por presença de testes ou migrações.
