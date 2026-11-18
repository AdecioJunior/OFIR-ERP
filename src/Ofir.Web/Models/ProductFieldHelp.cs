using Ofir.Estoque;

namespace Ofir.Web.Models;

public static class ProductFieldHelp
{
    public static FieldHelpContent Type {get;}=new("product-type","Tipo do produto",
        "Classifica a finalidade principal do item na operação da empresa.",
        "Ajuda a separar materiais que serão transformados, itens em fabricação, produtos concluídos e materiais de apoio.",
        ProductTypes.All.Select(t=>new FieldHelpExample(t.Name,t.Description)).ToArray(),
        ["Escolha conforme o uso principal na sua empresa; o mesmo item pode ter outra finalidade em outra organização.",
         "Produto intermediário ainda segue para outra etapa; produto acabado está concluído conforme o processo definido.",
         "Não informado significa que o cadastro ainda precisa de classificação. Outros é uma escolha consciente após conferir as opções.",
         "O tipo não substitui unidade, controle de lote, grupo/família ou classificação fiscal e não gera movimentos automaticamente.",
         "Alterar o tipo atual não recalcula saldos nem reescreve movimentos anteriores."]);
}
