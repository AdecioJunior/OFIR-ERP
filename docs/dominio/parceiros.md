# Parceiros — fornecedores e fabricantes

ERP-103 (23/11/2026) reutiliza o fornecedor deste cadastro no pedido e no recebimento vinculado, sem duplicar pessoa/documento. Compra não mantém parceiros; manutenção continua sob permissões cadastrais próprias. [Compras](compras.md).

## Escopo autorizado em 16/11/2026

Usuário aprovou cadastro estruturado de parceiros com papéis Fornecedor e Fabricante, vínculo do fabricante ao lote e fornecedor separado na entrada/recebimento. Uma empresa pode exercer ambos; quem vende/entrega pode ser diferente de quem fabrica. O mesmo lote pode chegar por fornecedores diferentes, portanto fornecedor pertence à entrada, não ao cadastro do lote.

## Propriedade e campos

O cadastro empresarial compartilhado pertence à infraestrutura de cadastros comuns (`infra.parceiros`), sem depender de Compras, Estoque ou de identidades de login. Campos: UUID estável, empresa, código de até 20 caracteres, nome completo/razão social de até 150, nome fantasia opcional para PJ de até 150, papéis, situação e versão. Exigir ao menos um papel. A evolução PF/PJ abaixo adiciona identificação fiscal; contatos, endereço, dados bancários e vínculo de conta exigem incrementos próprios. Não deduplicar pessoas/empresas por nome.

O módulo Estoque mantém somente vínculos UUID nos lotes/entradas. Usa `PartnerDirectory` para validar papel, empresa e situação dentro da sessão transacional fornecida pelo caso de uso, e para resolver nomes na leitura. Não escreve em `infra.parceiros`. Identificadores de fabricante/fornecedor e FKs compostas preservam empresa e papel. Papel já referenciado não pode ser retirado; inativação preserva vínculos e permite leitura/replay, impedindo novas associações.

## Uso e preservação histórica

Consulta/manutenção seguem `cadastros.consultar`/`cadastros.gerir` na unidade autorizada; o cadastro é compartilhado pela empresa, como produtos. O seletor operacional oferece apenas identificação mínima no escopo de consulta de cadastros ou de estoque, sem expor outros dados futuros do parceiro.

Fabricante do lote é selecionado entre parceiros com esse papel. Fabricante desconhecido pode ficar vazio. Texto anterior permanece como informação legada, sem associação automática; vinculação é explícita. Depois de um fabricante estruturado já estar vinculado a lote movimentado, não substituí-lo nem apagá-lo pelo formulário comum. Complementar um lote ainda sem vínculo é permitido com conferência explícita, preservando a referência anterior.

Entradas manuais podem registrar fornecedor e referência operacional do documento de origem (até 120 caracteres), inclusive referência sem fornecedor conhecido. A associação é opcional para permitir entradas internas. Origem é imutável e confirmada junto a saldo, movimento, auditoria e idempotência. Não usar fornecedor em saída livre nem copiar o fornecedor original para uma transferência interna. Detalhes preserva o vínculo à entrada; o estorno não apaga a origem nem inventa outro recebimento. Não há pedido de compra, contas a pagar, documento fiscal ou recebimento comercial completo nesta evolução.

## Privacidade desde a criação

Nome/razão social e fantasia identificam a contraparte comercial; podem conter dados pessoais, por exemplo de empresário individual. Usar código e UUID como identificação interna, sem documento pessoal na chave. Finalidade: identificar origem e responsabilidade comercial do material. Base legal e retenção dependem dos tratamentos reais e permanecem a validar pelo responsável antes de dados reais, conforme [privacidade](../arquitetura/privacidade.md).

Leitura é restrita à empresa e às permissões indicadas; não há busca global, exportação ou envio externo. Auditoria recebe IDs, versão, papéis e situação, sem copiar nomes. Hash idempotente da entrada inclui IDs e referência informada, sem guardar payload. Referência do documento é texto operacional, sem nomes/contatos pessoais desnecessários; não vai para logs. Correções de nome ocorrem no proprietário, sem reescrever movimentos. Inativação não é eliminação; destinação de atributos dispensáveis e cópias legadas exige procedimento próprio preservando IDs, FKs e proteção contra reenvios. Prazos não são presumidos ilimitados pelo uso em rastreabilidade.

## Evidência local — 16/11/2026

`scripts/Test-Local.ps1` aprovado: compilação Release sem avisos/erros e suíte completa com PostgreSQL real descartável e formulários HTTP. `PartnerChecks` cobre empresa/permissões, papéis, múltiplos fornecedores por lote, imutabilidade, legado, idempotência, rollback e concorrência com inativação; `PartnerHttpChecks` cobre consulta/manutenção, seletores, entrada, detalhes, filtros e recuperação de confirmação pendente. Migration 009 aplicada no ambiente local; host responde prontidão HTTP 200. Conferência visual com dados sintéticos em desktop e largura de 500 px, além do manual PDF atualizado. Aceite humano continua pendente no [roteiro](../validacao/estoque.md).

## Evolução PF/PJ — 16/11/2026

Migration 010 acrescenta tipo de pessoa F/J e documento fiscal opcional, normalizado sem pontuação e com letras maiúsculas. CPF exige 11 dígitos e verificadores válidos; CNPJ aceita formato numérico e alfanumérico de 14 posições, conforme [manual técnico da Receita Federal](https://www.gov.br/receitafederal/pt-br/centrais-de-conteudo/publicacoes/documentos-tecnicos/cnpj/manual-dv-cnpj.pdf). Verificação local não comprova existência, titularidade ou regularidade fiscal. Unicidade do documento por empresa inclui parceiros inativos e ambos os papéis; nunca unir registros automaticamente. Duplicidade concorrente é protegida pelo índice único.

Novos formulários exigem escolher PF/PJ; documento permanece opcional para cadastro preliminar e origem desconhecida. Registros anteriores conservam tipo nulo até conferência, sem dedução a partir do nome. PF usa nome completo e não admite nome fantasia. Edição mantém o UUID e os vínculos de lotes/entradas; nenhuma migração reescreve esses vínculos. A identificação não implementa processo de compras, emissão fiscal ou financeiro.

Inventário: tipo permite escolher identificação de pessoa/organização; CPF/CNPJ identifica a contraparte e evita duplicidade. Proprietário e finalidade são os do cadastro comum. Documento integral é acessível apenas à manutenção (`cadastros.gerir`) no escopo empresarial; consulta geral, seletores e movimentos não recebem documento. Não buscar documento por URL, não enviá-lo a serviço externo e não copiar para auditoria/logs. Nome e documento continuam localizáveis/corrigíveis pelo UUID no proprietário; destinação de atributos pode preservar UUID e vínculos, com procedimento privilegiado ainda pendente. Base legal, necessidade de preenchimento e retenção devem ser validadas pelo responsável antes de dados reais; não assumir prazo ilimitado nem consentimento universal.

Verificação em 16/11/2026: suíte completa `scripts/Test-Local.ps1` aprovada (14 testes, incluindo cenários PostgreSQL/HTTP), compilação Release sem avisos/erros. Testes verificam documento inválido, normalização, CNPJ alfanumérico, duplicidade concorrente e parceiro inativo, edição autorizada, ausência de documento em seletores/auditoria e preservação da entrada após correção do nome. Migration 010 aplicada no ambiente local e prontidão HTTP 200. Manual operacional atualizado; validação humana permanece pendente.
