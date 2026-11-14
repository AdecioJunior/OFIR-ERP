# Segurança, Empresas e Auditoria

* A empresa ativa é validada contra os vínculos do usuário ou integração em cada caso de uso. Um `empresa_id` recebido não concede acesso por si só. Consultas, comandos, resultados idempotentes e relatórios respeitam esse escopo.
* A UI usa autenticação por cookie seguro; integrações usam bearer tokens validados quanto a emissor, audiência, assinatura e expiração. Credenciais de integração têm permissões e empresas explícitas. A identidade efetiva vem do contexto autenticado, nunca de campos livres do comando.
* Exigir HTTPS e proteção contra CSRF nos endpoints autenticados por cookie aplicáveis. Segredos ficam fora do repositório. A conta de execução do banco tem privilégios mínimos e não altera DDL; migrations usam credencial própria.
* Schemas e bibliotecas estabelecem organização, mas não isolamento de segurança entre módulos sob a mesma credencial. Escritas cruzadas são impedidas por contratos, revisão e verificações de dependência na CI. Leituras entre módulos usam contratos de consulta ou projeções documentadas.
* Auditoria crítica é gravada na mesma transação dos efeitos. A conta de execução pode inserir e consultar, mas não alterar ou apagar os registros. Administradores do banco ainda podem modificá-los; acessos privilegiados exigem controle e auditoria.
* O registro contém empresa, identidade efetiva, instante em `timestamptz`, origem, correlação, chave da operação e motivo. Payloads são limitados ao necessário, sem senhas, tokens ou dados pessoais excessivos. Retenção e acesso seguem a política de dados do negócio.

## Refinamento de Escopo por Filial

O requisito de quatro filiais está registrado em [empresas e filiais](../dominio/empresas-e-filiais.md). A modelagem inicial por empresa deve ser ampliada com validação de acesso por estabelecimento antes dos cadastros funcionais; a estrutura organizacional ainda depende de confirmação do negócio.
