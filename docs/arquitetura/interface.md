# Interface Web e Terminais

## Diretrizes de Interface (Blazor & MudBlazor)

* **Configuração Correta de Interatividade:** No Blazor Web App (.NET 10), o componente raiz `App.razor` permanece estático e a interatividade é habilitada explicitamente no roteador interno:
  ```razor
  <HeadOutlet @rendermode="InteractiveServer" />
  <Routes @rendermode="InteractiveServer" />
  ```
  Essa é a configuração adotada para interatividade global. O host registra `AddInteractiveServerComponents()`, `AddInteractiveServerRenderMode()` e os serviços MudBlazor. Os provedores (`MudDialogProvider`, `MudPopoverProvider`, `MudSnackbarProvider`) ficam dentro da árvore interativa. Interatividade por página também é possível, mediante revisão dessa configuração.
* **Validação em Chão de Fábrica:** Como o modo `Interactive Server` mantém o estado da tela no servidor via conexão persistente SignalR, a arquitetura deve ser validada com um protótipo real de apontamento nos terminais/tablets da fábrica antes da consolidação do projeto.
* **Limitação Offline:** Caso determinados postos operem sem rede estável e exijam operação offline real, apenas migrar a UI para Blazor WebAssembly ou PWA não resolve o problema; será necessário implementar armazenamento local no dispositivo (IndexedDB), fila de sincronização e política formal de resolução de conflitos.

Submissões críticas seguem [idempotência](dados-e-transacoes.md#protocolo-de-idempotência-proteção-contra-reenvios); autenticação e permissões seguem [segurança](seguranca.md).

## Protótipo de Validação

A ERP-012 disponibiliza uma demonstração local sem persistência. Consulte [evidências e roteiro](../validacao/prototipo-apontamento.md) para testar a interface e registrar a decisão de viabilidade na fábrica.
