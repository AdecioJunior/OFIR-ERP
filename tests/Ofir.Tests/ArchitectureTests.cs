using System.Xml.Linq;

namespace Ofir.Tests;

public class ArchitectureTests
{
    [Fact]
    public void ProjectDependenciesRespectTheAllowedGraph()
    {
        var root = FindRoot();
        string[] modules = ["Producao", "Estoque", "Qualidade", "Compras", "Financeiro"];
        foreach (var module in modules)
        {
            var project = XDocument.Load(Path.Combine(root, "src", $"Ofir.{module}", $"Ofir.{module}.csproj"));
            if(module=="Compras") Assert.Equal(["../Ofir.Infrastructure/Ofir.Infrastructure.csproj","../Ofir.Estoque/Ofir.Estoque.csproj"],project.Descendants("ProjectReference").Select(r=>r.Attribute("Include")!.Value).ToArray());
            else if(module=="Estoque") Assert.Equal(["../Ofir.Infrastructure/Ofir.Infrastructure.csproj"],project.Descendants("ProjectReference").Select(r=>r.Attribute("Include")!.Value).ToArray());
            else if(module=="Producao") Assert.Equal(["../Ofir.Domain/Ofir.Domain.csproj","../Ofir.Infrastructure/Ofir.Infrastructure.csproj","../Ofir.Estoque/Ofir.Estoque.csproj"],project.Descendants("ProjectReference").Select(r=>r.Attribute("Include")!.Value).ToArray());
            else Assert.Empty(project.Descendants("ProjectReference"));
        }
        var infrastructure = XDocument.Load(Path.Combine(root, "src", "Ofir.Infrastructure", "Ofir.Infrastructure.csproj"));
        Assert.Empty(infrastructure.Descendants("ProjectReference"));
        var domain = XDocument.Load(Path.Combine(root,"src","Ofir.Domain","Ofir.Domain.csproj"));
        Assert.DoesNotContain(domain.Descendants(),e => e.Name.LocalName is "ProjectReference" or "PackageReference" or "FrameworkReference");
        var web = XDocument.Load(Path.Combine(root, "src", "Ofir.Web", "Ofir.Web.csproj"));
        Assert.DoesNotContain(web.Descendants("ProjectReference"), reference =>
            reference.Attribute("Include")!.Value.Contains("Migrations", StringComparison.OrdinalIgnoreCase));
    }

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Ofir.sln"))) directory = directory.Parent;
        return directory?.FullName ?? throw new InvalidOperationException("Raiz da solução não encontrada.");
    }
}
