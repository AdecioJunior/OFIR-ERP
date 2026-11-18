# Adequação ao Foundry — execução autorizada em 17/11/2026

Estado: em andamento, antes da próxima sprint. Responsável pela implementação: Codex; revisão humana e liberação do piloto pendentes. Origem: auditoria Draft de 17/11/2026 e autorização do usuário para manter C#/.NET/Blazor/Dapper e adequar os demais pontos.

## Ordem de trabalho

1. Preservar a base local em branch e commit de transição, sem merge ou aceite presumido; depois separar commits por adequação. O primeiro snapshot consolida entregas anteriores que já estavam misturadas e é uma exceção de saneamento, não o formato dos próximos commits.
2. Configuração validada no startup, contratos/erros internos e identificação de requisição.
3. Logs JSON e métricas essenciais, preservando segredos e dados pessoais.
4. Regras puras separadas e paginação/busca no servidor, com regressões do fluxo atual.
5. Backup e restauração verificável em banco exclusivo descartável; medir recuperação antes de definir metas.
6. Documentação atualizada, matriz de achados, revisão e controles de Git/CI.

## Decisões do usuário

Stack e perfil: [ADR-001](../adr/ADR-001-stack-e-perfil-foundry.md). Para backups, medir a recuperação antes de definir a perda máxima aceitável (RPO); não presumir meta ou frequência. O responsável e os prazos de retenção/destinação de dados pessoais serão avaliados com exemplos claros; não há aprovação automática ou prazo universal.

## Limites de aceite

Cada adequação precisa de evidência. Proteção remota, revisão por outra pessoa, destino externo de backup e política de dados pessoais dependem de validação do responsável. Nenhuma homologação, conclusão de sprint ou publicação em produção é presumida. A base Foundry não é editada por esta execução.

## Matriz de execução — 17/11/2026

| Achado | Adequação local | Estado e limite |
| --- | --- | --- |
| ACH-001 | Branch `codex/foundry-alignment`, snapshot `d4b7abf`, commits por assunto, template de PR e CI para `codex/**` | Base preservada; merge, revisão e proteção remota pendentes |
| ACH-002 | ADR-001 registra stack, migrações, sessão, JSON e perfil de erros | Decisão da stack autorizada pelo usuário; Foundry original preservado |
| ACH-003 | `Ofir.Domain` sem dependências, regras de quantidade/perda extraídas e testadas; grafo de dependências verificado | Primeira extração entregue; demais regras continuam nos módulos atuais |
| ACH-004 | Logs JSON por lista permitida, correlação HTTP/transação/auditoria, contadores e histogramas | Instrumentação local; exportação, rotação, painéis e alertas pendentes do deploy |
| ACH-005 | OpenAPI 3.1, versão interna v1 e ProblemDetails com código/referência | Contrato interno entregue; API externa continua ERP-053 |
| ACH-006 | Busca/filtros/paginação SQL em unidades, produtos, depósitos, endereços e lotes; detalhe por ID | Consulta principal entregue; seletores e listas de produção ainda exigem evolução |
| ACH-007 | Script nativo de dump/snapshot/restauração isolada, contagens e hashes por tabela | Ensaio local aprovado: 45 tabelas, 285 registros, 1,93 s na restauração/conferência. Destino externo, frequência e metas ainda pendentes |
| ACH-008 | Quadro concreto de categorias, responsáveis e decisões de privacidade | Responsável, bases e prazos a validar; sem eliminação automática |
| ACH-009 | Falhas JSON tipadas, página segura de erro, correlação e jitter; consulta auxiliar solicita JSON | Convenção aplicada às fronteiras atuais; auditoria exaustiva de todos os clientes/integrações não presumida |
| ACH-010 | Resumo atual em planejamento/Sprint 04/AGENTS, preservando histórico datado | Atualizado sem concluir sprint ou aceite |
| ACH-011 | Validação antecipada de configuração e saída 78 sem credenciais | Regressões de vazio/opção inválida/detalhes sensíveis aprovadas |

Detalhes em [diagnóstico e contratos](../arquitetura/diagnostico-e-contratos.md), [recuperação](../operacao/ensaio-recuperacao.md) e [decisões de privacidade](../validacao/decisoes-de-privacidade.md). A [auditoria original](../validacao/auditoria-foundry-2026-11-17.md) permanece uma fotografia anterior; a matriz registra o tratamento, sem reescrever a evidência histórica.

## Verificação local

Build Release sem avisos/erros; suíte com 25 testes reportados, incluindo cenários PostgreSQL/HTTP agregados. Regressões cobrem autorização, idempotência, concorrência/rollback existentes, paginação sem sobreposição, consulta por ID, erro/correlação, configuração sem vazamento, regras puras e limite de login. CI foi atualizada no checkout, mas execução remota e revisão humana não são presumidas. Recuperação local tem relatório privado com SHA-256 da cópia, contagens e assinaturas.

Rodada final: 25/25 aprovados em 2 min 53 s. Consulta NuGet de dependências diretas/transitivas sem vulnerabilidades reportadas. Segundo ensaio de recuperação: 2,07 s, mesmas contagens e assinaturas. Host local deve permanecer pronto após a atualização; verificação de prontidão faz parte do encerramento técnico.

Encerramento técnico: host atualizado e reiniciado, prontidão HTTP 200; trecho de logs do host validado como JSON sem reproduzir conteúdo. Links locais conferidos em 13 documentos. Commits separados para diagnóstico, domínio, paginação, recuperação e documentação. Sem push, merge, tag ou liberação de produção nesta execução.

## Continuidade técnica já identificada

Evoluir seletores para busca paginada preservando IDs escolhidos, sem truncar opções; estender o padrão às consultas de produção. Extrair as próximas regras puras quando os respectivos casos de uso forem alterados, preservando contratos e assinaturas legadas. Completar observabilidade operacional e políticas de recuperação/privacidade antes do piloto. Estes itens continuam abertos: esta execução não representa aderência integral nem fechamento da Sprint 05.
