using System.Security.Claims;
using Microsoft.Extensions.AI;
using Ofir.Estoque;
using Ofir.Infrastructure;
using Ofir.Producao;
using Ofir.Web.Assistant;

namespace Ofir.Tests;

public sealed class MaterialAssistantTests
{
    private static AssistantContext Context(Guid? branch = null) => new(new ClaimsPrincipal(new ClaimsIdentity([
        new(ClaimTypes.NameIdentifier, "5a75d163-8776-4335-8643-847e9932c721"),
        new("ofir.session_version", "1")], "Cookies")), Guid.Parse("eb6c8e43-e38f-42c7-a1f0-1113d8593b22"), branch ?? Guid.Parse("d21e864e-bb6a-40d6-8fc4-5000091d8d45"));

    private static ValueTask<object?> Tool(ChatOptions options, string name, params (string Key, object? Value)[] args) =>
        ((AIFunction)options.Tools!.Single(t => t.Name == name)).InvokeAsync(new AIFunctionArguments(args.ToDictionary(a => a.Key, a => a.Value)));

    [Fact]
    public async Task UniquePlanUsesDomainReportAndRetainsDecimalShortage()
    {
        var data = new Data();
        using var service = new MaterialAssistantService(data, new Model(async options =>
        {
            await Tool(options, "PesquisarFichasTecnicas", ("produto", "ABC"));
            await Tool(options, "ConferirMateriais", ("fichaId", data.Plans[0].Id.ToString()), ("quantidade", 5.5m));
        }));
        var result = await service.ChatAsync(Context(), new(Guid.NewGuid(), "Preciso produzir 5,5 unidades de ABC"), default);
        Assert.NotNull(result.Relatorio);
        Assert.Equal(13.75m, result.Relatorio.Conferencia.Materials[0].Necessario);
        Assert.Equal(3.75m, result.Relatorio.Conferencia.Materials[0].Falta);
        Assert.False(result.Relatorio.Conferencia.Suficiente);
        Assert.Equal(1, data.Reviews);
        Assert.Equal(2, result.Consultas.Count);
        Assert.Empty(result.Fichas);
    }

    [Fact]
    public async Task AmbiguousVersionsRequireExplicitChoiceBeforeAnyStockQuery()
    {
        var data = new Data();
        data.Plans.Add(new(Guid.NewGuid(), "ABC — Produto", 2, "Outra versão", "UN"));
        var calls = 0;
        using var service = new MaterialAssistantService(data, new Model(async options =>
        {
            if (calls++ == 0) await Tool(options, "PesquisarFichasTecnicas", ("produto", "ABC"));
            await Tool(options, "ConferirMateriais", ("fichaId", data.Plans[1].Id.ToString()), ("quantidade", 10m));
        }));
        var conversation = Guid.NewGuid();
        var first = await service.ChatAsync(Context(), new(conversation, "Preciso produzir 10 unidades de ABC"), default);
        Assert.Null(first.Relatorio);
        Assert.Equal(2, first.Fichas.Count);
        Assert.Equal(0, data.Reviews);
        var second = await service.ChatAsync(Context(), new(conversation, "Usar a versão escolhida", data.Plans[1].Id), default);
        Assert.Equal(data.Plans[1].Id, second.Relatorio?.Ficha.Id);
        Assert.Equal(1, data.Reviews);
    }

    [Fact]
    public async Task ModelCannotInventMissingQuantityOrPlanId()
    {
        var data = new Data();
        using var service = new MaterialAssistantService(data, new Model(async options =>
        {
            await Tool(options, "PesquisarFichasTecnicas", ("produto", "ABC"));
            await Tool(options, "ConferirMateriais", ("fichaId", Guid.NewGuid().ToString()), ("quantidade", 1m));
            await Tool(options, "ConferirMateriais", ("fichaId", data.Plans[0].Id.ToString()), ("quantidade", 1m));
        }));
        var result = await service.ChatAsync(Context(), new(Guid.NewGuid(), "Preciso produzir ABC"), default);
        Assert.Null(result.Relatorio);
        Assert.Contains("Qual quantidade", result.Resposta);
        Assert.Equal(0, data.Reviews);
    }

