using MudBlazor.Services;
using Npgsql;
using Ofir.Infrastructure;
using Ofir.Web.Components;
using Microsoft.AspNetCore.Authentication.Cookies;
using Ofir.Estoque;
using Ofir.Producao;
using Ofir.Compras;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Console;
using Ofir.Web.Operations;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole(options => options.FormatterName = "ofir-json");
builder.Logging.AddConsoleFormatter<OfirJsonFormatter, ConsoleFormatterOptions>();
if (builder.Configuration["DataProtection:KeysPath"] is { Length: >0 } keysPath)
    builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keysPath));
NpgsqlDataSource configuredDataSource;
IntegrationAuthentication configuredIntegration;
OutboxSettings outboxSettings;
OperationsSettings operationsSettings;
try {
    configuredIntegration=new IntegrationAuthentication(builder.Configuration,builder.Environment);
    outboxSettings=builder.Configuration.GetSection("Outbox").Get<OutboxSettings>()??new();outboxSettings.Validate();
    operationsSettings=builder.Configuration.GetSection("Operations").Get<OperationsSettings>()??new();operationsSettings.Validate();
    configuredDataSource = HostConfiguration.CreateDataSource(builder.Configuration);
}
catch (InvalidOperationException)
{
    using var startupLogs = LoggerFactory.Create(logging => logging
        .AddConsole(options => options.FormatterName = "ofir-json")
        .AddConsoleFormatter<OfirJsonFormatter, ConsoleFormatterOptions>());
    startupLogs.CreateLogger("Ofir.Startup").LogCritical("Inicialização recusada: {ErrorType}", "OFIR_CONFIG_INVALID");
    Environment.ExitCode = 78;
    return;
}
await using var dataSource = configuredDataSource;
using var integrationAuthentication=configuredIntegration;
builder.Services.AddSingleton(integrationAuthentication);
builder.Services.AddSingleton(outboxSettings);
builder.Services.AddSingleton(operationsSettings);
builder.Services.AddSingleton<ApplicationAvailability>();
builder.Services.AddSingleton<OperationalMetrics>();
builder.Services.AddSingleton<CircuitMetrics>();
builder.Services.AddSingleton<Microsoft.AspNetCore.Components.Server.Circuits.CircuitHandler>(s=>s.GetRequiredService<CircuitMetrics>());
builder.Services.Configure<HostOptions>(o=>o.ShutdownTimeout=TimeSpan.FromSeconds(operationsSettings.ShutdownSeconds));
builder.Services.AddSingleton(dataSource);
builder.Services.AddSingleton<DatabaseProbe>();
builder.Services.AddSingleton<AccessService>();
builder.Services.AddSingleton<ApplicationTransaction>();
builder.Services.AddSingleton<OrganizationService>();
builder.Services.AddSingleton<StockCatalogService>();
builder.Services.AddSingleton<StockMovementService>();
builder.Services.AddSingleton<StockReceiptService>();
builder.Services.AddSingleton<StockReservationService>();
builder.Services.AddSingleton<StockReversalService>();
builder.Services.AddSingleton<StockTransferService>();
builder.Services.AddSingleton<StockLotQualityService>();
builder.Services.AddSingleton<PartnerService>();
builder.Services.AddSingleton<PrivacyPolicyService>();
builder.Services.AddSingleton<UserAdministrationService>();
builder.Services.AddSingleton<BranchAccessService>();
builder.Services.AddSingleton<ProductionStockService>();
builder.Services.AddSingleton<StockOperationStatusService>();
builder.Services.AddSingleton<IntegrationIdentityService>();
builder.Services.AddSingleton<ProductionOutboxService>();
builder.Services.AddSingleton<IProductionEventReceiver,LocalProductionReceiver>();
builder.Services.AddHostedService<ProductionOutboxWorker>();
builder.Services.AddSingleton<ProductionCatalogService>();
builder.Services.AddSingleton<ProductionOrderService>();
builder.Services.AddSingleton<Ofir.Web.Assistant.IAssistantMaterials,Ofir.Web.Assistant.AssistantMaterials>();
builder.Services.AddSingleton<Ofir.Web.Assistant.IAssistantModel,Ofir.Web.Assistant.OllamaAssistantModel>();
builder.Services.AddSingleton<Ofir.Web.Assistant.MaterialAssistantService>();
builder.Services.AddSingleton<PcpService>();
builder.Services.AddSingleton<PurchaseOrderService>();
builder.Services.AddRazorPages();
builder.Services.AddAuthentication("Cookies").AddCookie(options =>
{
    options.LoginPath = "/conta/entrar";
    options.Cookie.Name = "Ofir.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
    options.SlidingExpiration = true;
    options.Events.OnValidatePrincipal = async context =>
    {
        var access = context.HttpContext.RequestServices.GetRequiredService<AccessService>();
        if (context.Principal is null || !await access.IsSessionValidAsync(context.Principal, context.HttpContext.RequestAborted))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync("Cookies");
        }
    };
    options.Events.OnRedirectToLogin = context =>
    {
        if (HttpProblems.WantsJson(context.HttpContext)) context.Response.StatusCode = 401;
        else context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; };
});
builder.Services.AddAuthentication().AddJwtBearer(IntegrationAccess.Scheme,integrationAuthentication.Configure);
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        context.Request.Path.Equals("/conta/entrar", StringComparison.OrdinalIgnoreCase) && HttpMethods.IsPost(context.Request.Method)
            ? RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
            { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true })
            : RateLimitPartition.GetNoLimiter("unlimited"));
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = "60";
        if (HttpProblems.WantsJson(context.HttpContext)) await HttpProblems.WriteAsync(context.HttpContext, 429);
        else
        {
            context.HttpContext.Response.StatusCode = 429;
            await context.HttpContext.Response.WriteAsync("Muitas tentativas de acesso. Aguarde um minuto antes de tentar novamente.", token);
        }
    };
});
builder.Services.AddMudServices();
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
var app = builder.Build();
Ofir.Web.Documents.PurchasePdf.ConfigureFonts(app.Environment.WebRootPath);
var availability=app.Services.GetRequiredService<ApplicationAvailability>();
var operationalMetrics=app.Services.GetRequiredService<OperationalMetrics>();
app.Lifetime.ApplicationStopping.Register(availability.BeginDrain);
app.UseMiddleware<RequestDiagnosticsMiddleware>();
app.Use(async(context,next)=>{
    if(availability.IsDraining&&!context.Request.Path.StartsWithSegments("/health")&&!context.Request.Path.StartsWithSegments("/ops")){
        context.Response.Headers.RetryAfter="5";await HttpProblems.WriteAsync(context,503,"APPLICATION_DRAINING","Atendimento em encerramento. Preserve a chave e confira o resultado ao retornar.");return;
    }
    await next(context);
});
if (!app.Environment.IsDevelopment())
{
    app.UseWhen(context => !HttpProblems.WantsJson(context),
        pipeline => pipeline.UseExceptionHandler("/Error", createScopeForErrors: true));
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseStatusCodePages(async status =>
{
    if (HttpProblems.WantsJson(status.HttpContext))
        await HttpProblems.WriteAsync(status.HttpContext, status.HttpContext.Response.StatusCode);
});
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.MapRazorPages();
ProductionIntegrationApi.Map(app);
app.MapGet("/api/v1/operacoes/status",OperationStatusEndpoint.Read).RequireAuthorization();
app.MapGet("/api/v1/selections/{kind}",LookupEndpoint.Read).RequireAuthorization();
async Task<IResult> ReadScope(Guid empresaId, Guid estabelecimentoId, HttpContext context, AccessService access, CancellationToken cancellationToken)
    {
        try { await access.RequireAsync(context.User, empresaId, estabelecimentoId, "cadastros.consultar", cancellationToken); }
        catch (AccessDeniedException) { return Results.Forbid(); }
        return Results.Ok(new { empresaId, estabelecimentoId });
    }
app.MapGet("/api/acesso/empresas/{empresaId:guid}/estabelecimentos/{estabelecimentoId:guid}", ReadScope).RequireAuthorization();
app.MapGet("/api/v1/acesso/empresas/{empresaId:guid}/estabelecimentos/{estabelecimentoId:guid}", ReadScope).RequireAuthorization();
app.MapGet("/api/v1/openapi.json", () => Results.File(Path.Combine(app.Environment.WebRootPath, "contracts", "ofir-internal-v1.openapi.json"), "application/json")).RequireAuthorization();
app.MapGet("/health/live", () => Results.Ok(new { status = "alive" }));
app.MapGet("/health/ready", async (DatabaseProbe probe, CancellationToken cancellationToken) =>
{
    try { return !availability.IsDraining&&await probe.IsReadyAsync(cancellationToken) ? Results.Ok() : Results.StatusCode(503); }
    catch (NpgsqlException) { return Results.StatusCode(503); }
    catch (TimeoutException) { return Results.StatusCode(503); }
});
OperationalEndpoints.Map(app,operationsSettings,availability,operationalMetrics,app.Services.GetRequiredService<CircuitMetrics>());
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
await app.RunAsync();
