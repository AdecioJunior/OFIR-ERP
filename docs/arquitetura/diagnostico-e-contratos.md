# Diagnóstico e contratos internos — 17/11/2026

O startup valida formato, campos essenciais, timeouts finitos e desativação de parâmetros/detalhes sensíveis da conexão. Configuração inválida encerra com código 78 e diagnóstico `OFIR_CONFIG_INVALID`, sem reproduzir credenciais. Isso não testa a disponibilidade do banco: `/health/live` verifica processo; `/health/ready` verifica a dependência e retorna 503 se indisponível.

As requisições recebem `X-Request-Id` UUID; valor recebido fora do formato é substituído. O mesmo ID segue escopo assíncrono e auditoria das transações. Não é chave de idempotência nem credencial. A chave do comando continua independente e precisa ser preservada em reenvios.

Logs do host são JSON com timestamp UTC, level, service, request_id, message, category e context. O formatter conserva template e uma lista explícita de metadados; não serializa parâmetros, comandos ou mensagens de exceção. Falhas técnicas incluem tipo, stack e SQLSTATE quando disponível. O destino atual é o console/arquivos locais do gerenciador; coleta central, rotação, alertas e responsável operacional ainda dependem do deploy.

O Meter `Ofir.Application` publica contagem/duração de operações e requisições, com operação/resultado e rota padronizada/classe HTTP. Sem IDs pessoais, URLs completas ou requestId nas dimensões. Exportador, painéis e alertas não foram configurados; não presumir monitoramento operacional completo.

`/api/v1/acesso/empresas/{empresaId}/estabelecimentos/{estabelecimentoId}` mantém a consulta autorizada e os nomes JSON camelCase. A rota legada permanece. OpenAPI em `/api/v1/openapi.json` para sessão autenticada; fonte estática em `wwwroot/contracts/`. A API externa/bearer continua ERP-053. Cookie e antiforgery dos formulários continuam vigentes.

Respostas de falha JSON usam `application/problem+json`, status, code, requestId e detalhe seguro; `error` conserva compatibilidade com os auxiliares existentes. HTML mantém os fluxos operacionais. Autenticação é 401, autorização 403, validação estrutural 400, regra de negócio 422, conflito 409 e dependência indisponível 503. Não repetir automaticamente comandos após timeout: conferir o resultado usando a mesma chave. Retentativas transacionais limitam-se a deadlock/serialização, até três tentativas com atraso progressivo e jitter. POST de login tem limite por IP de 20/minuto, além do bloqueio por conta já existente; proxy futuro precisa política explícita de endereços confiáveis.

O projeto `Ofir.Domain` não referencia banco/framework; a primeira extração inclui precisão de quantidade e cálculo/validação de perda na produção. Serviços existentes adaptam erros tipados para a fronteira atual e continuam responsáveis por autorização/transação. Extração das demais regras é incremental.

A consulta principal de unidades/produtos/depósitos/endereços/lotes pesquisa e pagina no servidor, 50 registros, ordenação código+UUID e filtros preservados. Edição/qualidade consultam o ID com escopo autorizado, mesmo fora da primeira página. Seletores e listas de produção ainda usam os contratos anteriores e precisam da próxima fatia de busca; não truncar opções silenciosamente. Ver [matriz de adequação](../planejamento/alinhamento-foundry.md).
