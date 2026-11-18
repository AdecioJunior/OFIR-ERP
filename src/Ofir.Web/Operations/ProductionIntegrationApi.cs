using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Ofir.Infrastructure;
using Ofir.Producao;

namespace Ofir.Web.Operations;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record IntegrationMaterial(Guid ProdutoId,Guid DepositoId,Guid? LoteId,Guid? EnderecoId,decimal Quantidade);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record IntegrationReport(decimal Quantidade,decimal Perdas,string? Observacoes,string? MotivoPerda,bool LiberarRestante,IReadOnlyList<IntegrationMaterial>? Materiais);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record IntegrationPhase(string? Observacoes);

public static class ProductionIntegrationApi
{
    public static void Map(WebApplication app)
    {
        var api=app.MapGroup("/api/v1/integracao/empresas/{empresaId:guid}/estabelecimentos/{estabelecimentoId:guid}")
            .RequireAuthorization(new AuthorizeAttribute{AuthenticationSchemes=IntegrationAccess.Scheme});
        api.MapGet("/openapi.json",async(Guid empresaId,Guid estabelecimentoId,HttpContext context,AccessService access,CancellationToken ct)=>
        {
            await access.RequireAsync(context.User,empresaId,estabelecimentoId,"producao.consultar",ct);
            return Results.File(Path.Combine(app.Environment.WebRootPath,"contracts","ofir-production-v1.openapi.json"),"application/json");
        });
        api.MapGet("/ordens",async(Guid empresaId,Guid estabelecimentoId,int? page,HttpContext context,ProductionOrderService orders,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            var rows=await orders.ListAsync(context.User,empresaId,estabelecimentoId,page??1,ct);
            return Results.Ok(new{page=page??1,hasMore=rows.Count>50,rows=rows.Take(50).Select(o=>new{o.Id,o.Referencia,o.ProdutoId,o.UnidadeId,o.Quantidade,o.Estado,o.Versao})});
        });
        api.MapGet("/ordens/{id:guid}",async(Guid empresaId,Guid estabelecimentoId,Guid id,HttpContext context,ProductionOrderService orders,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            var detail=await orders.DetailsAsync(context.User,empresaId,estabelecimentoId,id,ct);if(detail is null)return Results.NotFound();
            return Results.Ok(new{detail.Order.Id,detail.Order.Referencia,detail.Order.ProdutoId,detail.Order.UnidadeId,detail.Order.Quantidade,detail.Order.Estado,detail.Order.Versao,
                etapas=detail.Steps.Select(e=>new{e.Id,e.Sequencia,e.ResponsavelId,e.Estado,e.Apontada,e.Aprovada,e.Perdas,e.Meta,e.ExigeConsumo,e.ControlaQuantidades,e.GeraEntrada,e.ExigeQualidade}),
                insumos=detail.Components.Select(c=>new{c.ProdutoId,c.UnidadeId,c.PorUnidade,c.Sequencia}),
                empenhos=detail.Commitments?.Select(c=>new{c.EtapaId,c.ProdutoId,c.DepositoId,c.LoteId,c.EnderecoId,c.Aberta})});
        });
        api.MapPost("/ordens/{id:guid}/etapas/{etapaId:guid}/apontamentos",async(Guid empresaId,Guid estabelecimentoId,Guid id,Guid etapaId,IntegrationReport input,HttpContext context,ProductionOrderService orders,CancellationToken ct)=>
        {
            var key=Key(context);var materials=input.Materiais??[];
            if(materials.Count>100)throw new CatalogValidationException("Informe até cem materiais.");
            var result=await orders.ReportAsync(context.User,empresaId,estabelecimentoId,new(key,id,etapaId,input.Quantidade,input.Observacoes??"",
                materials.Select(m=>new MaterialInput(m.ProdutoId,m.DepositoId,m.LoteId,m.EnderecoId,m.Quantidade)).ToArray(),input.LiberarRestante,input.Perdas,input.MotivoPerda??""),ct);
            return Results.Created(OrderUrl(empresaId,estabelecimentoId,id),new{operationId=key,resultId=result,orderId=id});
        });
        api.MapPost("/ordens/{id:guid}/etapas/{etapaId:guid}/conclusao",async(Guid empresaId,Guid estabelecimentoId,Guid id,Guid etapaId,IntegrationPhase input,HttpContext context,ProductionOrderService orders,CancellationToken ct)=>
        {
            var key=Key(context);var result=await orders.CompletePhaseAsync(context.User,empresaId,estabelecimentoId,new(key,id,etapaId,input.Observacoes??""),ct);
            return Results.Created(OrderUrl(empresaId,estabelecimentoId,id),new{operationId=key,resultId=result,orderId=id});
        });
        api.MapPost("/ordens/{id:guid}/etapas/{etapaId:guid}/inicio",async(Guid empresaId,Guid estabelecimentoId,Guid id,Guid etapaId,IntegrationPhase input,HttpContext context,ProductionOrderService orders,CancellationToken ct)=>
        {
            var key=Key(context);var result=await orders.StartAsync(context.User,empresaId,estabelecimentoId,new(key,id,etapaId,input.Observacoes??""),ct);
            return Results.Created(OrderUrl(empresaId,estabelecimentoId,id),new{operationId=key,resultId=result,orderId=id});
        });
        api.MapGet("/ordens/{id:guid}/etapas/{etapaId:guid}/operacoes/{key:guid}",async(Guid empresaId,Guid estabelecimentoId,Guid id,Guid etapaId,Guid key,string? action,HttpContext context,ProductionOrderService orders,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            var kind=action switch{null or "apontar"=>"producao.apontar","iniciar"=>"producao.etapa.iniciar",_=>throw new CatalogValidationException("Ação de consulta inválida.")};
            var receipt=await orders.StatusAsync(context.User,empresaId,estabelecimentoId,kind,key,id,etapaId,ct);
            return Results.Ok(new{operationId=key,confirmed=receipt is not null,receipt,detail=receipt is null?"Não confirmada até esta consulta. Preserve a mesma chave ao conferir ou reenviar.":"Operação confirmada."});
        });
    }
    private static Guid Key(HttpContext context)
    {
        if(context.Request.Headers["Idempotency-Key"].Count!=1||!Guid.TryParseExact(context.Request.Headers["Idempotency-Key"],"D",out var key)||key==Guid.Empty)
            throw new BadHttpRequestException("Informe Idempotency-Key como UUID.");
        return key;
    }
    private static string OrderUrl(Guid company,Guid branch,Guid order)=>$"/api/v1/integracao/empresas/{company}/estabelecimentos/{branch}/ordens/{order}";
}