    [Fact]
    public async Task PlanChoiceCannotBeReusedByAnotherBranchOrConversation()
    {
        var data = new Data();
        using var service = new MaterialAssistantService(data, new Model(async options =>
        { await Tool(options, "PesquisarFichasTecnicas", ("produto", "ABC")); }));
        var conversation = Guid.NewGuid();
        await service.ChatAsync(Context(), new(conversation, "ABC"), default);
        await Assert.ThrowsAsync<CatalogValidationException>(() => service.ChatAsync(Context(Guid.NewGuid()),
            new(conversation, "Usar ficha", data.Plans[0].Id), default));
        await Assert.ThrowsAsync<CatalogValidationException>(() => service.ChatAsync(Context(),
            new(Guid.NewGuid(), "Usar ficha", data.Plans[0].Id), default));
        Assert.Equal(0, data.Reviews);
    }

    [Fact]
    public async Task RevocationDuringGenerationBlocksReturningTheAnswer()
    {
        var data = new Data();
        using var service = new MaterialAssistantService(data, new Model(_ => { data.Denied = true; return Task.CompletedTask; }));
        await Assert.ThrowsAsync<AccessDeniedException>(() => service.ChatAsync(Context(), new(Guid.NewGuid(), "ABC"), default));
    }

    [Fact]
    public async Task CompletedDomainReportSurvivesFailureOfFinalModelComment()
    {
        var data = new Data();
        using var service = new MaterialAssistantService(data, new Model(async options =>
        {
            await Tool(options, "PesquisarFichasTecnicas", ("produto", "ABC"));
            await Tool(options, "ConferirMateriais", ("fichaId", data.Plans[0].Id.ToString()), ("quantidade", 5m));
            throw new AssistantUnavailableException();
        }));
        var result = await service.ChatAsync(Context(), new(Guid.NewGuid(), "Produzir 5 unidades de ABC"), default);
        Assert.NotNull(result.Relatorio);
        Assert.Contains("2,5", result.Resposta);
    }

    [Fact]
    public async Task SearchOnlyModelStillCompletesUnambiguousDomainCheck()
    {
        var data = new Data();
        using var service = new MaterialAssistantService(data, new Model(async options =>
        {
            if(options.Tools is not null) await Tool(options,"PesquisarFichasTecnicas",("produto","ABC"));
        }));
        var result = await service.ChatAsync(Context(),new(Guid.NewGuid(),"Preciso produzir 10 unidades de ABC"),default);
        Assert.NotNull(result.Relatorio);
        Assert.Equal(10,result.Relatorio.Conferencia.Quantidade);
        Assert.Equal(15,result.Relatorio.Conferencia.Materials[0].Falta);
        Assert.Contains("faltam 15 KG",result.Resposta);
        Assert.Equal(1,data.Reviews);
    }

    [Theory]
    [InlineData("Preciso produzir ABC")]
    [InlineData("Consultar produto 123")]
    [InlineData("Preciso produzir -1 unidades de ABC")]
    public async Task SearchAloneCannotTurnProductCodeOrMissingQuantityIntoAnAmount(string question)
    {
        var data = new Data();
        using var service = new MaterialAssistantService(data, new Model(async options =>
        { if(options.Tools is not null) await Tool(options,"PesquisarFichasTecnicas",("produto","ABC")); }));
        var result = await service.ChatAsync(Context(),new(Guid.NewGuid(),question),default);
        Assert.Null(result.Relatorio);
        Assert.Contains("Qual quantidade",result.Resposta);
        Assert.Equal(0,data.Reviews);
    }

    [Fact]
    public async Task TwoThousandFromUserScreenshotCannotBeReducedToTwoByModel()
    {
        var data = new Data { PerUnit = 1, Available = 1557 };
        using var service = new MaterialAssistantService(data, new Model(async options =>
        {
            await Tool(options,"PesquisarFichasTecnicas",("produto","PRD-001"));
            // Mesmo se o modelo pedir 2, o servidor exige os 2000 solicitados e calcula com esse valor.
            await Tool(options,"ConferirMateriais",("fichaId",data.Plans[0].Id.ToString()),("quantidade",2m));
        }));
        var result = await service.ChatAsync(Context(),new(Guid.NewGuid(),
            "verifique se tenho o necessário pra produtis 2 mil unidades do produto PRD-001"),default);
        Assert.NotNull(result.Relatorio);
        Assert.Equal(2000,result.Relatorio.Conferencia.Quantidade);
        Assert.Equal(2000,result.Relatorio.Conferencia.Materials[0].Necessario);
        Assert.Equal(443,result.Relatorio.Conferencia.Materials[0].Falta);
        Assert.False(result.Relatorio.Conferencia.Suficiente);
        Assert.Equal(1,data.Reviews);
    }

