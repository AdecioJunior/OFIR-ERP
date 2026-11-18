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
