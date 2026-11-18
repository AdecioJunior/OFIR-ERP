namespace Ofir.Estoque;

public sealed record ProductTypeOption(string Code,string Name,string Description);

public static class ProductTypes
{
    public static IReadOnlyList<ProductTypeOption> All {get;}=Array.AsReadOnly<ProductTypeOption>([
        new("MP","Matéria-prima","Material transformado ou incorporado na fabricação, como chapa de aço ou resina."),
        new("PI","Produto intermediário / semielaborado","Item produzido que seguirá para outra etapa, como peça cortada antes da montagem."),
        new("PA","Produto acabado","Item concluído conforme o processo da empresa, como conjunto montado e pronto para entrega."),
        new("MC","Material de consumo","Material de apoio consumido na operação, como produto de limpeza ou lubrificante de manutenção."),
        new("EM","Embalagem","Material usado para acondicionar ou proteger, como caixa, filme ou pallet de embalagem."),
        new("RV","Mercadoria para revenda","Item adquirido para revender, sem transformação pela empresa."),
        new("OT","Outros","Item cuja finalidade não se enquadra nos tipos acima; conferir com o responsável pelo cadastro.")
    ]);
    public static bool IsValid(string? code)=>code is null || All.Any(t=>t.Code==code);
    public static string Label(string? code)=>All.FirstOrDefault(t=>t.Code==code)?.Name??"Não informado";
}
