namespace Ofir.Compras;

public sealed record QuotationInput(Guid OperationId,Guid RequisicaoId,long RequisicaoVersao,string Referencia);
public sealed record QuotationPriceInput(Guid ItemId,decimal PrecoUnitario);
public sealed record QuotationProposalInput(Guid OperationId,Guid CotacaoId,long Versao,Guid? Id,Guid FornecedorId,string? Referencia,DateOnly Prevista,DateOnly? Validade,string? Condicoes,IReadOnlyList<QuotationPriceInput> Precos);
public sealed record QuotationChoice(Guid OperationId,Guid CotacaoId,long Versao,Guid PropostaId,string Motivo);
public sealed record QuotationHeader(Guid Id,long Numero,string Referencia,Guid RequisicaoId,long RequisicaoVersao,string RequisicaoReferencia,long RequisicaoVersaoAtual,bool RequisicaoAberta,bool Cancelada,long Versao,Guid? PropostaEscolhidaId,Guid? PedidoId)
{
    public bool Disponivel=>!Cancelada&&!PedidoId.HasValue&&RequisicaoAberta&&RequisicaoVersao==RequisicaoVersaoAtual;
    public string Situacao=>Cancelada?"Cancelada":PedidoId.HasValue?"Pedido gerado":!RequisicaoAberta?"Requisição encerrada":RequisicaoVersao!=RequisicaoVersaoAtual?"Requisição alterada":"Em cotação";
}
public sealed record QuotationLine(Guid Id,Guid OrigemItemId,int Sequencia,Guid ProdutoId,Guid UnidadeId,string Produto,string Unidade,decimal Quantidade);
public sealed record QuotationPrice(Guid PropostaId,Guid ItemId,decimal PrecoUnitario);
public sealed record QuotationProposal(Guid Id,Guid FornecedorId,string Fornecedor,bool FornecedorAtivo,string? Referencia,DateTime Prevista,DateTime? Validade,string? Condicoes,long Versao,bool Vencida);
public sealed record QuotationEvent(long Versao,string Evento,string Executor,DateTime InstanteUtc,string? Motivo,string Dados);
public sealed record QuotationDetail(QuotationHeader Cotacao,IReadOnlyList<QuotationLine> Itens,IReadOnlyList<QuotationProposal> Propostas,IReadOnlyList<QuotationPrice> Precos,IReadOnlyList<QuotationEvent> Historico,bool HasMoreHistory,int HistoryPage)
{
    public decimal Total(Guid proposal)=>Itens.Sum(x=>PurchaseRules.Total(x.Quantidade,Precos.Single(p=>p.PropostaId==proposal&&p.ItemId==x.Id).PrecoUnitario));
}
public sealed record QuotationPage(IReadOnlyList<QuotationHeader> Rows,bool HasMore,int Page);
