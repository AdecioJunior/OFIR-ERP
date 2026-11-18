# Preparar a versão de demonstração

Decisão de 18/11/2026: a empresa avaliará a proposta em fevereiro. O marco atual é uma versão tecnicamente preparada para demonstrar e avaliar, com referências sintéticas de capacidade. Não pressupõe implantação industrial, operação com dados pessoais reais ou metas acordadas com a empresa. O [estado da Sprint 06](../planejamento/sprints/06-piloto.md) e o [roteiro de demonstração/decisão](../validacao/demonstracao-e-piloto.md) conservam essa distinção.

Candidato conferido: `0.1.0-demo.1`, código no commit `89ee12b`. Pacote local `output/releases/OFIR-0.1.0-demo.1.zip`; manifesto/checksum ao lado. Resultado: reprodução byte a byte, 27/27 testes no publicado, qualificação sintética e restauração reconciliada aprovadas. O [registro da sprint](../planejamento/sprints/06-piloto.md#evidência-de-fechamento-do-marco-técnico--18112026) conserva hashes, volumes, métricas e limites.

## Pacote rastreável

Na raiz, com .NET e PostgreSQL 18 nativos do OFIR preparados:

```powershell
./scripts/Publish-Candidate.ps1
./scripts/Verify-Candidate.ps1 -Candidate <diretorio-do-candidato>
./scripts/Invoke-Qualification.ps1 -Candidate <diretorio-do-candidato>
```

Publish exige árvore Git limpa; WorkingTree é permitido somente para ensaio identificado no manifesto. O candidato `0.1.0-demo.1` contém host, runner de migrations, recuperação e qualificador separados. `candidate.json` registra commit, versão, SDK/plataforma, hashes de todos os arquivos e scripts SQL embarcados. O ZIP tem ordem e timestamps fixos; comparar dois builds do mesmo commit/plataforma para conferir reprodução. Verificação recusa arquivo alterado, adicional, caminho fora do pacote e divergência das migrations. Hash comprova integridade em relação ao manifesto, não assinatura de terceiro: conservar o SHA-256 do ZIP em canal confiável.

Não carrega .local, senha, certificado, chave de simulador ou configuração automática de Development no pacote. A versão é prévia de demonstração, sem tag/release produtiva. Execução requer runtime .NET 10 da plataforma apropriada. Não copiar credenciais junto ao ZIP, trocar diretório do host ativo ou aplicar migrations automaticamente em cada inicialização.

## Qualificação isolada

Invoke-Qualification verifica o pacote, cria diretório protegido em .local e chama o qualificador publicado. Este aceita somente a instância OFIR 127.0.0.1:55432 e cria seu próprio banco `ofir_hml_<uuid>`; nunca restaura sobre um existente ou usa o banco ofir_dev. O próprio ensaio remove somente esse banco ao terminar. Roles de migration e runtime são separadas; a exclusão mútua do runner é provada bloqueando a execução concorrente. Scripts são reaplicados para conferir idempotência.

Dados totalmente sintéticos: 502 produtos, 10 operadores técnicos, fases/roteiros configurados, saldo inicial e OPs de uma unidade. Referência escolhida enquanto não há carga do cliente: 1, 5 e 10 operadores concorrentes, cinco ordens por operador em cada estágio. Mede consulta, início, apontamento, reenvio e conflito esperado; preparação das ordens ocorre fora da janela medida. Reenvio conserva chave e não duplica efeito. Relatório registra contagem, p50/p95/p99 por operação, throughput, hardware disponível, runtime, versão PostgreSQL e escopo. É uma amostra pequena com aplicação/banco na mesma máquina; não certifica capacidade, latência sustentada, turnos, rede ou terminais da futura instalação.

O host publicado é exercitado em Development/HTTP loopback com JWT sintético e, separadamente, em Production/HTTPS com certificado efêmero conferido por pin exato. Não instala certificado raiz no Windows nem contorna validação TLS global. Production não usa a chave de simulador; o smoke HTTPS mantém a integração externa desabilitada. O certificado é removido após o ensaio. Dados de proteção de sessão e logs ficam no diretório privado. Nenhuma mensagem é enviada a equipamento/sistema externo.

O ensaio induz indisponibilidade somente nesse banco descartável e comprova live=200, ready=503, diagnóstico da dependência e recuperação. Sob bloqueio controlado, uma operação admitida continua; drenagem rejeita novas operações com correlação e ready=503. A operação em andamento confirma após liberar o bloqueio; stop espera o encerramento normal. Reconciliam-se físicos, reservas manuais/empenhos e qualidade quantitativa ao final. `output/sprint06/` recebe somente evidência sintética resumida; logs, certificado e chaves não entram no Git.

## Prontidão, métricas e encerramento

Liveness verifica processo. Readiness requer banco acessível, migration 022 e credencial sem superusuário/DDL ou UPDATE de auditoria, além de não estar em drenagem. A 022 concede somente SELECT no histórico DbUp para conferir compatibilidade; continua proibida sua alteração pelo runtime. Host não aplica migrations. Falha de readiness impede liberar tráfego; não interpretar live=200 como operação disponível.

Operations fica desativado por padrão. Para este computador:

```powershell
./scripts/Operations-Local.ps1 -Action Init
./scripts/Manage-Local.ps1 -Action Restart
./scripts/Operations-Local.ps1 -Action Check
./scripts/Operations-Local.ps1 -Action Snapshot
./scripts/Operations-Local.ps1 -Action Drain
./scripts/Operations-Local.ps1 -Action Stop
```

Chave privada própria em .local/operations.key, nunca em URL, repositório ou captura de tela. Endpoint aceita somente loopback e header X-Ofir-Operations-Key; fora de Development exige HTTPS. Não usa cookie de usuário nem perfis de integração como alternativa. Resposta sem chave/rede indevida é 404. Snapshot agrega contadores/histogramas do Meter Ofir.Application, pool/execução Npgsql, circuitos/conexões Blazor, espera de locks/deadlocks e atraso/falhas da outbox; não inclui IDs, nomes, parâmetros, tokens ou payloads. Pool tem nome constante Ofir, sem string de conexão como dimensão. Séries são limitadas a 512; métricas são transitórias por processo, reiniciam no restart e não substituem histórico persistente/coleta externa.

Drain impede novos casos de escrita também em circuitos existentes, preservando as operações já admitidas; worker deixa de reivindicar eventos novos. Não confirma comandos nem cancela retroativamente transações. Ready passa a 503. Stop exige drain e solicita encerramento normal, com prazo configurável Operations:ShutdownSeconds (padrão 30, entre 5 e 120). Diante de perda de resposta, conferir a mesma chave ao retornar. Não usar Stop-Process como procedimento normal do candidato: o gerenciador antigo continua destinado ao desenvolvimento local e pode encerrar imediatamente.

No snapshot, Value representa contador/gauge. Histogramas usam Count, Sum e buckets cumulativos nos Bounds; durações Ofir são em milissegundos e Npgsql em segundos. Contadores de atividade que sobem/descem acumulam deltas; gauges observáveis representam o valor amostrado. Não somar amostras de gauge como se fossem eventos.

Check produz estado/alertas locais e código de saída 2 quando há atenção. Não agenda tarefa, envia notificações ou pressupõe coleta remota. Registra JSONL privado sem dados pessoais; retenção/coleta/destino externo precisam ser combinados antes de uso real. Não inventar limite de atraso: QueueAgeSeconds é opcional e explícito. Responsável na demonstração é quem a opera; responsável operacional do cliente continua a designar.

| Alerta | Procedimento |
| --- | --- |
| OFIR_UNREACHABLE | Conferir processo, endereço/chave e logs privados. Não abrir outra operação equivalente por incerteza. |
| OFIR_DEPENDENCY_UNAVAILABLE | Conferir banco, credencial e migration; live=200 não basta. Preservar UUID e conferir o resultado ao retornar. |
| OFIR_DRAINING | Aguardar encerramento/reinício planejado e conferir operações pendentes. Não reenviar automaticamente. |
| OFIR_OUTBOX_FAILED | Administração → Entregas da produção; revisar código/histórico e reprocessar somente após corrigir a causa. |
| OFIR_OUTBOX_DELAYED | Conferir ativação do worker, prazo de reivindicação e dependência; não apagar recibos nem gerar evento substituto. |
| OFIR_LOCK_WAIT | Conferir contadores e duração; não encerrar sessões desconhecidas. Deadlock da transação tem retentativa limitada e mantém idempotência. |

## Recuperação e atualização

Antes de mudar o banco de uso, executar Test-Recovery. A cópia consistente confere assinaturas/contagens e agora reconcilia físico versus movimentos, reservado versus reservas/empenhos e bloqueado versus qualidade quantitativa. Divergência interrompe a evidência, sem reparar dados automaticamente. Testes induzem diferenças em banco descartável para provar essa recusa. Restaurar no banco separado, conferir schema/permissões e restrições de privacidade antes de liberar acesso.

RPO e RTO continuam sem meta aprovada. Tempo de restauração medido não inclui nova máquina, instalação, transporte da cópia, recuperação de chaves ou restrições posteriores ao snapshot. Não estabelecer frequência/retenção contratual a partir desse ensaio pequeno. Cópia na mesma máquina não protege contra perda dela. Plano antes de uso real: destino protegido externo, responsável, frequência/retenção, validação periódica e WAL/PITR caso o RPO acordado exija.

Atualização futura: parar admissão e aguardar operações, preservar backup/manifesto/chaves, aplicar migrations uma vez por runner exclusivo, iniciar o novo host e verificar readiness antes de tráfego. Se falhar, manter indisponibilidade; voltar apenas ao binário compatível com o schema. Não executar down migration ou restauração sobre dados atuais de forma automática. Recuperação de backup é decisão operacional explícita, preservando cópia do estado e restrições posteriores.

Referências primárias: [lifetime/encerramento ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/host/generic-host?view=aspnetcore-10.0), [MeterListener .NET](https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.metrics.meterlistener?view=net-10.0) e [métricas Npgsql 10](https://www.npgsql.org/doc/diagnostics/metrics.html).
