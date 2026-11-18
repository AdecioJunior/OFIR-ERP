# Segurança, Empresas e Auditoria

Recebimentos 1:N (17/11/2026): consulta/lista/detalhes exigem `estoque.consultar`; inclusão, manipulação da lista, conferência e confirmação exigem `estoque.movimentar` na unidade. O servidor limita a 100 itens e valida a posição completa, fornecedor e depósito padrão, inclusive antes de devolver replay. FKs compostas impedem vínculos de outra unidade/empresa. POSTs têm antiforgery; o retorno à OP aceita somente URL local. Estorno mantém `estoque.estornar` e as validações do movimento proprietário. Cabeçalho/itens são imutáveis; não há concessão de acesso ou reagrupamento de dados anteriores.

Painel de apoio da OP (17/11/2026): consulta exige gestão de produção, consulta de estoque na unidade e material pertencente ao roteiro liberado selecionado. Não aceitar produto arbitrário nem contexto de outra empresa/unidade. Respostas são `no-store`; nomes são inseridos como texto, não HTML. Atualização parcial de materiais permanece POST com antiforgery e a autorização existente; não cria reserva/ordem. Abas de operação de apoio usam URLs internas, com `ReturnUrl` local validada antes de exibir ou confirmar a movimentação. Entrada mantém suas permissões e chave própria. Notificações de retorno só são aceitas da mesma origem e de janelas abertas pelo próprio fluxo; a janela de apoio confere origem e conta antes de focar a OP. Essas notificações apenas atualizam consulta, sem executar comandos de negócio.

Na preparação da OP, `producao.gerir` permite conferir necessidades e disponibilidade somente dos materiais da composição de um roteiro liberado na unidade autorizada. A consulta não oferece busca geral de produtos/saldos nem consulta a outras unidades. Acesso por roteiro inexistente ou de outro escopo é rejeitado. Abrir a tela de estoque por material continua exigindo `estoque.consultar`; sem essa permissão, a conferência operacional da OP permanece disponível, mas o link não é exibido.

