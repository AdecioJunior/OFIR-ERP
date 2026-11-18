# Adequação ao Foundry — execução autorizada em 17/11/2026

Estado: em andamento, antes da próxima sprint. Responsável pela implementação: Codex; revisão humana e liberação do piloto pendentes. Origem: auditoria Draft de 17/11/2026 e autorização do usuário para manter C#/.NET/Blazor/Dapper e adequar os demais pontos.

Continuidade em 18/11: início da [Sprint 05](sprints/05-resiliencia.md) autorizado pelo usuário, preservando as decisões/pendências desta matriz. Contrato de worker, recuperação e API foi detalhado em [integrações e resiliência](../arquitetura/integracoes-e-resiliencia.md). Não altera a conclusão de conformidade parcial/documentada nem define RPO ou aceite industrial.

## Ordem de trabalho

1. Preservar a base local em branch e commit de transição, sem merge ou aceite presumido; depois separar commits por adequação. O primeiro snapshot consolida entregas anteriores que já estavam misturadas e é uma exceção de saneamento, não o formato dos próximos commits.
2. Configuração validada no startup, contratos/erros internos e identificação de requisição.
3. Logs JSON e métricas essenciais, preservando segredos e dados pessoais.
4. Regras puras separadas e paginação/busca no servidor, com regressões do fluxo atual.
5. Backup e restauração verificável em banco exclusivo descartável; medir recuperação antes de definir metas.
6. Documentação atualizada, matriz de achados, revisão e controles de Git/CI.

## Decisões do usuário

Stack e perfil: [ADR-001](../adr/ADR-001-stack-e-perfil-foundry.md). Para backups, a perda máxima aceitável (RPO) continua pendente mesmo após a medição; não presumir meta ou frequência. Na continuidade, o usuário assumiu provisoriamente as definições de dados pessoais e combinará prazos/critérios com o cliente. A política pode ser registrada na matriz em Administração → Privacidade e retenção. Não há aprovação automática, prazo universal ou eliminação de dados pela configuração.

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
| ACH-006 | Busca/filtros/paginação SQL, incluindo fases/postos/roteiros; seletores contextuais por módulo, até 50 opções e preservação de IDs | Entregue localmente; inclui destinos de transferência e retomada de seleção fora da primeira página. Validação humana pendente |
| ACH-007 | Script nativo de dump/snapshot/restauração isolada, contagens e hashes por tabela | Ensaio local aprovado: 45 tabelas, 285 registros, 1,93 s na restauração/conferência. Destino externo, frequência e metas ainda pendentes |
| ACH-008 | Responsável provisório definido pelo usuário; tela por categoria com rascunho/confirmação, histórico e permissão própria na matriz | Configuração entregue; fundamentos, prazos e critérios serão acordados com o cliente. Sem eliminação automática |
| ACH-009 | Falhas JSON tipadas, página segura de erro, correlação e jitter; consulta auxiliar solicita JSON | Convenção aplicada às fronteiras atuais; auditoria exaustiva de todos os clientes/integrações não presumida |
| ACH-010 | Resumo atual em planejamento/Sprint 04/AGENTS, preservando histórico datado | Atualizado sem concluir sprint ou aceite |
| ACH-011 | Validação antecipada de configuração e saída 78 sem credenciais | Regressões de vazio/opção inválida/detalhes sensíveis aprovadas |

Detalhes em [diagnóstico e contratos](../arquitetura/diagnostico-e-contratos.md), [recuperação](../operacao/ensaio-recuperacao.md) e [decisões de privacidade](../validacao/decisoes-de-privacidade.md). A [auditoria original](../validacao/auditoria-foundry-2026-11-17.md) permanece uma fotografia anterior; a matriz registra o tratamento, sem reescrever a evidência histórica.

## Verificação local

Build Release sem avisos/erros; suíte com 25 testes reportados, incluindo cenários PostgreSQL/HTTP agregados. Regressões cobrem autorização, idempotência, concorrência/rollback existentes, paginação sem sobreposição, consulta por ID, erro/correlação, configuração sem vazamento, regras puras e limite de login. CI foi atualizada no checkout, mas execução remota e revisão humana não são presumidas. Recuperação local tem relatório privado com SHA-256 da cópia, contagens e assinaturas.

