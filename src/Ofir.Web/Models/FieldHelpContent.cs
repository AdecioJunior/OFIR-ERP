namespace Ofir.Web.Models;

public sealed record FieldHelpExample(string Value,string Explanation);
public sealed record FieldHelpContent(string Id,string Title,string Concept,string Purpose,
    IReadOnlyList<FieldHelpExample> Examples,IReadOnlyList<string> Guidance);

public static class StockAddressHelp
{
    public static FieldHelpContent Code {get;}=new(
        "address-code","Código do endereço de estoque",
        "É a identificação curta de uma posição física dentro de um depósito. Ajuda a localizar onde o material está armazenado.",
        "Use o código nas consultas e nos lançamentos para distinguir posições do mesmo depósito e orientar a separação ou a conferência do material.",
        [new("A-02-03","Rua A, estante 02, prateleira 03."),
         new("ARM-01-G02","Armário 01, gaveta 02."),
         new("PATIO-Q03","Quadra 03 de um pátio."),
         new("TQ-01","Tanque 01, quando aplicável à operação.")],
        ["Rua, estante e prateleira são exemplos, não uma estrutura obrigatória. Use a organização que fizer sentido para o depósito.",
         "Combine um padrão simples com a equipe e, quando possível, use a mesma identificação nas placas ou etiquetas do local.",
         "O código aceita até 20 caracteres e deve ser único dentro do depósito selecionado. Ele é salvo em maiúsculas."]);

    public static FieldHelpContent Name {get;}=new(
        "address-name","Nome do endereço de estoque",
        "É a descrição legível da posição de armazenamento. Complementa o código para que a equipe reconheça o local com facilidade.",
        "Descreva o local de forma clara para quem vai guardar, retirar ou conferir o material, seguindo os nomes usados no dia a dia da operação.",
        [new("Rua A, estante 02, prateleira 03","Para um depósito organizado por ruas e estantes."),
         new("Armário 01, gaveta 02","Para peças pequenas em almoxarifado."),
         new("Pátio, quadra 03","Para armazenamento em área aberta."),
         new("Câmara fria 01","Para uma posição identificada pela instalação.")],
        ["Este é um endereço de estoque, como uma prateleira ou uma área identificada. Endereço postal, CEP e número do imóvel pertencem ao cadastro da empresa/unidade.",
         "O nome aceita até 120 caracteres. Evite nomes genéricos como ‘Local 1’ quando uma descrição mais precisa ajudar a equipe.",
         "O cadastro atual identifica a posição por código e nome; escrever rua, estante ou nível não cria uma hierarquia automática."]);

    public static FieldHelpContent Depot {get;}=new(
        "address-depot","Depósito do endereço de estoque",
        "É o local de estoque da unidade ao qual esta posição pertence. Um depósito pode conter vários endereços, como estantes, gavetas, áreas ou tanques.",
        "Selecione o depósito onde a posição existe fisicamente. Esse vínculo ajuda a evitar que uma movimentação seja registrada no local errado.",
        [new("Depósito de matéria-prima","Pode conter ruas, estantes e posições."),
         new("Almoxarifado de manutenção","Pode conter armários e gavetas."),
         new("Pátio de materiais","Pode conter setores e quadras.")],
        ["Os depósitos disponíveis para cadastrar endereços pertencem à unidade selecionada e precisam estar ativos e ter controle de endereçamento.",
         "Depósitos sem controle de endereçamento recebem um endereço padrão automaticamente.",
         "O depósito escolhido fica preservado após a criação do endereço. Confira a unidade no cabeçalho e o depósito antes de salvar."]);
}