Fluxo configurado de produção (17/11/2026): configurar fases, liberar/empenhar e encerrar/cancelar OP exigem `producao.gerir` na unidade. Iniciar/apontar mantém responsável autenticado e `producao.apontar`. Aprovar quantitativamente a entrada exige `estoque.qualidade` na unidade e recurso apontamento da OP autorizado antes do replay; a tela também exige consulta de produção. Não concede permissões automaticamente nem altera a autorização global do lote. Perdas e aprovações usam motivos limitados; evitar dados pessoais. Eventos de qualidade são imutáveis. Regras completas em [produção](../dominio/producao.md#fluxo-vigente-autorizado--17112026).

As decisões para minimizar, localizar, corrigir e destinar dados pessoais ao longo da evolução estão em [Privacidade e LGPD](privacidade.md). Aplicam-se também a auditoria, relatórios e integrações; a base de acesso atual não representa conformidade completa.

* A empresa ativa é validada contra os vínculos do usuário ou integração em cada caso de uso. Um `empresa_id` recebido não concede acesso por si só. Consultas, comandos, resultados idempotentes e relatórios respeitam esse escopo.
* A UI usa autenticação por cookie seguro; integrações usam bearer tokens validados quanto a emissor, audiência, assinatura e expiração. Credenciais de integração têm permissões e empresas explícitas. A identidade efetiva vem do contexto autenticado, nunca de campos livres do comando.
* Exigir HTTPS e proteção contra CSRF nos endpoints autenticados por cookie aplicáveis. Segredos ficam fora do repositório. A conta de execução do banco tem privilégios mínimos e não altera DDL; migrations usam credencial própria.
* Schemas e bibliotecas estabelecem organização, mas não isolamento de segurança entre módulos sob a mesma credencial. Escritas cruzadas são impedidas por contratos, revisão e verificações de dependência na CI. Leituras entre módulos usam contratos de consulta ou projeções documentadas.
* Auditoria crítica é gravada na mesma transação dos efeitos. A conta de execução pode inserir e consultar, mas não alterar ou apagar os registros. Administradores do banco ainda podem modificá-los; acessos privilegiados exigem controle e auditoria.
* O registro contém empresa, identidade efetiva, instante em `timestamptz`, origem, correlação, chave da operação e motivo. Payloads são limitados ao necessário, sem senhas, tokens ou dados pessoais excessivos. Retenção e acesso seguem a política de dados do negócio.

## Refinamento de Escopo por Filial

O requisito de quatro filiais está registrado em [empresas e filiais](../dominio/empresas-e-filiais.md). A modelagem inicial por empresa deve ser ampliada com validação de acesso por estabelecimento antes dos cadastros funcionais; a regra confirmada trata filiais como extensões da empresa matriz. A migration 002 e o serviço compartilhado `AccessService` validam empresa, estabelecimento, usuário ativo e permissão por operação.

## Acesso Inicial — Sprint 02

Decisão operacional de 16/11/2026: uma empresa por instalação, matriz e filiais. Migration 012 revoga INSERT/DELETE/TRUNCATE em `infra.empresas` para a conta runtime; ela mantém somente configuração da existente. Provisionamento usa credencial própria e o bootstrap local recusa outra empresa em vez de criar uma segunda. `empresa_id` e autorização por unidade continuam protegendo todos os vínculos. Filiais e depósitos não recebem permissões por mera seleção ou cadastro.

Identidade e organização compartilhadas residem em `infra.usuarios`, `infra.empresas`, `infra.estabelecimentos` e `infra.acessos`. Os módulos continuam proprietários de suas tabelas de negócio. Matriz e filiais compartilham `empresa_id`; permissões são explícitas por estabelecimento e não se propagam automaticamente da matriz.

A autenticação web usa Razor Pages e cookie HttpOnly/SameSite Strict com janela de 30 minutos e renovação deslizante por requisições autenticadas, com Secure obrigatório fora de Development. Senhas usam o PasswordHasher do ASP.NET Core; cinco falhas bloqueiam novas autenticações por cinco minutos. Formulários de login e logout usam antiforgery. O serviço de aplicação consulta os vínculos e o estado ativo em cada operação protegida, inclusive quando chamado por uma tela ou API com cookie.

O endpoint de consulta de escopo `/api/acesso/empresas/{empresaId}/estabelecimentos/{estabelecimentoId}` exige autenticação e a mesma permissão `cadastros.consultar` utilizada na tela `/acesso`. Ele é uma consulta interna da aplicação web. Bearer tokens e integrações externas continuam previstos na ERP-053; não expor esse protótipo como API externa de integração.

O bootstrap administrativo existe apenas para `ofir_dev` em loopback:55432. Não fornece cadastro público nem cria filiais reais automaticamente. Recuperação administrativa de senha e provisionamento de produção continuam pendentes; a implementação local não representa liberação para produção.

## Administração de acessos — evolução de 15/11/2026

Evolução autorizada em 16/11/2026: administração central de acessos de filiais a partir da matriz. Exigir conjuntamente `acessos.gerir` e `organizacao.gerir` na matriz ativa, validar a filial ativa da mesma empresa/matriz e limitar concessões às permissões conhecidas que o administrador possui na matriz (sem `organizacao.gerir` em filial). A escolha da filial é explícita; não há herança ou concessão em massa. O próprio vínculo em filial pode ser configurado por essa autoridade da matriz, preservando o vínculo administrativo da matriz. Na administração comum da unidade, continuam proibidos editar o próprio acesso e conceder permissões não possuídas. Auditoria/versão e verificação da autoridade ficam na transação, com IDs da unidade alvo e conta, sem nomes/logins. A consulta central mostra somente contas já vinculadas à mesma empresa para administrar seus acessos, nunca busca global por login.

O primeiro incremento de estoque acrescenta permissões explícitas de consulta e movimentação, mantendo autorização por unidade e antes de recuperar resultados idempotentes. A fonte de [estoque](../dominio/estoque.md#primeiro-incremento-da-sprint-03--entradas-e-saídas) registra seus contratos, limites e dados pessoais; não há concessão geral de acesso pela migration.

`/usuarios` exige `acessos.gerir` na unidade selecionada, verificada também nos casos de uso. A tela cria contas com vínculo inicial e permite conceder ou suspender permissões por estabelecimento. Não altera nome, situação global ou senha de outra conta: a identidade pode atender várias empresas. Contas existentes só são localizadas por vínculos em unidades da mesma empresa que o administrador também pode gerir; não existe busca global por login nem associação automática de conta encontrada em outra empresa.

Na administração comum da unidade, o administrador concede somente permissões conhecidas que já possui nessa unidade; não pode modificar um vínculo que contenha permissões superiores às suas, nem editar o próprio vínculo. Suspender acesso esvazia as permissões da unidade, preservando o vínculo e as referências de auditoria. As alterações usam versão otimista, autorização e auditoria na mesma transação. A aplicação reconsulta permissões a cada operação; suspender uma unidade não encerra os acessos legítimos às demais.

Novas filiais não herdam administração. O cadastro oferece concessão inicial separada e explícita ao criador, exigindo `acessos.gerir` na matriz; a opção de conceder cadastros também exige essas permissões na matriz. A migration 004 não promove usuários existentes. Reexecutar o bootstrap local concede `acessos.gerir` somente ao administrador local conhecido, na matriz local, preservando sua senha; para uma filial já existente, a atribuição inicial pode ser feita pela administração central da matriz descrita acima, com seleção explícita da filial.

Contas novas exigem troca de senha antes dos casos de uso protegidos. A senha inicial e a nova têm de 12 a 256 caracteres; a troca exige senha atual válida e confirmação na tela. Erros não reproduzem os valores no HTML. Trocar a senha incrementa a versão da sessão, invalida cookies antigos e identidades usadas diretamente na aplicação e exige novo login. A verificação HTTP da sessão não substitui autorização na aplicação. Recuperação de senha perdida, MFA da aplicação e administração global de identidades não fazem parte desta entrega.

### Permissões de transferências — ERP-035

A ERP-035 acrescenta `estoque.expedir`, `estoque.receber` e `estoque.destinar`, por estabelecimento, sem promoção automática pela migration. A consulta requer `estoque.consultar`. Origem expede; destino recebe e destina suas ocorrências; origem confirma e avalia o retorno. Cada ação valida a ponta responsável e o vínculo com a transferência/ocorrência antes do replay idempotente. O seletor de destino da expedição permite somente identificação de depósitos/endereço de outras unidades da mesma empresa, sem permitir suas consultas de saldo ou comandos. Regras completas em [estoque](../dominio/estoque.md#transferências-implementadas--erp-035).

### Permissões de qualidade do lote — 16/11/2026

A evolução de lotes acrescenta `estoque.qualidade`: permite alterar a autorização de uso do lote compartilhado pela empresa, a partir de uma unidade explicitamente autorizada. A tela alerta que afeta todas as unidades; não é permissão restrita ao saldo local. Dados cadastrais continuam com `cadastros.gerir`, mas corrigir fabricação/validade de lote existente exige também qualidade no vínculo já bloqueado da transação. Consulta de lote/histórico exige `cadastros.consultar`; estoque continua exigindo suas permissões próprias. A migration 008 não concede permissões; o bootstrap apenas acrescenta qualidade ao administrador local conhecido, preservando senha e vínculos existentes.

### Inventário inicial da identidade

O proprietário é a infraestrutura compartilhada de identidade. `id` localiza a conta; login identifica a autenticação, nome permite exibição, hash verifica a senha, e situação/contadores/bloqueio/versão/troca obrigatória controlam a segurança. Vínculos definem empresas, unidades e permissões. Senhas em claro só transitam durante a submissão e não são persistidas. Nome e login são exibidos apenas ao próprio titular e aos administradores no escopo descrito; não são copiados para a auditoria. A auditoria usa IDs e metadados explicitamente tipados, sem serialização genérica do resultado dos casos de uso.

Finalidade: autenticação, autorização e responsabilização de operações. Base legal e retenção concretas ainda precisam ser validadas pelo responsável pelo tratamento antes de dados reais. Nesta fase, usar contas sintéticas. A suspensão de um vínculo não elimina a identidade; correção de nome/login, destinação e retenção dos vínculos/auditorias seguem os [requisitos de privacidade](privacidade.md), com procedimentos ainda pendentes. Não há exportação pública ou entrega externa dos dados de identidade nesta implementação.

## Parceiros e origem — 16/11/2026

Parceiros são compartilhados pela empresa, consultados com `cadastros.consultar` e mantidos com `cadastros.gerir`, sempre a partir de unidade autorizada. Seletores de estoque admitem `estoque.consultar` e expõem apenas identificação mínima. Papel comercial não concede acesso ao sistema. Origem e detalhes respeitam empresa/unidade do movimento. Auditoria do parceiro registra IDs, versão, papéis e situação, sem copiar nomes. Ver [parceiros](../dominio/parceiros.md).

Evolução PF/PJ (migration 010): documento integral exige `cadastros.gerir` também na consulta de edição; listagem geral e seletores não selecionam CPF/CNPJ no SQL. Nenhum documento pessoal é acrescentado à auditoria ou aos movimentos. O serviço de validação não envia dados à Receita nem a terceiros. Inventário e retenção em [parceiros](../dominio/parceiros.md#evolução-pfpj--16112026).


## Retomada após autenticação — 16/11/2026

Login preserva ReturnUrl local no formulário e retorna à página interrompida; destinos externos/protocol-relative são rejeitados com retorno ao Início. Não reproduzir automaticamente o POST. A validade deslizante renova o cookie nas requisições durante o uso; digitação sem requisições não prolonga a sessão e a verificação de usuário/versão/permissões continua em cada operação.

Formulários idempotentes de estoque preservam na mesma aba os campos operacionais explicitamente permitidos e a chave original antes do envio. Após login da mesma conta e retorno à mesma rota/empresa/unidade/ação, repor os campos com antiforgery novo, pedir conferência e confirmação explícita. Confirmação no servidor fornece reconhecimento da chave para eliminar o rascunho; cancelamento e saída explícita também eliminam. Outra conta não recupera esse rascunho. Falha de armazenamento impede o envio com aviso, evitando prometer recuperação indisponível. Sem JavaScript, não há recuperação do preenchimento. Inventário e limite em [privacidade](privacidade.md).


## Produção — Sprint 04

Permissões por unidade: `producao.consultar` (consulta e opções mínimas de materiais/responsáveis), `producao.gerir` (fases/postos/roteiros, liberação da ordem e responsável planejado antes do início), `producao.apontar` (iniciar/apontar etapas atribuídas à própria conta) e `producao.estornar` (compensar um apontamento vigente autorizado). Nenhuma permissão de produção é concedida pela migration. Bootstrap local acrescenta somente ao administrador conhecido na matriz; concessões a filiais/contas são explícitas pela administração existente.

Empresa/unidade, identidade ativa/versão e permissão são verificadas na transação, antes de recuperar resultado idempotente. Operador não escolhe livremente quem executou a fase: o executor é a conta autenticada, validada como responsável atual. Roteiros/ordens não permitem postos ou responsáveis de outra unidade. Mudar o cadastro não altera a cópia operacional preservada na ordem. Movimentos vinculados à produção não admitem estorno isolado. Nomes são exibidos no contexto autorizado; logs/outbox não copiam payloads pessoais. Inventário em [privacidade](privacidade.md#produção--responsáveis-e-histórico-sprint-04).


Empenhar e liberar materiais da ordem exige `producao.gerir`, sem conceder acesso a reservas manuais alheias. Apontar consumo real continua exigindo responsável autenticado e `producao.apontar`; estorno usa `producao.estornar`. Recurso ordem/etapa e unidade são conferidos antes do replay. Consumo só aceita produtos da etapa copiada na ordem; IDs/quantidades previstos do navegador não redefinem composição, estoque reservado de outras etapas ou unidades base. Campo real e confirmação de liberar sobras integram a recuperação temporária do envio; checkbox recuperado não altera o valor oculto falso de fallback.
