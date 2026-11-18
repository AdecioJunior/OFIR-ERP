using System.Security.Claims;
using Dapper;
using Npgsql;
using Ofir.Infrastructure;

namespace Ofir.Estoque;

public enum TransferAction { Receber, Avariar, Recusar, Reentregar, RetornarRecusa, RetornarAvaria, ReceberRetorno, LiberarAvaria, LiberarRetorno }
public sealed record DispatchStockInput(Guid OperationId,StockPosition Origin,Guid DestinationBranch,Guid DestinationDepot,
    Guid? DestinationAddress,decimal Quantity,string Reference,string Reason);
public sealed record TransferStockInput(Guid OperationId,Guid TransferId,TransferAction Action,decimal Quantity,string Reason,
    Guid? OccurrenceId=null,string? Location=null,string? Custody=null,Guid? ReceivingDepot=null,Guid? ReceivingAddress=null);
public sealed record TransferDestination(Guid Id,Guid BranchId,string Label,bool Controlado);
public sealed record TransferAddress(Guid Id,Guid DepotId,string Label);
public sealed record TransferBranch(Guid Id,string Label,bool HasActiveDepot);
public sealed record TransferDestinations(IReadOnlyList<TransferDestination> Depots,IReadOnlyList<TransferAddress> Addresses)
{
    public IReadOnlyList<TransferBranch> Branches {get;init;}=[];
}
public sealed record StockTransferRow(Guid Id,Guid OrigemId,Guid DestinoId,Guid DepositoOrigemId,Guid EnderecoOrigemId,
    Guid DepositoDestinoId,Guid? EnderecoDestinoId,Guid ProdutoId,Guid LoteId,Guid UnidadeId,string Referencia,
    decimal Quantidade,decimal Recebida,decimal Avariada,decimal Recusada,decimal Reentregue,decimal RetornoRecusa,
    decimal RetornoAvaria,decimal Retornada,decimal Liberada,decimal LiberadaRetorno,string Origem,string Destino,string Produto,string Lote,string Unidade,
    string DepositoOrigem,string EnderecoOrigem,string DepositoDestino,string? EnderecoDestino,DateTime CriadaUtc)
{
    public decimal EmTransito=>Quantidade+Reentregue-Recebida-Avariada-Recusada;
    public decimal RecusaPendente=>Recusada-Reentregue-RetornoRecusa;
    public decimal Bloqueada=>Avariada-Liberada-RetornoAvaria;
    public decimal RetornoEmTransito=>RetornoRecusa+RetornoAvaria-Retornada;
    public decimal RetornoBloqueado=>Retornada-LiberadaRetorno;
    public bool Concluida=>EmTransito==0 && RecusaPendente==0 && Bloqueada==0 && RetornoEmTransito==0 && RetornoBloqueado==0;
}
public sealed record TransferOccurrence(Guid Id,string Tipo,decimal Quantidade,decimal Resolvida,string Localizacao,string Custodia,Guid? DepositoId=null,Guid? EnderecoId=null,string? Posicao=null)
{ public decimal Pendente=>Quantidade-Resolvida; }
public sealed record TransferEvent(Guid Id,string Tipo,decimal Quantidade,string Motivo,string Localizacao,string Custodia,DateTime InstanteUtc,string? Deposito=null,string? Endereco=null);
public sealed record TransferDetail(StockTransferRow Transfer,IReadOnlyList<TransferOccurrence> Occurrences,StockPage<TransferEvent> Events);

public sealed partial class StockTransferService(NpgsqlDataSource source,AccessService access,ApplicationTransaction transactions)
{
    public static string Permission(TransferAction action)=>action switch {
        TransferAction.Receber or TransferAction.Avariar or TransferAction.Recusar or TransferAction.ReceberRetorno=>"estoque.receber",
        _=>"estoque.destinar"
    };
    public static string Label(TransferAction action)=>action switch {
        TransferAction.Receber=>"Receber e liberar",TransferAction.Avariar=>"Receber com avaria",TransferAction.Recusar=>"Registrar recusa",
        TransferAction.Reentregar=>"Encaminhar para nova entrega",TransferAction.RetornarRecusa=>"Expedir retorno da recusa",
        TransferAction.RetornarAvaria=>"Expedir retorno da avaria",TransferAction.ReceberRetorno=>"Confirmar retorno na origem",
        TransferAction.LiberarAvaria=>"Liberar avaria após avaliação",TransferAction.LiberarRetorno=>"Liberar retorno após avaliação",_=>throw new CatalogValidationException("Ação inválida.")
    };

