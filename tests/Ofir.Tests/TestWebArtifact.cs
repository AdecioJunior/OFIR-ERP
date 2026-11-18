namespace Ofir.Tests;
internal static class TestWebArtifact
{
    internal static string Resolve(string root)
    {
        if(Environment.GetEnvironmentVariable("OFIR_TEST_WEB_DIRECTORY") is not {Length:>0} configured)return Path.Combine(root,"src","Ofir.Web");
        var path=Path.GetFullPath(configured);var relative=Path.GetRelativePath(root,path);
        if(Path.IsPathRooted(relative)||relative.StartsWith("..",StringComparison.Ordinal)||!File.Exists(Path.Combine(path,"Ofir.Web.dll"))||!File.Exists(Path.Combine(path,"..","candidate.json")))throw new InvalidOperationException("Artefato de teste inválido ou fora do workspace.");
        return path;
    }
    internal static string AssemblyPath(string directory)=>File.Exists(Path.Combine(directory,"Ofir.Web.dll"))?Path.Combine(directory,"Ofir.Web.dll"):Path.Combine(directory,"bin","Release","net10.0","Ofir.Web.dll");
}
