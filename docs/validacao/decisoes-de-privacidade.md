# Decisões de privacidade para o piloto

Estado: responsável provisório definido pelo usuário; prazos e critérios pendentes de acordo com cada cliente. O usuário, responsável pelo projeto, assumiu essas definições por enquanto e combinará o conteúdo com o cliente. Este quadro ajuda a decidir; não fixa prazos nem autoriza exclusões.

Exemplo de decisão: quando um operador deixar a empresa, desativar o acesso imediatamente é diferente de apagar a referência dele nos apontamentos antigos. A operação pode precisar manter a rastreabilidade, mas isso não significa guardar todos os atributos pessoais para sempre. Outro exemplo: CPF/CNPJ do fornecedor fica no cadastro; não precisa ser copiado para cada consumo.

| Categoria | O que existe | Decisão a registrar |
| --- | --- | --- |
| Contas e permissões | Nome, login, hash, vínculos por unidade | Quem desativa ao desligamento; quais atributos manter e por qual finalidade/prazo |
| Parceiros | Nome, PF/PJ e documento opcional | Quando documento é necessário; fundamento e prazo por obrigação do negócio |
| Produção e estoque | Responsáveis por UUID, eventos e motivos operacionais | Por quanto tempo manter rastreabilidade; como retirar atributos dispensáveis sem quebrar o histórico |
| Auditoria e idempotência | Identificadores, metadados e assinaturas | Prazo justificado; destinação privilegiada que preserve integridade e proteção contra repetição |
| Logs e relatórios | Diagnóstico mínimo, cópias geradas | Quem acessa; prazo; descarte; tratamento de exportações |
| Backups | Cópia integral protegida | Responsável, destino, retenção; como reaplicar restrições ao restaurar |

Para cada linha, preencher responsável pela decisão, finalidade/base a validar, evento inicial de contagem, prazo ou critério, impedimentos de eliminação, procedimento e evidência de destinação. Exemplo de evento inicial: fim do vínculo ou encerramento da operação. Não aplicar um prazo único a tudo.

Responsável provisório: **responsável pelo projeto (usuário)**. Prazos, fundamentos e critérios: **a definir junto ao cliente**. Configurar em **Administração → Privacidade e retenção**, na matriz, com `privacidade.gerir`. Cada categoria permite rascunho, confirmação do acordo com o cliente, versão e histórico. A conta que salva fica identificada como responsável pela definição, sem copiar seu nome nos eventos. Não há prazo padrão nem preenchimento automático do acordo.

Nenhuma limpeza automática foi criada. A configuração registra decisões; não executa eliminação, anonimização ou mudanças em backups. Atendimento a solicitações e reconstituição das restrições após restauração ainda exigem procedimento antes de dados reais. Fonte principal: [privacidade](../arquitetura/privacidade.md).

**Perda aceitável de dados (RPO): continua pendente**, mesmo após os ensaios de restauração. A retenção de backups nesta tela não define a frequência das cópias, o RPO nem o tempo aceitável de recuperação.
