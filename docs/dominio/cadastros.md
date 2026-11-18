# Cadastros de Estoque e Organização — ERP-022

## Uso

Evolução de 18/11/2026: listas de fases, postos e versões de roteiro também têm busca/paginação SQL, 50 registros. A preparação da OP pesquisa somente versões liberadas antes de paginar. Seletores de produtos, unidades, depósitos, lotes, endereços, parceiros e recursos de produção mostram uma lista inicial limitada mais os IDs já escolhidos. **Pesquisar** abre consulta paginada sem navegar nem perder preenchimento. Lotes/endereços/postos usam o produto/depósito/fase selecionado. Destinos de transferência seguem seu contrato de expedição. Inclusões/edições e confirmações continuam revalidando todos os vínculos no servidor.

Entre em `/conta/entrar` e abra **Minhas unidades** (`/acesso`). Cada unidade autorizada oferece **Abrir cadastros**. Na matriz, **Empresa, matriz e filiais** abre a gestão da organização para quem possui `organizacao.gerir`.

As telas gravam no PostgreSQL local. Não usam o catálogo fictício do protótipo de apontamento, que permanece separado até o apontamento funcional da Sprint 04.

| Cadastro | Escopo | Relacionamento e comportamento |
| --- | --- | --- |
| Empresa | Uma por instalação | Configurar código/nome da empresa padrão Matriz; a aplicação não inclui outra empresa |
| Matriz/filiais | Empresa atual, administração pela matriz | Uma matriz; filiais são extensões da mesma empresa. Código/nome e situação; matriz permanece ativa neste fluxo |
| Unidade de medida | Compartilhada pela empresa | Código, nome e situação |
| Produto | Compartilhado pela empresa | Unidade base ativa e opção de controle de lote na criação |
| Depósito | Estabelecimento | Opção de endereçamento na criação |
| Endereço | Depósito do estabelecimento | Cadastro manual somente em depósito com endereçamento; caso contrário há endereço padrão automático |
| Lote | Produto da empresa | Número interno, descrição, fabricação/validade opcionais, lote do fabricante, fabricante e observações; cadastro manual somente em produto com controle. SEM-LOTE automático permanece protegido |

Cadastros utilizados são inativados, sem exclusão física. Reativação está disponível. Lote não controlado e endereço padrão são registros protegidos, sem edição/inativação individual. Os vínculos estruturais e as opções de controle ficam fixos após criação para preservar histórico e preparar o estoque; códigos/nomes podem ser editados.

A inativação não se propaga silenciosamente aos filhos. Novos cadastros exigem pai ativo; os casos de uso de movimentação deverão validar toda a posição e o estado dos cadastros envolvidos antes de operar. Não há movimentação de estoque nesta entrega.

## Permissões

Padrão confirmado em 16/11/2026: abrir todos os cadastros em consulta; Novo/Nova abre inclusão e Editar na linha abre edição, com cancelamento/retorno à consulta. Depósitos exibem a unidade proprietária no formulário e na lista. O vínculo já é obrigatório no banco, definido pelo contexto autorizado e não pode ser trocado pelo formulário; para incluir em outra filial, trocar a unidade antes. A organização da empresa única está em [empresas e filiais](empresas-e-filiais.md).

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

Sem dados reais pré-preenchidos das quatro filiais. O usuário informa códigos e nomes. Identificações fiscais, endereços completos, conversões entre unidades, fases/postos/roteiros e apontamento funcional continuam sujeitos às suas histórias específicas. Validade e autorização integral de lote foram acrescentadas na evolução abaixo; inspeções completas, exigência de validade configurada por produto e genealogia produtiva continuam pendentes.

## Evolução do lote — 16/11/2026

Usuário pediu ampliar o cadastro e confirmou novos lotes **liberados**, com possibilidade de bloqueio posterior. A tela de Lotes passa a abrir em consulta, com filtros de identificação, produto e qualidade/validade, ação Novo lote e edição separada. Número interno continua sendo o código, único por produto na empresa, com até 20 caracteres; descrição continua obrigatória, com até 120. O vínculo com produto não muda após a criação.

