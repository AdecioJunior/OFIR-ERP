# Demonstração e decisão de uso real

Preparação técnica autorizada em 18/11/2026. A empresa avaliará a proposta em fevereiro; o usuário delegou o fechamento técnico sem ter cenário de piloto. A entrega atual é para apresentação e avaliação. O roteiro não aprova em nome do cliente nem obriga fornecer agora dados que ainda não existem.

**Marco técnico pronto:** candidato `0.1.0-demo.1`, commit `89ee12b`, builds reproduzidos, 27/27 testes contra o publicado e qualificação de 80 apontamentos/16 reenvios sem duplicidade. Backup restaurado com reconciliação e dados existentes preservados. Evidências completas na [Sprint 06](../planejamento/sprints/06-piloto.md#evidência-de-fechamento-do-marco-técnico--18112026); pacote e resumos locais em `output/releases/` e `output/sprint06/`.

## Roteiro de apresentação

1. Entrar com conta autorizada, identificar a unidade e mostrar que menus/permissões acompanham a conta.
2. Conferir produtos, lotes/validade/qualidade, depósitos e parceiros. Mostrar busca no próprio combo e consulta antes de Novo.
3. Receber um documento com vários itens, conferir antes de confirmar e mostrar saldo/extrato com saldo após movimento. Abrir detalhes e estorno rastreável.
4. Definir fases e roteiro liberado. Mostrar controles opcionais, consumo por etapa, quantidades/perdas, entrada do acabado e qualidade.
5. Preparar OP, conferir falta/disponibilidade de materiais, consultar estoque sem perder preenchimento e liberar com empenho.
6. Executar fase simples sem quantidade e fase configurada em parcelas. Exemplo: 300 processadas, 10 perdidas por lata amassada, 290 aprovadas; conferir o total real consumido, incluindo material perdido.
7. Conferir produto bloqueado quando exige qualidade, aprovar parcela e mostrar disponibilidade. Encerrar/cancelar libera reservas não consumidas e preserva movimentos confirmados.
8. Demonstrar resultado incerto no ambiente descartável: consulta pela mesma chave encontra a confirmação e reenvio não duplica. Mostrar eventos recebidos pelo simulador, histórico e falhas/reprocessamento.
9. Apresentar pacote/manifesto, resumo de testes/capacidade local, diagnóstico e relatório de restauração. Explicar que cenários medidos são sintéticos e separados dos dados do cliente.

Usar nomes e documentos fictícios numa instalação de demonstração separada. O qualificador limpa seu banco depois de medir; não é uma base permanente para a apresentação. O ambiente local existente permanece preservado. Não mostrar .local, senhas, tokens ou dados pessoais em reunião/capturas.

## Matriz dos oito critérios

| Critério | Evidência técnica local | Aceite do negócio/ambiente real |
| --- | --- | --- |
| Sucesso e rollback integral | ProductionChecks, ProductionFlowChecks, StockReceiptChecks; testes no PostgreSQL real e host do candidato | Posterior à avaliação da proposta |
| Concorrência sem saldo negativo/reserva alheia | StockMovementChecks, StockReservationChecks, ProductionChecks; disputas explícitas por locks | Volume real ainda a caracterizar |
| Idempotência sequencial/simultânea e conflito | Recebimento 1:N, apontamento, proxy HTTP e carga do qualificador | Conferência operacional pendente |
| Isolamento empresa/unidade antes do replay | DatabaseTests, AccessHttpChecks, Sprint5HttpChecks; perfil/conta/permissão atuais | Contas/unidades do cliente ainda a definir |
| Estorno rastreável e limitado | Estoque e produção com compensações; runtime não apaga histórico | Roteiro com responsável do negócio pendente |
| Perda de resposta e reconexão | Proxy após commit, consulta/mesma chave, Chrome desktop/celular; sem POST automático | Rede/terminal real ainda não disponíveis |
| Retomada outbox e deduplicação | ResilienceChecks, restart de host e reprocessamento versionado | Destinatário atual é simulador local |
| Migrations/restauração separada | Artefato com manifesto, lock exclusivo, reaplicação, hashes e reconciliação da cópia | Infraestrutura e metas produtivas posteriores |

Fontes completas: [Sprints 03](../planejamento/sprints/03-estoque.md), [04](../planejamento/sprints/04-producao.md), [05](../planejamento/sprints/05-resiliencia.md) e [06](../planejamento/sprints/06-piloto.md). Evidência técnica não substitui treinamento/aceite industrial.

## Decisão atual e condições posteriores

**Marco atual concluído: preparação técnica para demonstração e avaliação. Uso industrial ainda não autorizado.** Não registrar “piloto liberado” por todos os testes passarem. A avaliação da proposta não equivale automaticamente à aceitação dos fluxos operacionais.

Depois de aprovada a proposta, registrar com a empresa: escopo (empresa/unidades/processos), usuários e responsáveis, terminal/rede, carga representativa e metas, infraestrutura/TLS/provedor de identidade, recuperação/chaves, destino de cópias, RPO/RTO e privacidade/retenção. RPO continua explicitamente para definição posterior por decisão do usuário. Dados pessoais: o usuário assumiu provisoriamente as definições junto ao cliente; configuração das políticas não executa descarte nem comprova conformidade jurídica.

Decisão de uso real deve nomear responsável e data, evidências aceitas e ressalvas. Esses campos permanecem pendentes, sem assinatura ou aprovação gerada pela implementação. Controles de Git/CI remotos, revisão humana e integrações externas também não são presumidos pela execução local.
