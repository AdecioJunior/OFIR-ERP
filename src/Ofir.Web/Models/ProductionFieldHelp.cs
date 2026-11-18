namespace Ofir.Web.Models;

public static class ProductionFieldHelp
{
    public static FieldHelpContent Phase { get; } = new(
        "production-phase", "Fase de produção",
        "É uma operação realizada durante a fabricação. A mesma fase pode participar de vários roteiros.",
        "Padronize os nomes das operações para organizar o roteiro e acompanhar o que já foi executado em cada ordem.",
        [new("Lavagem", "Preparação e limpeza do material."), new("Moagem", "Transformação do material no equipamento."), new("Envase", "Acondicionamento do produto na embalagem.")],
        ["A fase não tem sequência fixa neste cadastro. Inicial, intermediária e final dependem da posição no roteiro de cada produto.",
         "O responsável e o posto são escolhidos na etapa do roteiro. Na ordem, o responsável inicia e aponta as quantidades executadas.",
         "Inativar impede novos usos; não apaga o histórico das ordens já liberadas."]);

    public static FieldHelpContent Station { get; } = new(
        "production-station", "Posto de trabalho",
        "É um recurso da unidade onde uma fase pode ser executada: uma máquina, uma linha ou uma bancada.",
        "Identifique onde o trabalho acontece e restrinja a escolha do roteiro aos postos preparados para aquela fase.",
        [new("Tanque de entrada", "Recurso habilitado à lavagem."), new("Moedor 01", "Equipamento habilitado à moagem."), new("Linha de envase 02", "Linha habilitada ao envase.")],
        ["O posto pertence à unidade ativa. Cadastre outro posto ao preparar uma filial diferente.",
         "Marque as fases que este recurso realmente pode executar. Um posto pode atender mais de uma fase.",
         "O posto identifica o recurso; o profissional responsável é uma conta autorizada selecionada na etapa do roteiro."]);

    public static FieldHelpContent Code { get; } = new(
        "production-code", "Código do cadastro de produção",
        "É a identificação curta e estável da fase ou do posto.",
        "Facilita localizar o cadastro e distinguir recursos com nomes parecidos.",
        [new("FP-001", "Exemplo de código de fase."), new("PTR-001", "Exemplo de código de posto.")],
        ["Use até 20 caracteres e combine um padrão simples com a equipe.", "O nome complementa o código com uma descrição reconhecível pela operação."]);
}