Rodada final: 25/25 aprovados em 2 min 53 s. Consulta NuGet de dependências diretas/transitivas sem vulnerabilidades reportadas. Segundo ensaio de recuperação: 2,07 s, mesmas contagens e assinaturas. Host local deve permanecer pronto após a atualização; verificação de prontidão faz parte do encerramento técnico.

Encerramento técnico: host atualizado e reiniciado, prontidão HTTP 200; trecho de logs do host validado como JSON sem reproduzir conteúdo. Links locais conferidos em 13 documentos. Commits separados para diagnóstico, domínio, paginação, recuperação e documentação. Sem push, merge, tag ou liberação de produção nesta execução.

## Continuidade técnica já identificada

Seletores e consultas de produção foram evoluídos na continuidade abaixo. Extrair as próximas regras puras quando os respectivos casos de uso forem alterados, preservando contratos e assinaturas legadas. Completar coleta/rotação/painéis/alertas no ambiente de implantação e políticas de recuperação antes do piloto. Revisão e proteção remota não estão presumidas. As decisões de retenção/fundamentos continuam com o usuário junto ao cliente, e RPO/RTO, destino externo e frequência de cópias continuam abertos. Esta execução não representa aderência integral nem fechamento da Sprint 05.

## Continuidade autorizada — 18/11/2026

Implementados: política de dados por categoria (`privacidade.gerir`, matriz), migration 019, versões/histórico transacionais e bootstrap apenas do administrador local; pesquisas de opções pelos módulos proprietários; paginação de fases/postos/roteiros e da seleção de versões liberadas da OP; limites nas leituras iniciais, preservação de IDs atuais e resolução assíncrona do rascunho. OpenAPI atualizado para o contrato de pesquisas.

Verificação: build Release sem avisos/erros; 25 testes reportados aprovados, com cenários adicionais agregados para política/permissão/matriz, histórico imutável, conflito de versão, dados não copiados em auditoria, buscas com 60 registros, vínculo de filhos e isolamento por empresa/unidade. Chrome conferiu desktop/celular, pesquisa na segunda página e retomada com chave original. Respostas de consulta dessa conferência visual usaram dados sintéticos; nenhum formulário de negócio foi confirmado. Fonte técnica e critérios em [interface](../arquitetura/interface.md) e [privacidade](../arquitetura/privacidade.md).

**Pendência mantida por instrução do usuário: perda aceitável de dados (RPO), a definir depois.** Prazo de retenção da categoria Backups não determina frequência de cópia nem RPO. As medições anteriores continuam como evidência local, sem meta operacional aprovada.

Recuperação revalidada após a migration 019: 47 tabelas/286 registros, contagens e assinaturas iguais, restauração/conferência em 2,05 s e banco temporário removido. A conferência visual foi de consulta/preenchimento, sem gravar política, pedido ou movimento. A aplicação local recebeu a migration aditiva e somente a permissão do administrador local foi atualizada.

Encerramento desta etapa: prontidão HTTP 200; 25/25 testes reportados aprovados em aproximadamente 2 min 40 s, incluindo os cenários novos agregados. Links locais de 10 documentos conferidos; contrato OpenAPI lido como JSON. Chrome sem exceções JavaScript, desktop/celular e retomada aprovados; perfis temporários removidos. Commits `e921a83` (políticas) e `e09aa7a` (pesquisas) na branch de adequação, sem push/merge/aceite presumidos. Pendências operacionais e metas continuam explicitadas acima.

Ajuste de interface solicitado depois: pesquisa passou para dentro do combo, removendo modal, botões separados e texto extra nos formulários. Mantém os leitores paginados, escopo, IDs, rascunho e chave. Conferência específica em Chrome cobre teclado, resultados fora de ordem, paginação, validação visível, campos dependentes e linhas dinâmicas; sem confirmação de negócio. A pendência de RPO e as demais decisões operacionais continuam inalteradas. Ver [interface](../arquitetura/interface.md#pesquisa-contextual-de-cadastros--18112026).

Verificação desse ajuste: sintaxe JavaScript válida, build Release sem avisos/erros e host reiniciado com prontidão 200. Chrome em 1440/390 px aprovou pesquisa interna, Enter/setas/Escape, limpeza/obrigatoriedade, respostas fora de ordem, fases/postos e retomada da mesma chave. Sem exceções JavaScript ou confirmação de formulários de negócio. Capturas/roteiro em `output/combobox/`; perfis temporários de navegador removidos. Contratos e SQL não foram alterados nesta mudança visual.
