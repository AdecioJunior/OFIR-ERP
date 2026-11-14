# ERP-012 — Protótipo de Apontamento

## Escopo

Disponível em [apontamento local](http://127.0.0.1:5180/prototipo/apontamento), iniciando o host pelo [procedimento local](../operacao/ambiente-local.md). A tela é habilitada apenas em Development. Usa dados fictícios, mantidos somente no circuito, sem comandos de negócio, gravação no PostgreSQL ou movimentação de estoque. Os limites dos campos servem à demonstração e não definem regras industriais.

O formulário demonstra ordem, posto, lote e quantidade. Após confirmar, bloqueia edição até selecionar Nova simulação. A medição de conexão faz cinco chamadas de ida e volta no circuito Blazor usando `performance.now()`, exibindo mediana, maior amostra e instante UTC. Inclui transporte e processamento da aplicação; não é ping nem teste de capacidade.

O aviso modal de reconexão foi traduzido para português. Uma interrupção curta pode manter o circuito; reinício do host ou sessão expirada pode recarregar a página e descartar os dados demonstrativos. Não há armazenamento offline, sincronização ou submissão automática. A implementação funcional futura seguirá [idempotência](../arquitetura/dados-e-transacoes.md).

## Evidências Locais — 14/11/2026

Ambiente: Windows, navegador integrado do Codex, host e PostgreSQL locais, acesso por loopback (`127.0.0.1`). Não houve teste em Wi-Fi industrial ou tablet.

| Verificação no navegador | Resultado |
| --- | --- |
| Enviar formulário vazio | Mensagens para ordem, posto, lote e quantidade; sem confirmação |
| Quantidade negativa | Rejeitada com mensagem em português, sem encerrar o circuito |
| Dados fictícios e quantidade 10 | Confirmação visível e campos bloqueados; nenhuma persistência |
| Medir conexão | Cinco amostras: mediana 1,7 ms e maior amostra 3,5 ms, coleta em 14/11/2026 15:01:17 UTC |
| Interromper host | Modal “Conexão interrompida” exibido sobre a página |
| Reiniciar host | Página recuperada com formulário vazio, sem reapontamento automático |

A verificação encontrou e corrigiu conversão dos limites decimais em cultura pt-BR. Os limites da anotação usam cultura invariável.

## Roteiro de Homologação Pendente

1. No dispositivo e rede reais, registrar modelo, sistema/navegador, tipo de rede e posto físico. Avaliar leitura, teclado, toque e tamanho dos controles.
2. Preencher dados fictícios, conferir validações e medir a conexão em horários e cargas representativos. Registrar amostras; comparar com metas definidas com a operação, sem deduzir limites a partir do teste local.
3. Interromper temporariamente a rede do dispositivo em teste, observar o bloqueio e restaurar a conexão. Registrar duração, mensagens e preservação ou perda do formulário. Não desligar infraestrutura compartilhada da fábrica.
4. Classificar se o posto precisa operar offline ou pode aguardar reconexão. Registrar aceite e decisão de viabilidade do Blazor Server com o responsável do negócio antes de ampliar a interface.

**Estado:** protótipo local implementado; ERP-012 em validação. Dispositivo/rede industriais, critérios de desempenho e aceite operacional continuam pendentes. O usuário informou que ainda não dispõe de tablet. Uma decisão de viabilidade industrial não pode ser obtida apenas desta medição local.
