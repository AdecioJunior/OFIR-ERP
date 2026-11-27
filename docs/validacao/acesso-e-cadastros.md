# Validação humana de acesso e cadastros

**Aceite funcional — 23/11/2026:** usuário declarou validados os fluxos atuais de cadastros, acessos, estoque e produção por OP direta (item 1 da revisão de evolução). A pendência funcional anterior desses fluxos está substituída por este aceite. O roteiro e as evidências anteriores ficam preservados; esta declaração não registra nova execução de cada cenário nem amplia a decisão de uso industrial. Fonte de estado nas Sprints 02/03/04 e em [planejamento](../planejamento/README.md).

**Estado em 15/11/2026: pendente.** O usuário autorizou continuar o desenvolvimento antes desta validação. Os testes automatizados não representam aceite humano da ERP-021, dos fluxos cadastrais ou da fábrica.

## Preparação

Revisão de 16/11/2026, ainda pendente de aceite humano:

- [ ] Confirmar que produtos, unidades, depósitos, endereços, lotes, parceiros, filiais e usuários abrem em consulta, sem formulário de inclusão, com Novo/Nova e edição na linha.
- [ ] Conferir salvar/cancelar voltando à consulta e acesso direto ao formulário negado para quem apenas consulta.
- [ ] Configurar a empresa única, conferir a matriz padrão Matriz e cadastrar somente filiais dessa empresa.
- [ ] Conferir a unidade proprietária visível no formulário e lista de depósitos; criar em uma filial e garantir que não aparece na matriz.
- [ ] Conferir bloqueio de transferência com depósito incompatível com a filial de destino, sem alterar saldo nem confirmar operação.

Usar o [ambiente local](../operacao/ambiente-local.md) com dados sintéticos. A migration 004 é aplicada antes de subir o host. Reexecutar `scripts/Initialize-LocalAccess.ps1`, com o host parado, habilita administração de acessos no administrador local sem redefinir sua senha. Nenhuma unidade real é criada automaticamente.

## Roteiro

1. Entrar com o administrador local: uma unidade autorizada leva ao Início; várias levam à seleção. Conferir empresa/unidade no cabeçalho, abrir Produtos pelo menu, voltar ao Início e trocar de unidade. Confirmar que as telas mantêm o contexto e que duas abas podem trabalhar em unidades distintas. Em tela pequena, expandir/recolher Menu principal. Validar sair pelo cabeçalho e entrar novamente.
2. Em Usuários e permissões, criar uma conta de teste com consulta de cadastros e senha inicial de pelo menos 12 caracteres. Em outro navegador/perfil, entrar com essa conta: deve exigir troca da senha antes dos cadastros. Trocar e entrar novamente; conferir que a senha anterior não autentica.
3. Com a conta de consulta, conferir que o menu mostra cadastros e não apresenta administração. Consultar cadastros e confirmar que escrita e administração de acessos são negadas, inclusive ao abrir diretamente as URLs. Não basta esconder botões.
4. Como administrador, conceder manutenção de cadastros à conta de teste, atualizar a tela dela e confirmar a nova capacidade. Tentar alterar o próprio vínculo administrativo: a tela deve preservar esse acesso.
5. Criar uma filial sintética a partir da matriz. Conferir que não há herança automática de acesso; quando necessárias, selecionar explicitamente as opções de cadastro e administração para o criador autorizado. Na filial administrável, vincular a conta de teste já conhecida e conferir o acesso somente às unidades autorizadas.
6. Suspender a conta de teste somente em uma unidade, desmarcando suas permissões. Na sessão já aberta, a próxima operação nessa unidade deve ser negada, preservando acesso às demais unidades autorizadas.
7. Preparar um cenário sintético com unidade de medida, produto, depósito, endereço e lote; editar, inativar/reativar e conferir mensagens de duplicidade/conflito. Validar produto sem lote e depósito com endereço padrão. Conferir o vínculo com empresa e filial.
8. Trocar a própria senha com duas sessões abertas. Após a troca, exigir novo login na outra sessão antes de novas operações protegidas. Senhas não devem reaparecer nas páginas de erro.

## Registro do aceite

Registrar data, responsável, versão/commit validado, navegador, cenários executados, resultado e problemas encontrados. Não anexar senhas nem dados pessoais reais. Vincular a evidência à [Sprint 02](../planejamento/sprints/02-acesso-e-cadastros.md); enquanto faltar esse registro, ERP-021 continua em validação.

A validação industrial de dispositivo/rede permanece na ERP-012 e o refinamento operacional na ERP-013. Este roteiro não substitui essas verificações nem a decisão de liberação do piloto.


## Administração central de filiais — aceite humano pendente

Na matriz, com acesso a organização e administração de usuários, selecionar explicitamente uma filial em Usuários e permissões. Editar a própria conta nessa filial e conceder consulta/recebimento; conferir que o vínculo na matriz não muda e nenhuma outra filial recebe permissões. Confirmar o menu de estoque e a ação Receber nos detalhes de uma transferência destinada a essa filial.

Conferir limites: administrador sem autoridade da organização não administra filiais pela matriz; não conceder permissão ausente na matriz nem configurar organização na filial; edição comum continua preservando o próprio vínculo. Recarregar após conflito de versão. Ver contrato em [segurança](../arquitetura/seguranca.md).

Evidência técnica de 16/11/2026: suíte completa aprovada (14 testes, cenários internos PostgreSQL/HTTP). Administração central cobre própria conta na filial, preservação da matriz, rejeição de outra empresa/unidade, permissões superiores, usuário externo, ausência/revogação da autoridade e conflito concorrente de versão, com auditoria por IDs. Fluxo HTTP confere formulário, gravação e menu de estoque da filial; Chrome local confirmou concessão explícita de consulta/recebimento preservando acessos anteriores. Aceite humano continua pendente.
