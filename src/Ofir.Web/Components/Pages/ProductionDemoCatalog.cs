using System.ComponentModel.DataAnnotations;

namespace Ofir.Web.Components.Pages;

// Catálogo fictício e somente leitura da ERP-012. Não é cadastro de produção.
internal static class ProductionDemoCatalog
{
    internal sealed record Branch(string Id, string Name);
    internal sealed record Phase(string Id, string Name);
    internal sealed record Station(string Id, string Name, string BranchId, string PhaseId);
    internal sealed record Supplier(string Id, string Name);
    internal sealed record Stage(string Id, int Sequence, string PhaseId, bool External, string? Service);
    internal sealed record Order(string Id, string Name, string BranchId, string RouteVersion, Stage[] Stages);

    internal static readonly Branch[] Branches = [
        new("demo-a", "Unidade demonstrativa A"), new("demo-b", "Unidade demonstrativa B"),
        new("demo-c", "Unidade demonstrativa C"), new("demo-d", "Unidade demonstrativa D")];
    internal static readonly Phase[] Phases = [new("cut", "Corte"), new("bend", "Dobra"), new("paint", "Pintura"), new("assemble", "Montagem")];
    internal static readonly Supplier[] Suppliers = [new("vendor-1", "Pintura Externa — fornecedor fictício"), new("vendor-2", "Acabamento — fornecedor fictício")];
    internal static readonly Station[] Stations = Branches.SelectMany(b => new[] {
        new Station($"{b.Id}-saw-1", "Serra 01", b.Id, "cut"),
        new Station($"{b.Id}-saw-2", "Serra 02", b.Id, "cut"),
        new Station($"{b.Id}-bend", "Dobradeira 01", b.Id, "bend"),
        new Station($"{b.Id}-bench", "Bancada 01", b.Id, "assemble") }).ToArray();
    internal static readonly Order[] Orders = Branches.Select((b, index) => new Order(
        $"order-{index + 1}", $"OP-DEMO-{index + 1:000}", b.Id, "Roteiro demonstrativo · versão 1",
        [new($"{b.Id}-10", 10, "cut", false, null), new($"{b.Id}-20", 20, "bend", false, null),
         new($"{b.Id}-30", 30, "paint", true, "Pintura e acabamento externo"), new($"{b.Id}-40", 40, "assemble", false, null)])).ToArray();

    internal static string PhaseName(Stage stage) => Phases.Single(p => p.Id == stage.PhaseId).Name;

    internal sealed class Input : IValidatableObject
    {
        [Required(ErrorMessage = "Selecione a unidade demonstrativa.")]
        public string BranchId { get; set; } = "";
        [Required(ErrorMessage = "Selecione a ordem de produção.")]
        public string OrderId { get; set; } = "";
        [Required(ErrorMessage = "Selecione a etapa do roteiro.")]
        public string StageId { get; set; } = "";
        public string StationId { get; set; } = "";
        public string SupplierId { get; set; } = "";
        [Required(ErrorMessage = "Informe o lote fictício.")]
        [StringLength(40, ErrorMessage = "Use até 40 caracteres.")]
        public string Lot { get; set; } = "";
        [Required(ErrorMessage = "Informe a quantidade produzida.")]
        [Range(typeof(decimal), "0.000001", "999999999", ParseLimitsInInvariantCulture = true, ErrorMessage = "Informe uma quantidade positiva de até 999999999.")]
        public decimal? Quantity { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            var order = Orders.SingleOrDefault(o => o.Id == OrderId && o.BranchId == BranchId);
            if (order is null) { yield return new("Selecione uma ordem da unidade informada.", [nameof(OrderId)]); yield break; }
            var stage = order.Stages.SingleOrDefault(s => s.Id == StageId);
            if (stage is null) { yield return new("Selecione uma etapa dessa ordem.", [nameof(StageId)]); yield break; }
            if (stage.External)
            {
                if (!Suppliers.Any(s => s.Id == SupplierId)) yield return new("Selecione o fornecedor do serviço externo.", [nameof(SupplierId)]);
                if (StationId.Length > 0) yield return new("Serviço externo não usa posto interno nesta demonstração.", [nameof(StationId)]);
            }
            else
            {
                if (!Stations.Any(s => s.Id == StationId && s.BranchId == BranchId && s.PhaseId == stage.PhaseId))
                    yield return new("Selecione um posto habilitado para a fase e a unidade.", [nameof(StationId)]);
                if (SupplierId.Length > 0) yield return new("Etapa interna não usa fornecedor externo.", [nameof(SupplierId)]);
            }
        }
    }
}
