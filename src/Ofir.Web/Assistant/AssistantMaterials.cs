using System.Security.Claims;
using Ofir.Infrastructure;
using Ofir.Producao;

namespace Ofir.Web.Assistant;

public sealed record AssistantContext(ClaimsPrincipal Actor, Guid Company, Guid Branch);
public sealed record AssistantPlan(Guid Id, string Produto, int Numero, string Descricao, string Unidade);
public sealed record AssistantReport(AssistantPlan Ficha, ProductionMaterialReview Conferencia);
public sealed record MaterialChatRequest(Guid ConversaId, string Mensagem, Guid? FichaId = null);
public sealed record MaterialChatResponse(string Resposta, IReadOnlyList<AssistantPlan> Fichas,
    AssistantReport? Relatorio, IReadOnlyList<string> Consultas);

public interface IAssistantMaterials
{
    Task RequireAsync(AssistantContext context, CancellationToken ct);
    Task<IReadOnlyList<AssistantPlan>> FindAsync(AssistantContext context, string text, CancellationToken ct);
    Task<AssistantReport> ReviewAsync(AssistantContext context, Guid plan, decimal quantity, CancellationToken ct);
}

// A IA usa somente contratos de consulta dos módulos existentes.
public sealed class AssistantMaterials(AccessService access, ProductionCatalogService catalog,
    ProductionOrderService orders) : IAssistantMaterials
{
    public async Task RequireAsync(AssistantContext context, CancellationToken ct)
    {
        await access.RequireAsync(context.Actor, context.Company, context.Branch, "estoque.consultar", ct);
        await access.RequireAsync(context.Actor, context.Company, context.Branch, "producao.consultar", ct);
        await access.RequireAsync(context.Actor, context.Company, context.Branch, "producao.gerir", ct);
    }

    public async Task<IReadOnlyList<AssistantPlan>> FindAsync(AssistantContext context, string text, CancellationToken ct)
    {
        await RequireAsync(context, ct);
        var rows = await catalog.PlansAsync(context.Actor, context.Company, context.Branch, ct,
            new(Text: text, PublishedOnly: true));
        return rows.Select(p => new AssistantPlan(p.Id, p.Produto, p.Numero, p.Descricao, p.Unidade)).ToArray();
    }

    public async Task<AssistantReport> ReviewAsync(AssistantContext context, Guid plan, decimal quantity, CancellationToken ct)
    {
        await RequireAsync(context, ct);
        var detail = await catalog.PlanAsync(context.Actor, context.Company, context.Branch, plan, ct);
        if (detail is null) throw new AccessDeniedException();
        var review = await orders.ReviewMaterialsAsync(context.Actor, context.Company, context.Branch, plan, quantity, ct);
        var p = detail.Plan;
        return new(new(p.Id, p.Produto, p.Numero, p.Descricao, p.Unidade), review);
    }
}
