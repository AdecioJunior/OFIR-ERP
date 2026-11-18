using MudBlazor.Services;
using Npgsql;
using Ofir.Infrastructure;
using Ofir.Web.Components;
using Microsoft.AspNetCore.Authentication.Cookies;
using Ofir.Estoque;
using Ofir.Producao;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);
if (builder.Configuration["DataProtection:KeysPath"] is { Length: >0 } keysPath)
    builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keysPath));
var connectionString = builder.Configuration.GetConnectionString("Ofir")
    ?? throw new InvalidOperationException("Configure ConnectionStrings__Ofir antes de iniciar o host.");
builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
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
builder.Services.AddSingleton<UserAdministrationService>();
builder.Services.AddSingleton<BranchAccessService>();
builder.Services.AddSingleton<ProductionStockService>();
builder.Services.AddSingleton<ProductionCatalogService>();
builder.Services.AddSingleton<ProductionOrderService>();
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
        if (context.Request.Path.StartsWithSegments("/api")) context.Response.StatusCode = 401;
        else context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; };
});
builder.Services.AddAuthorization();
builder.Services.AddMudServices();
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.MapRazorPages();
app.MapGet("/api/acesso/empresas/{empresaId:guid}/estabelecimentos/{estabelecimentoId:guid}",
    async (Guid empresaId, Guid estabelecimentoId, HttpContext context, AccessService access, CancellationToken cancellationToken) =>
    {
        try { await access.RequireAsync(context.User, empresaId, estabelecimentoId, "cadastros.consultar", cancellationToken); }
        catch (AccessDeniedException) { return Results.Forbid(); }
        return Results.Ok(new { empresaId, estabelecimentoId });
    }).RequireAuthorization();
app.MapGet("/health/live", () => Results.Ok(new { status = "alive" }));
app.MapGet("/health/ready", async (DatabaseProbe probe, CancellationToken cancellationToken) =>
{
    try { return await probe.IsReadyAsync(cancellationToken) ? Results.Ok() : Results.StatusCode(503); }
    catch (NpgsqlException) { return Results.StatusCode(503); }
    catch (TimeoutException) { return Results.StatusCode(503); }
});
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