    public Task<Guid> DispatchAsync(ClaimsPrincipal actor,Guid company,Guid branch,DispatchStockInput input,CancellationToken ct)
    {
        var q=StockLedger.Quantity(input.Quantity);var reason=StockLedger.Reason(input.Reason);var reference=input.Reference?.Trim()??"";
        if(reference.Length is <1 or >80 || input.DestinationBranch==branch) throw new CatalogValidationException("Informe referência de até 80 caracteres e uma unidade de destino diferente da origem.");
        StockPositionInfo? origin=null;PlannedPosition? destination=null;
        var hash=StockLedger.Hash(new {Version=1,Company=company,Branch=branch,input.Origin,input.DestinationBranch,input.DestinationDepot,input.DestinationAddress,Quantity=q,Reference=reference,Reason=reason});
        return transactions.ExecuteIdempotentAsync(actor,company,branch,"estoque.expedir","estoque.transferir.expedir",input.OperationId,hash,
            async(s,token)=> {
                origin=await StockPositionResolver.ResolveAsync(s,company,branch,input.Origin,token,"Origem da transferência");
                destination=await ResolvePlannedAsync(s,company,input.DestinationBranch,input.DestinationDepot,input.DestinationAddress,token);
                // O expedidor escolhe o destino da mesma empresa sem receber permissão para operá-lo.
                await RequireBranchAsync(s,company,input.DestinationBranch,token,false);
            },async(s,id,token)=> {
                if(!origin!.Active || !destination!.Active) throw new CatalogValidationException("Os cadastros de origem e destino precisam estar ativos para expedir.");
                if(!origin.Usable) throw new CatalogValidationException("O lote está vencido ou não está liberado pela qualidade. Expedição não permitida.");
                await RequireBranchAsync(s,company,input.DestinationBranch,token,true);
                var p=origin!;var d=destination!;
                await s.Connection.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO est.transferencias(id,empresa_id,origem_id,destino_id,deposito_origem_id,endereco_origem_id,
                        deposito_destino_id,endereco_destino_id,produto_id,lote_id,unidade_id,referencia,quantidade)
                    VALUES(@Id,@Company,@Branch,@DestinationBranch,@DepositoId,@EnderecoId,@DestinationDepot,@DestinationAddress,@ProdutoId,@LoteId,@UnidadeId,@Reference,@Quantity)
                    """,new {Id=id,Company=company,Branch=branch,input.DestinationBranch,p.DepositoId,p.EnderecoId,DestinationDepot=d.DepositoId,DestinationAddress=d.EnderecoId,p.ProdutoId,p.LoteId,p.UnidadeId,Reference=reference,Quantity=input.Quantity},s.Transaction,cancellationToken:token));
                await BalanceAsync(s,company,branch,p,-input.Quantity,0,true,token);
                await MovementAsync(s,id,id,company,branch,p,"S",input.Quantity,reason,actor,input.OperationId,token);
                await EventAsync(s,id,id,company,branch,"Expedir",input.Quantity,reason,"Em transporte para o destino","TRANSPORTADOR",null,actor,input.OperationId,token,p);
            },ct);
    }

    public Task<Guid> ActAsync(ClaimsPrincipal actor,Guid company,Guid branch,TransferStockInput input,CancellationToken ct)
    {
        if(!Enum.IsDefined(input.Action))throw new CatalogValidationException("Ação logística inválida.");
        var q=StockLedger.Quantity(input.Quantity);var reason=StockLedger.Reason(input.Reason);
        var location=input.Location?.Trim()??"";var custody=input.Custody?.Trim()??"";
        var receiving=input.Action is TransferAction.Receber or TransferAction.Avariar;
        var explicitPosition=input.ReceivingDepot.HasValue || input.ReceivingAddress.HasValue;
        if(explicitPosition && (!receiving || input.ReceivingDepot is null || input.ReceivingDepot==Guid.Empty || input.ReceivingAddress==Guid.Empty))
            throw new CatalogValidationException("A posição efetiva deve informar um depósito válido e só se aplica ao recebimento, com ou sem avaria.");
        if(input.Action==TransferAction.Recusar && (location.Length is <1 or >120 || custody is not ("DESTINO" or "TRANSPORTADOR")))
            throw new CatalogValidationException("Informe local da mercadoria (até 120 caracteres) e custódia operacional: destino ou transportador.");
        var hash=explicitPosition
            ?StockLedger.Hash(new {Version=2,Company=company,Branch=branch,input.TransferId,Action=(int)input.Action,Quantity=q,Reason=reason,input.OccurrenceId,Location=location,Custody=custody,input.ReceivingDepot,input.ReceivingAddress})
            :StockLedger.Hash(new {Version=1,Company=company,Branch=branch,input.TransferId,Action=(int)input.Action,Quantity=q,Reason=reason,input.OccurrenceId,Location=location,Custody=custody});
        StockPositionInfo? position=null;
        var originAction=input.Action is TransferAction.ReceberRetorno or TransferAction.LiberarRetorno;
        return transactions.ExecuteIdempotentAsync(actor,company,branch,Permission(input.Action),"estoque.transferir."+input.Action,input.OperationId,hash,
            async(s,token)=> {
                var t=await ReadAsync(s.Connection,s.Transaction,company,branch,input.TransferId,token);
                if(t is null || (originAction?t.OrigemId:t.DestinoId)!=branch)throw new AccessDeniedException();
                if(input.OccurrenceId is {} occurrence && !await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT EXISTS(SELECT 1 FROM est.transferencia_ocorrencias WHERE empresa_id=@Company AND transferencia_id=@Id AND id=@Occurrence)",new {Company=company,Id=t.Id,Occurrence=occurrence},s.Transaction,cancellationToken:token)))throw new AccessDeniedException();
                if(receiving) {
                    var depot=input.ReceivingDepot??t.DepositoDestinoId;
                    var address=explicitPosition?input.ReceivingAddress:t.EnderecoDestinoId;
                    position=await StockPositionResolver.ResolveAsync(s,company,branch,new(depot,t.ProdutoId,t.LoteId,address),token,"Recebimento efetivo");
                }else if(input.Action==TransferAction.ReceberRetorno) {
                    position=await StockPositionResolver.ResolveAsync(s,company,branch,new(t.DepositoOrigemId,t.ProdutoId,t.LoteId,t.EnderecoOrigemId),token,"Retorno à origem");
                }else if(input.Action is TransferAction.LiberarAvaria or TransferAction.RetornarAvaria or TransferAction.LiberarRetorno) {
                    if(input.OccurrenceId is null)throw new CatalogValidationException("Selecione a ocorrência cuja quantidade será destinada.");
                    var site=await s.Connection.QuerySingleOrDefaultAsync<OccurrenceSite>(new CommandDefinition("SELECT estabelecimento_id AS BranchId,deposito_id AS DepotId,endereco_id AS AddressId FROM est.transferencia_ocorrencias WHERE empresa_id=@Company AND transferencia_id=@Id AND id=@Occurrence AND tipo=@Type",new {Company=company,Id=t.Id,Occurrence=input.OccurrenceId,Type=input.Action==TransferAction.LiberarRetorno?"R":"B"},s.Transaction,cancellationToken:token));
                    if(site is null || site.BranchId!=branch)throw new CatalogValidationException("A ocorrência não corresponde à posição física desta destinação.");
                    position=await StockPositionResolver.ResolveAsync(s,company,branch,new(site.DepotId,t.ProdutoId,t.LoteId,site.AddressId),token);
                }
            },async(s,id,token)=> {
                await s.Connection.ExecuteAsync(new CommandDefinition("SELECT 1 FROM est.transferencias WHERE empresa_id=@Company AND id=@Id FOR UPDATE",new {Company=company,Id=input.TransferId},s.Transaction,cancellationToken:token));
                var t=(await ReadAsync(s.Connection,s.Transaction,company,branch,input.TransferId,token))!;
                var p=position is null?null:position with {UnidadeId=t.UnidadeId};var quantity=input.Quantity;
                if(receiving && explicitPosition && !await s.Connection.QuerySingleAsync<bool>(new CommandDefinition("SELECT d.ativo AND e.ativo FROM est.depositos d JOIN est.enderecos e ON e.empresa_id=d.empresa_id AND e.deposito_id=d.id WHERE d.empresa_id=@Company AND d.id=@Depot AND e.id=@Address",new {Company=company,Depot=p!.DepositoId,Address=p.EnderecoId},s.Transaction,cancellationToken:token)))
                    throw new CatalogValidationException("Selecione um depósito e endereço ativos para o recebimento efetivo.");
                if(input.Action is TransferAction.LiberarAvaria or TransferAction.LiberarRetorno && !p!.Active)throw new CatalogValidationException("Reative os cadastros antes de liberar material para uso.");
                if(input.Action is TransferAction.LiberarAvaria or TransferAction.LiberarRetorno && !p!.Usable)throw new CatalogValidationException("O lote está vencido ou não está liberado pela qualidade. A parcela deve permanecer bloqueada.");
                var occurrenceAction=input.Action is TransferAction.Reentregar or TransferAction.RetornarRecusa or TransferAction.RetornarAvaria or TransferAction.LiberarAvaria or TransferAction.LiberarRetorno;
                if(occurrenceAction) {
                    if(input.OccurrenceId is null)throw new CatalogValidationException("Selecione a ocorrência cuja quantidade será destinada.");
                    var type=input.Action==TransferAction.LiberarRetorno?"R":input.Action is TransferAction.Reentregar or TransferAction.RetornarRecusa?"X":"B";
                    var changed=await s.Connection.ExecuteAsync(new CommandDefinition("UPDATE est.transferencia_ocorrencias SET resolvida=resolvida+@Quantity WHERE empresa_id=@Company AND transferencia_id=@Id AND id=@Occurrence AND tipo=@Type AND quantidade-resolvida>=@Quantity",new {Company=company,Id=t.Id,Occurrence=input.OccurrenceId,Type=type,Quantity=quantity},s.Transaction,cancellationToken:token));
                    if(changed!=1)throw new CatalogValidationException("A ocorrência não possui esta quantidade pendente para a destinação escolhida.");
                }else if(input.OccurrenceId is not null)throw new CatalogValidationException("Esta ação não recebe uma ocorrência de origem.");
                var physicalLocation=p is null?"":await PositionLabelAsync(s,company,p,token);
                string column;decimal physical=0,blocked=0;string eventLocation;string eventCustody;
                switch(input.Action) {
                    case TransferAction.Receber:
                    case TransferAction.Avariar:
                    case TransferAction.Recusar:
                        if(t.EmTransito<quantity)throw new CatalogValidationException("Quantidade maior que a pendente em trânsito para o destino.");
                        column=input.Action==TransferAction.Receber?"recebida":input.Action==TransferAction.Avariar?"avariada":"recusada";
                        physical=input.Action==TransferAction.Recusar?0:quantity;blocked=input.Action==TransferAction.Avariar?quantity:0;
                        eventLocation=input.Action==TransferAction.Recusar?location:physicalLocation;eventCustody=input.Action==TransferAction.Recusar?custody:"DESTINO";break;
                    case TransferAction.Reentregar:column="reentregue";eventLocation="Em nova entrega para o destino";eventCustody="TRANSPORTADOR";break;
                    case TransferAction.RetornarRecusa:column="retorno_recusa";eventLocation="Em retorno para a origem";eventCustody="TRANSPORTADOR";break;
                    case TransferAction.RetornarAvaria:column="retorno_avaria";physical=-quantity;blocked=-quantity;eventLocation="Em retorno para a origem";eventCustody="TRANSPORTADOR";break;
                    case TransferAction.LiberarAvaria:column="liberada";blocked=-quantity;eventLocation=physicalLocation;eventCustody="DESTINO";break;
                    case TransferAction.LiberarRetorno:column="liberada_retorno";blocked=-quantity;eventLocation=physicalLocation;eventCustody="ORIGEM";break;
                    case TransferAction.ReceberRetorno:
                        if(t.RetornoEmTransito<quantity)throw new CatalogValidationException("Quantidade maior que a pendente no trânsito de retorno.");
                        column="retornada";physical=quantity;blocked=quantity;eventLocation=physicalLocation;eventCustody="ORIGEM";break;
                    default:throw new CatalogValidationException("Ação inválida.");
                }
                await s.Connection.ExecuteAsync(new CommandDefinition($"UPDATE est.transferencias SET {column}={column}+@Quantity WHERE empresa_id=@Company AND id=@Id",new {Company=company,Id=t.Id,Quantity=quantity},s.Transaction,cancellationToken:token));
                if(physical!=0 || blocked!=0)await BalanceAsync(s,company,branch,p!,physical,blocked,false,token);
                if(physical!=0)await MovementAsync(s,id,t.Id,company,branch,p!,physical>0?"E":"S",quantity,reason,actor,input.OperationId,token);
                Guid? occurrenceId=input.OccurrenceId;
                if(input.Action is TransferAction.Avariar or TransferAction.Recusar or TransferAction.ReceberRetorno) {
                    occurrenceId=id;var physicalOccurrence=input.Action!=TransferAction.Recusar;
                    await s.Connection.ExecuteAsync(new CommandDefinition("""
                        INSERT INTO est.transferencia_ocorrencias(id,empresa_id,transferencia_id,tipo,quantidade,localizacao,custodia,estabelecimento_id,deposito_id,endereco_id)
                        VALUES(@Id,@Company,@Transfer,@Type,@Quantity,@Location,@Custody,@Branch,@Depot,@Address)
                        """,new {Id=id,Company=company,Transfer=t.Id,Type=input.Action==TransferAction.ReceberRetorno?"R":input.Action==TransferAction.Avariar?"B":"X",Quantity=quantity,Location=eventLocation,Custody=eventCustody,Branch=physicalOccurrence?(Guid?)branch:null,Depot=physicalOccurrence?p!.DepositoId:(Guid?)null,Address=physicalOccurrence?p!.EnderecoId:(Guid?)null},s.Transaction,cancellationToken:token));
                }
                await EventAsync(s,id,t.Id,company,branch,input.Action.ToString(),quantity,reason,eventLocation,eventCustody,occurrenceId,actor,input.OperationId,token,p);
            },ct);
    }
    private sealed record OccurrenceSite(Guid BranchId,Guid DepotId,Guid AddressId);

    private sealed record PlannedPosition(Guid DepositoId,Guid? EnderecoId,bool Active);
    private static async Task<PlannedPosition> ResolvePlannedAsync(DbSession s,Guid company,Guid branch,Guid depot,Guid? address,CancellationToken ct)
    {
        var result=await s.Connection.QuerySingleOrDefaultAsync<PlannedPosition>(new CommandDefinition("""
            SELECT d.id AS DepositoId,e.id AS EnderecoId,(d.ativo AND (e.id IS NULL OR e.ativo)) AS Active
            FROM est.depositos d LEFT JOIN est.enderecos e ON e.empresa_id=d.empresa_id AND e.deposito_id=d.id AND e.id=@Address
                AND (d.controla_endereco OR e.padrao)
            WHERE d.empresa_id=@Company AND d.estabelecimento_id=@Branch AND d.id=@Depot AND (@Address IS NULL OR e.id IS NOT NULL)
            FOR SHARE OF d
            """,new {Company=company,Branch=branch,Depot=depot,Address=address},s.Transaction,cancellationToken:ct));
        return result??throw new CatalogValidationException("Destino previsto: selecione um depósito da unidade de destino e, se informado, um endereço desse depósito.");
    }
    private static async Task<string> PositionLabelAsync(DbSession s,Guid company,StockPositionInfo p,CancellationToken ct)
        =>await s.Connection.QuerySingleAsync<string>(new CommandDefinition("SELECT d.codigo||' / '||e.codigo FROM est.depositos d JOIN est.enderecos e ON e.empresa_id=d.empresa_id AND e.deposito_id=d.id WHERE d.empresa_id=@Company AND d.id=@Depot AND e.id=@Address",new {Company=company,Depot=p.DepositoId,Address=p.EnderecoId},s.Transaction,cancellationToken:ct));

    private static async Task RequireBranchAsync(DbSession s,Guid company,Guid branch,CancellationToken ct,bool active)
    {
        var value=await s.Connection.QuerySingleOrDefaultAsync<bool?>(new CommandDefinition("SELECT ativo FROM infra.estabelecimentos WHERE empresa_id=@Company AND id=@Branch FOR SHARE",new {Company=company,Branch=branch},s.Transaction,cancellationToken:ct));
        if(value is null) throw new AccessDeniedException();
        if(active && !value.Value) throw new CatalogValidationException("A unidade de destino precisa estar ativa para expedir.");
    }
    private static async Task BalanceAsync(DbSession s,Guid company,Guid branch,StockPositionInfo p,decimal physical,decimal blocked,bool freeExit,CancellationToken ct)
    {
        var args=new {Company=company,Branch=branch,p.DepositoId,p.ProdutoId,p.LoteId,p.EnderecoId,Physical=physical,Blocked=blocked,FreeExit=freeExit,Max=StockMovementService.MaxQuantity};
        if(physical>0) {
            var count=await s.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO est.saldos_estoque(empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,saldo_atual,saldo_bloqueado)
                VALUES(@Company,@Branch,@DepositoId,@ProdutoId,@LoteId,@EnderecoId,@Physical,@Blocked)
                ON CONFLICT(empresa_id,deposito_id,produto_id,lote_id,endereco_id) DO UPDATE
                SET saldo_atual=est.saldos_estoque.saldo_atual+@Physical,saldo_bloqueado=est.saldos_estoque.saldo_bloqueado+@Blocked,ultima_movimentacao_utc=clock_timestamp()
                WHERE est.saldos_estoque.saldo_atual<=@Max-@Physical
                """,args,s.Transaction,cancellationToken:ct));
            if(count!=1) throw new CatalogValidationException("O recebimento ultrapassa o limite de saldo da posição.");
        } else {
            var count=await s.Connection.ExecuteAsync(new CommandDefinition("""
                UPDATE est.saldos_estoque SET saldo_atual=saldo_atual+@Physical,saldo_bloqueado=saldo_bloqueado+@Blocked,ultima_movimentacao_utc=clock_timestamp()
                WHERE empresa_id=@Company AND estabelecimento_id=@Branch AND deposito_id=@DepositoId AND produto_id=@ProdutoId AND lote_id=@LoteId AND endereco_id=@EnderecoId
                  AND saldo_atual+@Physical>=0 AND saldo_bloqueado+@Blocked>=0
                  AND (NOT @FreeExit OR saldo_atual-saldo_reservado-saldo_bloqueado>=-@Physical)
                """,args,s.Transaction,cancellationToken:ct));
            if(count!=1) throw new StockInsufficientException();
        }
    }
    private static async Task MovementAsync(DbSession s,Guid id,Guid transfer,Guid company,Guid branch,StockPositionInfo p,string type,decimal quantity,string reason,ClaimsPrincipal actor,Guid key,CancellationToken ct)
    {
        await StockLedger.MovementAsync(s,id,company,branch,p,type,quantity,reason,AccessService.ActorId(actor),key,null,null,ct,transfer);
    }
    private static Task<int> EventAsync(DbSession s,Guid id,Guid transfer,Guid company,Guid branch,string type,decimal quantity,string reason,string location,string custody,Guid? occurrence,ClaimsPrincipal actor,Guid key,CancellationToken ct,StockPositionInfo? position=null)
        =>s.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO est.transferencia_eventos(id,empresa_id,transferencia_id,estabelecimento_id,ocorrencia_id,tipo,quantidade,motivo,localizacao,custodia,usuario_id,operacao_id,deposito_id,endereco_id)
            VALUES(@Id,@Company,@Transfer,@Branch,@Occurrence,@Type,@Quantity,@Reason,@Location,@Custody,@Actor,@Key,@Depot,@Address)
            """,new {Id=id,Company=company,Transfer=transfer,Branch=branch,Occurrence=occurrence,Type=type,Quantity=quantity,Reason=reason,Location=location,Custody=custody,Actor=AccessService.ActorId(actor),Key=key,Depot=position?.DepositoId,Address=position?.EnderecoId},s.Transaction,cancellationToken:ct));

    private const string ReadSql="""
        SELECT t.id,t.origem_id AS OrigemId,t.destino_id AS DestinoId,t.deposito_origem_id AS DepositoOrigemId,t.endereco_origem_id AS EnderecoOrigemId,
            t.deposito_destino_id AS DepositoDestinoId,t.endereco_destino_id AS EnderecoDestinoId,t.produto_id AS ProdutoId,t.lote_id AS LoteId,t.unidade_id AS UnidadeId,
            t.referencia,t.quantidade,t.recebida,t.avariada,t.recusada,t.reentregue,t.retorno_recusa AS RetornoRecusa,t.retorno_avaria AS RetornoAvaria,t.retornada,t.liberada,t.liberada_retorno AS LiberadaRetorno,
            o.codigo AS Origem,d.codigo AS Destino,p.codigo||' — '||p.nome AS Produto,l.codigo AS Lote,u.codigo AS Unidade,
            po.codigo AS DepositoOrigem,eo.codigo AS EnderecoOrigem,pd.codigo AS DepositoDestino,ed.codigo AS EnderecoDestino,t.criada_utc AS CriadaUtc
        FROM est.transferencias t JOIN infra.estabelecimentos o ON o.empresa_id=t.empresa_id AND o.id=t.origem_id
        JOIN infra.estabelecimentos d ON d.empresa_id=t.empresa_id AND d.id=t.destino_id
        JOIN est.produtos p ON p.empresa_id=t.empresa_id AND p.id=t.produto_id
        JOIN est.lotes l ON l.empresa_id=t.empresa_id AND l.id=t.lote_id
        JOIN est.unidades u ON u.empresa_id=t.empresa_id AND u.id=t.unidade_id
        JOIN est.depositos po ON po.empresa_id=t.empresa_id AND po.id=t.deposito_origem_id
        JOIN est.depositos pd ON pd.empresa_id=t.empresa_id AND pd.id=t.deposito_destino_id
        JOIN est.enderecos eo ON eo.empresa_id=t.empresa_id AND eo.id=t.endereco_origem_id
        LEFT JOIN est.enderecos ed ON ed.empresa_id=t.empresa_id AND ed.id=t.endereco_destino_id
        WHERE t.empresa_id=@Company AND (t.origem_id=@Branch OR t.destino_id=@Branch)
        """;
    private static Task<StockTransferRow?> ReadAsync(NpgsqlConnection c,NpgsqlTransaction? tx,Guid company,Guid branch,Guid id,CancellationToken ct)
        =>c.QuerySingleOrDefaultAsync<StockTransferRow>(new CommandDefinition(ReadSql+" AND t.id=@Id",new {Company=company,Branch=branch,Id=id},tx,cancellationToken:ct));
    public async Task<StockPage<StockTransferRow>> ListAsync(ClaimsPrincipal actor,Guid company,Guid branch,int page,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"estoque.consultar",ct);ValidatePage(page);
        await using var c=await source.OpenConnectionAsync(ct);
        var rows=(await c.QueryAsync<StockTransferRow>(new CommandDefinition(ReadSql+" ORDER BY t.criada_utc DESC,t.id DESC OFFSET @Offset LIMIT 51",new {Company=company,Branch=branch,Offset=(page-1)*50},cancellationToken:ct))).AsList();
        return new(rows.Take(50).ToArray(),rows.Count>50,page);
    }
    public async Task<TransferDetail?> DetailsAsync(ClaimsPrincipal actor,Guid company,Guid branch,Guid id,int page,CancellationToken ct)
    {
        await access.RequireAsync(actor,company,branch,"estoque.consultar",ct);ValidatePage(page);
        await using var c=await source.OpenConnectionAsync(ct);
        // Uma fotografia consistente evita combinar acumulados anteriores com eventos posteriores.
        await using var tx=await c.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        var t=await ReadAsync(c,tx,company,branch,id,ct);if(t is null) return null;
        var args=new {Company=company,Id=id,Offset=(page-1)*50};
        var occurrences=(await c.QueryAsync<TransferOccurrence>(new CommandDefinition("SELECT o.id,o.tipo::text AS Tipo,o.quantidade,o.resolvida,o.localizacao,o.custodia,o.deposito_id AS DepositoId,o.endereco_id AS EnderecoId,d.codigo||' / '||e.codigo AS Posicao FROM est.transferencia_ocorrencias o LEFT JOIN est.depositos d ON d.empresa_id=o.empresa_id AND d.id=o.deposito_id LEFT JOIN est.enderecos e ON e.empresa_id=o.empresa_id AND e.id=o.endereco_id WHERE o.empresa_id=@Company AND o.transferencia_id=@Id AND o.resolvida<o.quantidade ORDER BY o.criada_utc,o.id",args,tx,cancellationToken:ct))).AsList();
        var events=(await c.QueryAsync<TransferEvent>(new CommandDefinition("SELECT v.id,v.tipo,v.quantidade,v.motivo,v.localizacao,v.custodia,v.instante_utc AS InstanteUtc,d.codigo AS Deposito,e.codigo AS Endereco FROM est.transferencia_eventos v LEFT JOIN est.depositos d ON d.empresa_id=v.empresa_id AND d.id=v.deposito_id LEFT JOIN est.enderecos e ON e.empresa_id=v.empresa_id AND e.id=v.endereco_id WHERE v.empresa_id=@Company AND v.transferencia_id=@Id ORDER BY v.instante_utc DESC,v.id DESC OFFSET @Offset LIMIT 51",args,tx,cancellationToken:ct))).AsList();
        await tx.CommitAsync(ct);
        return new(t,occurrences,new(events.Take(50).ToArray(),events.Count>50,page));
    }
    public async Task<TransferDestinations> DestinationsAsync(ClaimsPrincipal actor,Guid company,Guid branch,CancellationToken ct,Guid[]? selected=null)
    {
        await access.RequireAsync(actor,company,branch,"estoque.expedir",ct);
        if(selected?.Length>500)throw new CatalogValidationException("Muitos itens selecionados.");
        await using var c=await source.OpenConnectionAsync(ct);
        using var rows=await c.QueryMultipleAsync(new CommandDefinition("""
            SELECT s.id,s.codigo||' — '||s.nome AS Label,
                EXISTS(SELECT 1 FROM est.depositos d WHERE d.empresa_id=s.empresa_id AND d.estabelecimento_id=s.id AND d.ativo) AS HasActiveDepot
            FROM infra.estabelecimentos s WHERE s.empresa_id=@Company AND s.id<>@Branch AND s.ativo ORDER BY (s.id=ANY(@Selected)) DESC,s.codigo,s.id LIMIT @Limit;
            SELECT d.id,d.estabelecimento_id AS BranchId,s.codigo||' / '||d.codigo||' — '||d.nome AS Label,d.controla_endereco AS Controlado
            FROM est.depositos d JOIN infra.estabelecimentos s ON s.empresa_id=d.empresa_id AND s.id=d.estabelecimento_id
            WHERE d.empresa_id=@Company AND d.estabelecimento_id<>@Branch AND d.ativo AND s.ativo ORDER BY (d.id=ANY(@Selected)) DESC,s.codigo,d.codigo,d.id LIMIT @Limit;
            SELECT e.id,e.deposito_id AS DepotId,d.codigo||' / '||e.codigo AS Label FROM est.enderecos e
            JOIN est.depositos d ON d.empresa_id=e.empresa_id AND d.id=e.deposito_id
            JOIN infra.estabelecimentos s ON s.empresa_id=d.empresa_id AND s.id=d.estabelecimento_id
            WHERE e.empresa_id=@Company AND d.estabelecimento_id<>@Branch AND e.ativo AND d.ativo AND s.ativo ORDER BY (e.id=ANY(@Selected)) DESC,d.codigo,e.codigo,e.id LIMIT @Limit;
            """,new {Company=company,Branch=branch,Selected=selected??[],Limit=50+(selected?.Length??0)},cancellationToken:ct));
        var branches=(await rows.ReadAsync<TransferBranch>()).AsList();
        return new((await rows.ReadAsync<TransferDestination>()).AsList(),(await rows.ReadAsync<TransferAddress>()).AsList()) {Branches=branches};
    }
    private static void ValidatePage(int page) {if(page is <1 or >100000) throw new CatalogValidationException("Página inválida.");}
}