Migration 008 acrescenta datas de fabricação/validade (sem horário), lote do fabricante (80), fabricante (120) e observações (1000), todos opcionais. Campos desconhecidos ficam nulos; ausência de validade não comprova prazo ilimitado. Quando ambas são conhecidas, fabricação não pode ser posterior à validade. Na migration 008, fabricante era referência textual. A migration 009 evolui para vínculo estruturado, preservando o texto anterior; veja [parceiros](parceiros.md). Lote do fabricante preserva a identificação externa e não substitui a unicidade do número interno.

`StockCatalogService` permanece proprietário da gravação e da auditoria cadastral, com versão otimista e SQL parametrizado. Metadados omitidos por contratos anteriores são preservados em edição; o formulário atual envia explicitamente os campos para permitir correção/limpeza. Dados de lote não são aceitos em outros tipos de cadastro. SEM-LOTE não recebe datas/metadados/qualidade alterada. Corrigir datas de lote existente exige também `estoque.qualidade`, verificada no vínculo sob lock da mesma transação; outros textos continuam sob `cadastros.gerir`. Isso impede estender a validade só com um acesso básico de manutenção.

Ação Qualidade e histórico usa `StockLotQualityService`: Liberado, Em quarentena, Bloqueado ou Reprovado, com motivo, versão e chave idempotente. Qualidade não é alterada pelo formulário de metadados. A decisão vale para o lote inteiro, em todas as unidades da empresa; a tela informa esse alcance. Histórico conserva estado anterior/novo, instante UTC, executor por UUID e motivo. Somente os administradores explicitamente autorizados concedem a permissão por unidade; a migration não promove contas. A consulta do histórico exige consulta de cadastros e respeita a empresa.

Regras de uso e concorrência em [estoque](estoque.md#validade-e-qualidade-integral-do-lote--16112026); ajuda contextual em [interface](../arquitetura/interface.md#ajuda-contextual-de-campos--16112026). Esta entrega não conclui a ERP-044 nem implementa inspeção/laboratório, FEFO automático, descarte ou produção funcional.

## Tipo do produto — 16/11/2026

Classificação operacional compartilhada pela empresa, de propriedade do Estoque: MP (matéria-prima), PI (produto intermediário/semielaborado), PA (produto acabado), MC (material de consumo), EM (embalagem), RV (mercadoria para revenda) e OT (outros). Campo opcional; nulo significa não informado, diferente de Outros. Migration 011 conserva os produtos existentes sem classificação; não inferir tipo pelo nome ou pelos movimentos.

Inclusão/edição exigem `cadastros.gerir`; consulta/filtro usam `cadastros.consultar` na unidade autorizada. Edição segue versão otimista e auditoria atômica, sem reescrever movimentos/saldos. Contratos antigos que omitem os metadados de produto preservam a classificação; o formulário envia explicitamente o campo. O tipo pode ser corrigido com conferência pelo responsável.

O tipo descreve o uso principal do item. Não substitui grupo/família, NCM, classificação fiscal, unidade de medida, controle de lote ou qualidade; não é código fiscal. Não gera movimentos nem define sozinho permissão para comprar, vender, consumir ou produzir. Um produto acabado pode ser componente de outro processo; restrições de roteiro/consumo dependem dos futuros casos de uso de produção. Tela oferece ajuda com conceito e exemplos e filtro de tipo na consulta.

Evidência local: `scripts/Test-Local.ps1` aprovado em 16/11/2026 (14 testes, incluindo cenários PostgreSQL/HTTP). `ProductTypeChecks` verifica opções, ausência de classificação inferida, contrato anterior, reclassificação com saldo/movimento preservado, versão, permissões e constraint. `ProductTypeHttpChecks` verifica formulário, edição, validação e filtros. Migration 011 aplicada localmente; compilação Release sem avisos/erros, prontidão HTTP 200 e apresentação conferida em desktop/500 px. Manual atualizado. Aceite humano permanece pendente em [estoque](../validacao/estoque.md#tipo-do-produto--validação-humana-pendente).
