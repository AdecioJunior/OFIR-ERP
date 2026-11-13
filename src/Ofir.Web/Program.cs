using MudBlazor.Services;
using Npgsql;
using Ofir.Infrastructure;
using Ofir.Web.Components;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Ofir")
    ?? throw new InvalidOperationException("Configure ConnectionStrings__Ofir antes de iniciar o host.");
builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
builder.Services.AddSingleton<DatabaseProbe>();
builder.Services.AddMudServices();
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseAntiforgery();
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