    [Theory]
    [InlineData("2 mil unidades", "2000")]
    [InlineData("2mil unidades", "2000")]
    [InlineData("2 mil, por favor", "2000")]
    [InlineData("2,5 mil unidades", "2500")]
    [InlineData("2.5 mil unidades", "2500")]
    [InlineData("2.000 unidades", "2000")]
    [InlineData("2.000,5 unidades", "2000.5")]
    [InlineData("1.234 unidades", "1234")]
    [InlineData("1.234.567 unidades", "1234567")]
    [InlineData("1 milhão de unidades", "1000000")]
    [InlineData("2 milhões de unidades", "2000000")]
    [InlineData("2,5 milhões de unidades", "2500000")]
    [InlineData("1 bilhão de unidades", "1000000000")]
    [InlineData("2000", "2000")]
    [InlineData("2,5 unidades", "2.5")]
    [InlineData("2.5 unidades", "2.5")]
    [InlineData("0.125 unidades", "0.125")]
    public async Task QuantityExpressionsKeepTheirWholeMagnitude(string expression,string expected)
    {
        var data = new Data();
        using var service = new MaterialAssistantService(data,new Model(async options =>
        { await Tool(options,"PesquisarFichasTecnicas",("produto","PRD-001")); }));
        var result = await service.ChatAsync(Context(),new(Guid.NewGuid(),$"Preciso produzir {expression} do produto PRD-001"),default);
        Assert.NotNull(result.Relatorio);
        var quantity=decimal.Parse(expected,System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(quantity,result.Relatorio.Conferencia.Quantidade);
        Assert.Equal(quantity*data.PerUnit,result.Relatorio.Conferencia.Materials[0].Necessario);
    }

    [Theory]
    [InlineData("2 mil ou 3 mil unidades")]
    [InlineData("2 mil e 500 unidades")]
    [InlineData("2 mil e quinhentas unidades")]
    [InlineData("1 milhão e meio de unidades")]
    [InlineData("2 centenas de unidades")]
    [InlineData("2 milhares de unidades")]
    [InlineData("2 trilhões de unidades")]
    [InlineData("12.34.56 unidades")]
    [InlineData("10000000000000000000000000000 bilhões de unidades")]
    [InlineData("-2 mil unidades")]
    [InlineData("dois mil unidades")]
    public async Task UnclearOrUnsupportedAmountAsksAgainAndDoesNotReusePreviousQuantity(string expression)
    {
        var data = new Data();
        using var service = new MaterialAssistantService(data,new Model(async options =>
        { await Tool(options,"PesquisarFichasTecnicas",("produto","PRD-001")); }));
        var conversation=Guid.NewGuid();
        await service.ChatAsync(Context(),new(conversation,"Preciso produzir 10 unidades do produto PRD-001"),default);
        Assert.Equal(1,data.Reviews);
        var result = await service.ChatAsync(Context(),new(conversation,$"Preciso produzir {expression} do produto PRD-001"),default);
        Assert.Null(result.Relatorio);
        Assert.Contains("Qual quantidade",result.Resposta);
        Assert.Equal(1,data.Reviews);
    }

    private sealed class Model(Func<ChatOptions, Task> action) : IAssistantModel
    {
        public async Task<ChatResponse> RespondAsync(IEnumerable<ChatMessage> messages, ChatOptions options, CancellationToken ct)
        {
            await action(options);
            return new(new ChatMessage(ChatRole.Assistant, "Resposta de teste, sem depender de modelo externo."));
        }
    }

    private sealed class Data : IAssistantMaterials
    {
        public List<AssistantPlan> Plans { get; } = [new(Guid.NewGuid(), "ABC — Produto", 1, "Ficha teste", "UN")];
        public int Reviews { get; private set; }
        public bool Denied { get; set; }
        public decimal PerUnit { get; set; } = 2.5m;
        public decimal Available { get; set; } = 10;
        public Task RequireAsync(AssistantContext context, CancellationToken ct) => Denied ? Task.FromException(new AccessDeniedException()) : Task.CompletedTask;
        public async Task<IReadOnlyList<AssistantPlan>> FindAsync(AssistantContext context, string text, CancellationToken ct)
        { await RequireAsync(context, ct); return Plans; }
        public async Task<AssistantReport> ReviewAsync(AssistantContext context, Guid plan, decimal quantity, CancellationToken ct)
        {
            await RequireAsync(context, ct); Reviews++;
            var material = Guid.NewGuid();
            return new(Plans.Single(p => p.Id == plan), new(quantity, DateTime.UtcNow,
                [new(material, "MP — Material", "KG", PerUnit, quantity * PerUnit, new(material, Available+5, 3, 2, 0, Available))]));
        }
    }
}
