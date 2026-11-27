namespace Ofir.Web.Models;
public static class PurchaseFieldHelp
{
    public static FieldHelpContent Reference {get;}=new(
        "purchase-reference","Referência operacional do pedido",
        "É um nome ou código para a equipe reconhecer esta compra.",
        "Ajuda a localizar o pedido e relacionar suas entregas. O sistema também gera um número de pedido automaticamente.",
        [new("COMPRA-2026-001","Identificação interna combinada pela equipe."),new("Reposição de embalagens — novembro","Descrição curta do objetivo da compra.")],
        ["Use até 80 caracteres e evite dados pessoais.","Fornecedor, materiais e previsão têm campos próprios.","Essa referência não emite documento fiscal nem envia o pedido ao fornecedor."]);
}
