# Cadastros de Estoque e Organização — ERP-022

## Uso

Entre em `/conta/entrar` e abra **Minhas unidades** (`/acesso`). Cada unidade autorizada oferece **Abrir cadastros**. Na matriz, **Empresa, matriz e filiais** abre a gestão da organização para quem possui `organizacao.gerir`.

As telas gravam no PostgreSQL local. Não usam o catálogo fictício do protótipo de apontamento, que permanece separado até o apontamento funcional da Sprint 04.

| Cadastro | Escopo | Relacionamento e comportamento |
| --- | --- | --- |
| Empresa | Empresa atual | Alterar código/nome; criação de outra empresa é provisionamento administrativo separado |
| Matriz/filiais | Empresa atual, administração pela matriz | Uma matriz; filiais são extensões da mesma empresa. Código/nome e situação; matriz permanece ativa neste fluxo |
| Unidade de medida | Compartilhada pela empresa | Código, nome e situação |
| Produto | Compartilhado pela empresa | Unidade base ativa e opção de controle de lote na criação |
| Depósito | Estabelecimento | Opção de endereçamento na criação |
| Endereço | Depósito do estabelecimento | Cadastro manual somente em depósito com endereçamento; caso contrário há endereço padrão automático |
| Lote | Produto da empresa | Cadastro manual somente em produto com controle; caso contrário há lote SEM-LOTE automático |

Cadastros utilizados são inativados, sem exclusão física. Reativação está disponível. Lote não controlado e endereço padrão são registros protegidos, sem edição/inativação individual. Os vínculos estruturais e as opções de controle ficam fixos após criação para preservar histórico e preparar o estoque; códigos/nomes podem ser editados.

A inativação não se propaga silenciosamente aos filhos. Novos cadastros exigem pai ativo; os casos de uso de movimentação deverão validar toda a posição e o estado dos cadastros envolvidos antes de operar. Não há movimentação de estoque nesta entrega.

## Permissões

Consulta exige `cadastros.consultar`; inclusão, edição e situação exigem `cadastros.gerir`, sempre no estabelecimento informado. Produtos/unidades/lotes são compartilhados pela empresa; a permissão de manutenção concedida numa unidade habilita a manutenção desses cadastros compartilhados. Depósitos e endereços permanecem restritos à unidade selecionada.

Ao criar filial, a opção **Conceder ao meu usuário consulta e manutenção dos cadastros desta nova filial** deve ser marcada explicitamente para conceder acesso ao criador. Sem a opção, não há herança de acesso da matriz. Não é uma concessão automática a outros usuários e não substitui a futura gestão completa de usuários/permissões.

## Integridade e Transações

* `StockCatalogService` no módulo Estoque é proprietário das escritas de `est.unidades`, `est.produtos`, `est.depositos`, `est.enderecos` e `est.lotes`. A organização compartilhada é gerida por `OrganizationService` sobre `infra.*`.
* IDs e FKs compostas preservam empresa e vínculos. Código é normalizado para maiúsculas, com unicidade no contexto. Identificadores SQL usados pelo serviço vêm de uma lista fixa; valores são parametrizados.
* Cada alteração usa `ApplicationTransaction`: conexão curta, transação explícita, autorização com locks dos vínculos, gravação dos registros e auditoria na mesma transação. Falhas revertem inclusive registros padrão e concessões associadas.
* Atualizações usam `versao` para rejeitar edição antiga. Não há sobrescrita silenciosa. Deadlocks e falhas de serialização permitem até três tentativas completas; falha de conexão no commit não é repetida automaticamente.
* Auditoria contém identidade, empresa/unidade, operação, instante UTC, dados alterados, origem e correlação. A conta runtime não altera nem apaga auditoria. Logs usam operação, tipo de erro/SQLSTATE e correlação, sem parâmetros, SQL ou payloads.
* As telas de manutenção usam Razor Pages com antiforgery e cookie, no mesmo host; os serviços de aplicação concentram permissões e integridade. A interface Blazor de apontamento continuará usando esses contratos na implementação funcional.

## Evidências — 14/11/2026

* Restore bloqueado e build Release aprovados.
* PostgreSQL descartável: FKs entre empresas, isolamento de leitura/escrita por filial, concessão explícita, registro padrão, código duplicado, permissão somente de consulta, versão antiga e auditoria protegida.
* Falha induzida após escrita demonstrou rollback do cadastro e ausência de auditoria de sucesso.
* Verificação HTTP em banco descartável e host separado: inclusão, edição, inativação/reativação, conflito de versão, formulários de filial, lote/endereço padrão, isolamento e proteção antiforgery. O banco HTTP foi removido ao finalizar; nenhum registro fictício foi incluído na base do cliente.
* [CI aprovada](https://github.com/AdecioJunior/OFIR-ERP/actions/runs/43640365132) no commit `a8cac1f`: restore bloqueado, build e testes PostgreSQL em runner Linux sem containers.

## Limites

Sem dados reais pré-preenchidos das quatro filiais. O usuário informa códigos e nomes. Identificações fiscais, endereços completos, conversões entre unidades, validade/qualidade de lotes, permissões de outros usuários, fases/postos/roteiros e apontamento funcional continuam sujeitos às suas histórias específicas; não estão representados por cadastros fictícios apresentados como reais.
