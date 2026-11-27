using System.Security.Cryptography;
using System.Text.Json;
using Ofir.Infrastructure;

namespace Ofir.Producao;

public sealed record ProductionOption(Guid Id,string Label);
public sealed record ProductionSearch(int Page=1,string? Text=null,Guid? Id=null,bool ActiveOnly=false,bool PublishedOnly=false,Guid? Phase=null,Guid[]? Selected=null,Guid? Product=null,bool ConfiguredOnly=false);
public sealed record PhaseSettings(bool ExigeConsumo,bool ControlaQuantidades,bool GeraEntrada,bool ExigeQualidade);
public sealed record PhaseRow(Guid Id,string Codigo,string Nome,bool Ativo,long Versao,bool Configurada,bool ExigeConsumo,bool ControlaQuantidades,bool GeraEntrada,bool ExigeQualidade);
public sealed class StationRow {public Guid Id{get;init;}public string Codigo{get;init;}="";public string Nome{get;init;}="";public bool Ativo{get;init;}public long Versao{get;init;}public Guid[] Fases{get;init;}=[];}
public sealed record PlanRow(Guid Id,Guid ProdutoId,int Numero,string Descricao,string Produto,string Situacao,long Versao,string Unidade,int ModeloConsumo);
public sealed record ComponentInput(Guid ProdutoId,decimal PorUnidade,int Sequencia=0);
public sealed record StepInput(int Sequencia,Guid FaseId,Guid PostoId,Guid ResponsavelId);
public sealed record PlanInput(Guid? Id,Guid ProdutoId,string Descricao,long Versao,IReadOnlyList<ComponentInput> Insumos,IReadOnlyList<StepInput> Etapas);
public sealed record PlanComponent(Guid ProdutoId,Guid UnidadeId,string Produto,string Unidade,decimal PorUnidade,int Sequencia);
public sealed record PlanStep(int Sequencia,Guid FaseId,Guid PostoId,Guid ResponsavelId,string Fase,string Posto,string Responsavel,bool ExigeConsumo,bool ControlaQuantidades,bool GeraEntrada,bool ExigeQualidade);
public sealed record PlanDetail(PlanRow Plan,IReadOnlyList<PlanComponent> Components,IReadOnlyList<PlanStep> Steps);
public sealed record ProductionOrder(Guid Id,string Referencia,string ProdutoDescricao,string RoteiroDescricao,decimal Quantidade,string Estado,long Versao,
    Guid ProdutoId,Guid LoteId,Guid UnidadeId,Guid DepositoId,Guid EnderecoId,DateTime CriadaUtc,string Unidade,int ModeloConsumo);
public sealed record OrderStep(Guid Id,int Sequencia,string FaseDescricao,string PostoDescricao,Guid ResponsavelId,string Responsavel,string Estado,decimal Apontada,long Versao,bool ExigeConsumo,bool ControlaQuantidades,bool GeraEntrada,bool ExigeQualidade,decimal Aprovada,decimal Perdas,decimal Meta);
public sealed record ProductionReport(Guid Id,Guid EtapaId,int Sequencia,decimal Quantidade,string Motivo,string Responsavel,DateTime InstanteUtc,bool Estornado,decimal Aprovada,decimal Perdas,string MotivoPerda);
public sealed record GenealogyRow(Guid ApontamentoId,string Insumo,string LoteInsumo,string Produto,string LoteProduto,decimal QuantidadeConsumida,string Unidade,bool Estornado);
public sealed record ProductionPhaseEvent(int Sequencia,string Tipo,string Executor,string Responsavel,string Motivo,DateTime InstanteUtc);
public sealed record OrderClosure(string Motivo,string Executor,DateTime InstanteUtc,bool Cancelar);
public sealed record MaterialComparison(int Sequencia,Guid ProdutoId,decimal Previsto,decimal Realizado);
public sealed record OrderDetail(ProductionOrder Order,IReadOnlyList<OrderStep> Steps,IReadOnlyList<PlanComponent> Components,IReadOnlyList<ProductionReport> Reports,IReadOnlyList<GenealogyRow> Genealogy,IReadOnlyList<ProductionPhaseEvent>? PhaseEvents=null,string? OutputPosition=null,IReadOnlyList<Ofir.Estoque.ProductionCommitment>? Commitments=null,IReadOnlyList<MaterialComparison>? Consumption=null,IReadOnlyList<Ofir.Estoque.ProductionQuality>? Quality=null,OrderClosure? Closure=null);
public sealed record ProductionDashboardRow(Guid Id,string Referencia,string Produto,string Unidade,decimal Quantidade,decimal Progresso,
    Guid EtapaId,string Fase,string Posto,Guid ResponsavelId,string Responsavel,string Estado,decimal Apontada);
public sealed record OrderInput(Guid OperationId,Guid RoteiroId,string Referencia,decimal Quantidade,Guid DepositoId,Guid? EnderecoId,Guid? LoteId);
public sealed record MaterialInput(Guid ProdutoId,Guid DepositoId,Guid? LoteId,Guid? EnderecoId,decimal? Quantidade=null);
public sealed record ReportInput(Guid OperationId,Guid OrdemId,Guid EtapaId,decimal Quantidade,string Motivo,IReadOnlyList<MaterialInput> Materials,bool LiberarRestante=false,decimal Perdas=0,string MotivoPerda="");
public sealed record CommitmentInput(Guid OperationId,Guid OrdemId,Guid EtapaId,string Motivo,IReadOnlyList<MaterialInput> Materials);
public sealed record PhaseCommand(Guid OperationId,Guid OrdemId,Guid EtapaId,string Motivo);
public sealed record QualityInput(Guid OperationId,Guid OrdemId,Guid ApontamentoId,decimal Quantidade,string Motivo);
public sealed record CloseOrderInput(Guid OperationId,Guid OrdemId,bool Cancelar,string Motivo);
public sealed record ReverseProductionInput(Guid OperationId,Guid OrdemId,Guid ApontamentoId,string Motivo);
internal static class ProductionRules
{
    internal const decimal Max=Ofir.Domain.ProductionQuantities.Maximum;
    internal static string Observations(string? value) {var text=value?.Trim()??"";if(text.Length>300)throw new CatalogValidationException("Informe observações com até 300 caracteres.");return text;}
    internal static decimal Quantity(decimal q) {var result=Ofir.Domain.ProductionQuantities.Positive(q);if(result.Error is {} error)throw new CatalogValidationException(error.Message);return result.Value;}
    internal static string Text(string value,int max,string field) {var text=value?.Trim()??"";if(text.Length<1 || text.Length>max)throw new CatalogValidationException($"Informe {field} com até {max} caracteres.");return text;}
    internal static string Hash(object value)=>Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));
}
