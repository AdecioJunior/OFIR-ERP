# Arquitetura e Stack Técnica — ERP Industrial

**Estilo Arquitetural:** Monólito Modular (Implantação Única em Host ASP.NET Core)

Perfil Foundry vigente: [ADR-001](../adr/ADR-001-stack-e-perfil-foundry.md). Detalhes implementados e limites em [diagnóstico e contratos](diagnostico-e-contratos.md), incluindo primeira extração de regras puras em `Ofir.Domain`.
**Domínio:** Gestão Industrial (PCP, Chão de Fábrica, Estoque, Qualidade, Suprimentos, Financeiro)
**Paradigma de Dados:** SQL Puro Parametrizado e Controle Transacional Explícito
**Revisão:** 13/11/2026 — Referência para implementação

## Visão Geral e Topologia de Execução

ERP-103 (23/11/2026): `Ofir.Compras` usa Infraestrutura para autorização/transação e contratos de Estoque para material/unidade, entrada e líquido de recebimentos. Só escreve no próprio schema `compras`. A entrada vinculada participa da mesma transação pelo serviço proprietário, preservando a entrada avulsa anterior. [Dados e contratos](dados-e-transacoes.md#compras-vinculadas-ao-recebimento--migration-024).

O sistema será construído como um **Monólito Modular** hospedado em um **único processo executável ASP.NET Core (Single Host)**. Essa topologia elimina a latência de rede entre módulos, simplifica a implantação em servidores locais (*on-premise*) ou nuvem e permite que múltiplos módulos compartilhem exatamente a mesma conexão e transação de banco de dados.

### Canais de Entrada e Autorização
O Host único expõe dois canais de entrada que convergem para a mesma **Camada de Aplicação (Casos de Uso)**:
1. **Interface Web Interna (Blazor Interactive Server):** Componentes de UI chamam diretamente os Casos de Uso da aplicação em memória, sem sobrecarga de serialização HTTP.
2. **Endpoints REST (Minimal APIs / Controllers):** Expostos no mesmo host para integração com coletores externos, balanças, CLPs, ERPs terceiros ou aplicativos futuros.

> **Regra de Segurança:** A verificação de autenticação e **autorização granular por operação** (ex: `producao.apontar`, `estoque.ajustar`) é aplicada diretamente na Camada de Aplicação (ou via *policies* compartilhadas), garantindo que tanto o clique na tela Blazor quanto uma chamada externa via API REST passem pelas mesmas validações de permissão.

### Diagrama de Fronteiras e Fluxo de Execução

```text
+-----------------------------------------------------------------------------------+
|                         HOST ÚNICO ASP.NET CORE (WebApp)                          |
|                                                                                   |
|  +-----------------------------------+     +-----------------------------------+  |
|  |     UI Web (Blazor Server)        |     |   Endpoints REST (Integrações)    |  |
|  |     MudBlazor Components          |     |   JSON / OpenAPI / JWT            |  |
|  +-----------------+-----------------+     +-----------------+-----------------+  |
|                    |                                         |                    |
|                    +--------------------+--------------------+                    |
|                                         v                                         |
|  +-----------------------------------------------------------------------------+  |
|  |                   CAMADA DE APLICAÇÃO (Casos de Uso)                        |  |
|  |  - Autorização por Operação e Validação de Idempotência                     |  |
|  |  - Orquestração de Transações entre Módulos (Unit of Work / DbTransaction)   |  |
|  +--------------------------------------+--------------------------------------+  |
|                                         |                                         |
|         +-------------------------------+-------------------------------+         |
|         v                               v                               v         |
|  +--------------+               +---------------+               +--------------+  |
|  |   Módulo     |  Contrato     |    Módulo     |  Contrato     |   Módulo     |  |
|  |   Produção   | ------------> |    Estoque    | <------------ |  Qualidade   |  |
|  | (PCP/Apont.) |  Interno      | (Saldos/Lote) |  Interno      | (Inspeção)   |  |
|  +------+-------+               +-------+-------+               +------+-------+  |
|         |                               |                               |         |
|         +-------------------------------+-------------------------------+         |
|                                         |                                         |
|                                         v                                         |
|  +-----------------------------------------------------------------------------+  |
|  |               INFRAESTRUTURA DE DADOS (ADO.NET + Npgsql + Dapper)           |  |
|  |  - NpgsqlDataSource (Singleton) | Conexões Curtas | SQL Puro Parametrizado  |  |
|  +--------------------------------------+--------------------------------------+  |
+-----------------------------------------|-----------------------------------------+
                                          |
                                          v
                        +-----------------------------------+
                        |       PostgreSQL 18            |
                        |  Schemas isolados por módulo      |
                        +-----------------------------------+
```

## Fronteiras Modulares e Eventos

Cada módulo de negócio (`Produção`, `Estoque`, `Qualidade`, `Compras`, `Financeiro`) é isolado em sua própria *Class Library*, possuindo regras de negócio próprias e acesso exclusivo às suas tabelas (separadas por *schemas* no PostgreSQL, como `prod.*`, `est.*`, `qual.*`).

* **Comunicação via Contratos Internos:** Um módulo nunca executa `INSERT`, `UPDATE` ou `DELETE` diretamente nas tabelas de outro módulo. Para baixar insumos, o módulo de **Produção** invoca o contrato público do módulo de **Estoque** (ex: `IEstoqueService.BaixarSaldoAsync(...)`), repassando o contexto da transação ativa.
* **Eventos e Entrega:**
  * **Eventos Transacionais (Pré-Commit):** Eventos que exigem consistência imediata e devem falhar junto com a operação principal (ex: `MaterialConsumidoEvent` gerando rastreabilidade de lote) são executados dentro da mesma `NpgsqlTransaction`.
  * **Notificações Visuais (Pós-Commit):** Atualizações de painel via SignalR podem ser despachadas em memória somente após o commit. A tela recupera seu estado por consulta após reconexão; a notificação não é um registro durável.
  * **Entrega Durável (Outbox):** Webhooks, integrações e alertas cuja perda seja inaceitável são registrados em uma outbox na mesma transação dos dados de negócio. Um `BackgroundService` processa registros confirmados, com retentativas, atraso progressivo, limite de tentativas e falhas visíveis para reprocessamento operacional.
  * **Semântica de Entrega:** A entrega ocorre pelo menos uma vez, com identificador estável para deduplicação no consumidor. O worker marca a entrega após o envio; falhas nessa janela podem gerar duplicatas. A reivindicação de registros tem prazo e permite recuperação após queda do worker. Chamadas externas ficam fora da transação de negócio.

## Stack Tecnológica Fechada

| Camada | Tecnologia / Biblioteca | Papel e Justificativa Técnica |
| :--- | :--- | :--- |
| **Plataforma** | **.NET 10 (LTS)** | Runtime multiplataforma (Windows/Linux) de alta performance e tipagem forte. |
| **Host e API** | **ASP.NET Core 10** | Host único servindo a interface Blazor e os endpoints REST para integrações. |
| **Front-end Web** | **Blazor Web App (`Interactive Server`)** | Renderização interativa no servidor; produtividade C# *full-stack*. |
| **Componentes UI** | **MudBlazor** | Biblioteca Material Design para grids, formulários e diálogos industriais. |
| **Banco de Dados** | **PostgreSQL 18** | SGBD relacional ACID, sem custo de licença, com suporte a CTEs recursivas e `JSONB`. |
| **Driver de Banco** | **Npgsql** | Driver nativo de alta performance gerenciado via `NpgsqlDataSource`. |
| **Mapeamento SQL** | **Dapper** | Micro-ORM leve que mapeia parâmetros e resultados sem gerar SQL dinâmico oculto. |
| **Migrations** | **DbUp** | Controle de versão determinístico de scripts DDL/DML em SQL puro. |

---

As versões exatas do SDK e dos pacotes serão fixadas no primeiro incremento executável em `global.json`, gerenciamento central de pacotes e arquivo de lock, com restauração bloqueada na CI. A compatibilidade de MudBlazor, Npgsql, Dapper e DbUp com a plataforma escolhida deve ser validada. Patches passam por homologação; mudanças de versão principal exigem revisão desta especificação.
## Consultas Relacionadas

* [Interface](interface.md): configuração Blazor, provedores e rede.
* [Dados e transações](dados-e-transacoes.md): contrato transacional e idempotência.
* [Segurança](seguranca.md): autenticação, empresas e auditoria.

## Cadastros comuns de parceiros — 16/11/2026

`PartnerService` é proprietário de `infra.parceiros`. Estoque referencia parceiros por UUID e consulta o contrato `PartnerDirectory` usando a sessão do caso de uso; não escreve no cadastro comum. Isso permite evolução futura de Compras sem duplicar fabricantes/fornecedores. Escopo e limites em [parceiros](../dominio/parceiros.md).


## Produção interna — Sprint 04

Sprint 05 preserva o proprietário de eventos/estoque: worker chama o contrato de entrega de Produção e seu receptor local; a API chama os mesmos casos de uso da UI. Identidade possui perfis de integração e autorização. Não há chamada externa nem escrita de estoque no worker. [Entrega, recuperação e API](integracoes-e-resiliencia.md).

`Ofir.Producao` referencia Estoque/Infraestrutura e coordena casos de uso transacionais pela sessão compartilhada. `ProductionStockService` é o contrato proprietário das escritas de materiais/produzido, sem SQL de escrita cruzada em Produção. Cópias de composição/etapas pertencem a Produção, assim como apontamentos, genealogia, estornos, eventos de fase e outbox. O grafo de referências é verificado em teste. Não há referência inversa nem conexões por circuito. Escopo operacional e limites em [produção](../dominio/producao.md).
