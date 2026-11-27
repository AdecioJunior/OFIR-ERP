namespace Ofir.Compras;

public sealed record RequisitionItemInput(Guid ProdutoId,decimal Quantidade);
public sealed record RequisitionInput(Guid OperationId,Guid? Id,long Versao,string Referencia,DateOnly Necessaria,string Justificativa,IReadOnlyList<RequisitionItemInput> Itens);
public sealed record RequisitionOrderInput(Guid OperationId,Guid RequisicaoId,long Versao,Guid FornecedorId,DateOnly Prevista,IReadOnlyList<RequisitionPriceInput> Precos);
public sealed record RequisitionPriceInput(Guid ItemId,decimal PrecoUnitario);
public sealed record RequisitionHeader(Guid Id,long Numero,string Referencia,DateTime Necessaria,string Justificativa,Guid SolicitanteId,bool Cancelada,long Versao,Guid? PedidoId)
{
    public string Situacao=>Cancelada?"Cancelada":PedidoId.HasValue?"Pedido gerado":"Em aberto";
    public bool Aberta=>!Cancelada&&!PedidoId.HasValue;
}
public sealed record RequisitionLine(Guid Id,int Sequencia,Guid ProdutoId,Guid UnidadeId,string Produto,string Unidade,decimal Quantidade);
public sealed record RequisitionEvent(long Versao,string Evento,Guid UsuarioId,DateTime InstanteUtc,string? Motivo,string Executor);
public sealed record RequisitionDetail(RequisitionHeader Requisicao,IReadOnlyList<RequisitionLine> Itens,IReadOnlyList<RequisitionEvent> Historico,bool HasMoreHistory,int HistoryPage);
public sealed record RequisitionPage(IReadOnlyList<RequisitionHeader> Rows,bool HasMore,int Page);
