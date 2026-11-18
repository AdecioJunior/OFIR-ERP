using System.Diagnostics;
using System.Text.Json;

namespace Ofir.Tests;

public sealed class StartupConfigurationTests
{
    [Theory]
    [InlineData("")]
    [InlineData("OfirInvalidAuditOption=Synthetic-secret-never-log")]
    [InlineData("Host=localhost;Database=test;Username=test;Password=Synthetic-secret-never-log;Include Error Detail=true")]
    public async Task InvalidConfigurationExitsBeforeServingAndDoesNotExposeCredentials(string connection)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while(root is not null && !File.Exists(Path.Combine(root.FullName,"Ofir.sln"))) root=root.Parent;
        Assert.NotNull(root);
        var web = Path.Combine(root.FullName,"src","Ofir.Web");
        var start = new ProcessStartInfo("dotnet") { WorkingDirectory=web, UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true, RedirectStandardError=true };
        start.ArgumentList.Add(Path.Combine(web,"bin","Release","net10.0","Ofir.Web.dll"));
        start.Environment["ConnectionStrings__Ofir"] = connection;
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
        try { await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(20)); }
        finally { if(!process.HasExited) { process.Kill(entireProcessTree:true); await process.WaitForExitAsync(); } }
        var output = await stdout + await stderr;
        Assert.Equal(78,process.ExitCode);
        Assert.DoesNotContain("Synthetic-secret-never-log",output);
        Assert.DoesNotContain("Now listening",output);
        var lines = output.Split('\n',StringSplitOptions.RemoveEmptyEntries);
        Assert.NotEmpty(lines);
        foreach(var line in lines)
        {
            using var log = JsonDocument.Parse(line);
            Assert.Equal("ofir-web",log.RootElement.GetProperty("service").GetString());
        }
        Assert.Contains("OFIR_CONFIG_INVALID",output);
    }
}
