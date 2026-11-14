# Segurança, Empresas e Auditoria

* A empresa ativa é validada contra os vínculos do usuário ou integração em cada caso de uso. Um `empresa_id` recebido não concede acesso por si só. Consultas, comandos, resultados idempotentes e relatórios respeitam esse escopo.
* A UI usa autenticação por cookie seguro; integrações usam bearer tokens validados quanto a emissor, audiência, assinatura e expiração. Credenciais de integração têm permissões e empresas explícitas. A identidade efetiva vem do contexto autenticado, nunca de campos livres do comando.
* Exigir HTTPS e proteção contra CSRF nos endpoints autenticados por cookie aplicáveis. Segredos ficam fora do repositório. A conta de execução do banco tem privilégios mínimos e não altera DDL; migrations usam credencial própria.
* Schemas e bibliotecas estabelecem organização, mas não isolamento de segurança entre módulos sob a mesma credencial. Escritas cruzadas são impedidas por contratos, revisão e verificações de dependência na CI. Leituras entre módulos usam contratos de consulta ou projeções documentadas.
* Auditoria crítica é gravada na mesma transação dos efeitos. A conta de execução pode inserir e consultar, mas não alterar ou apagar os registros. Administradores do banco ainda podem modificá-los; acessos privilegiados exigem controle e auditoria.
* O registro contém empresa, identidade efetiva, instante em `timestamptz`, origem, correlação, chave da operação e motivo. Payloads são limitados ao necessário, sem senhas, tokens ou dados pessoais excessivos. Retenção e acesso seguem a política de dados do negócio.

## Refinamento de Escopo por Filial

O requisito de quatro filiais está registrado em [empresas e filiais](../dominio/empresas-e-filiais.md). A modelagem inicial por empresa deve ser ampliada com validação de acesso por estabelecimento antes dos cadastros funcionais; a regra confirmada trata filiais como extensões da empresa matriz. A migration 002 e o serviço compartilhado `AccessService` validam empresa, estabelecimento, usuário ativo e permissão por operação.

## Acesso Inicial — Sprint 02

Identidade e organização compartilhadas residem em `infra.usuarios`, `infra.empresas`, `infra.estabelecimentos` e `infra.acessos`. Os módulos continuam proprietários de suas tabelas de negócio. Matriz e filiais compartilham `empresa_id`; permissões são explícitas por estabelecimento e não se propagam automaticamente da matriz.

A autenticação web usa Razor Pages e cookie HttpOnly/SameSite Strict de 30 minutos, com Secure obrigatório fora de Development. Senhas usam o PasswordHasher do ASP.NET Core; cinco falhas bloqueiam novas autenticações por cinco minutos. Formulários de login e logout usam antiforgery. O serviço de aplicação consulta os vínculos e o estado ativo em cada operação protegida, inclusive quando chamado por uma tela ou API com cookie.

O endpoint de consulta de escopo `/api/acesso/empresas/{empresaId}/estabelecimentos/{estabelecimentoId}` exige autenticação e a mesma permissão `cadastros.consultar` utilizada na tela `/acesso`. Ele é uma consulta interna da aplicação web. Bearer tokens e integrações externas continuam previstos na ERP-053; não expor esse protótipo como API externa de integração.

O bootstrap administrativo existe apenas para `ofir_dev` em loopback:55432. Não fornece cadastro público nem cria filiais reais automaticamente. Gestão de usuários, recuperação/troca de senha e provisionamento de produção ainda exigem suas telas e procedimentos próprios; a implementação atual é a base de acesso local, não uma liberação para produção.