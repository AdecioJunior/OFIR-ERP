namespace Ofir.Domain;

public sealed record RuleError(string Code,string Message);
public sealed record RuleResult<T>(T Value,RuleError? Error = null)
{
    public bool IsSuccess => Error is null;
}

public static class ProductionQuantities
{
    public const decimal Maximum = 99999999999999.999999m;
    public static RuleResult<decimal> Positive(decimal value) =>
        value <= 0 || value > Maximum || decimal.Round(value,6) != value
            ? new(0,new("QUANTITY_INVALID","Informe quantidade positiva com até seis casas decimais, dentro do limite permitido."))
            : new(decimal.Parse(value.ToString("0.######",System.Globalization.CultureInfo.InvariantCulture),System.Globalization.CultureInfo.InvariantCulture));

    public static RuleResult<decimal> Approved(decimal processed,decimal loss,string? lossReason)
    {
        if(loss < 0 || loss > processed || loss > 0 && string.IsNullOrWhiteSpace(lossReason))
            return new(0,new("LOSS_INVALID","Informe perdas até a quantidade processada e o motivo da perda/refugo."));
        return new(processed-loss);
    }
}
