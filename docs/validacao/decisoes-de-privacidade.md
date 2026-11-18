# Decisões de privacidade para o piloto

Estado: pendente de avaliação humana. Este quadro ajuda a decidir; não fixa prazos legais nem autoriza exclusões. O responsável pode ser o proprietário do negócio ou alguém do administrativo, com apoio contábil/jurídico conforme o tipo de registro. Não precisa ser uma nova contratação para preencher este quadro.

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

Responsável designado: **a definir**. Prazos e bases: **a validar**. Nenhuma limpeza automática foi criada. Atendimento a solicitações e reconstituição das restrições após restauração ainda exigem procedimento antes de dados reais. Fonte principal: [privacidade](../arquitetura/privacidade.md).
