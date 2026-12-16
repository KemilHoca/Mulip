using System.Xml.Linq;

namespace Mulip.UnitTests;

public sealed class LayerDependencyTests
{
    [Theory]
    [InlineData("Mulip.Core", new string[0])]
    [InlineData("Mulip.Application", new[] { "Mulip.Core" })]
    [InlineData("Mulip.Infrastructure", new[] { "Mulip.Application" })]
    [InlineData("Mulip.Platform", new[] { "Mulip.Application" })]
    [InlineData("Mulip.Desktop", new[] { "Mulip.Application", "Mulip.Infrastructure", "Mulip.Platform" })]
    public void Project_references_only_allowed_layers(string project, string[] allowed)
    {
        var references = LoadProject(project).Descendants("ProjectReference")
            .Select(reference => Path.GetFileNameWithoutExtension(reference.Attribute("Include")!.Value.Replace('\\', '/')))
            .Order();

        Assert.Equal(allowed.Order(), references);
    }

    [Theory]
    [InlineData("Mulip.Core")]
    [InlineData("Mulip.Application")]
    public void Inner_layers_have_no_package_dependencies(string project) =>
        Assert.Empty(LoadProject(project).Descendants("PackageReference"));

    [Fact]
    public void Desktop_uses_infrastructure_only_at_startup()
    {
        var desktop = Path.Combine(RepositoryRoot.Path, "src", "Mulip.Desktop");
        var users = Directory.EnumerateFiles(desktop, "*.*", SearchOption.AllDirectories)
            .Where(file => Path.GetExtension(file) is ".cs" or ".axaml")
            .Select(file => Path.GetRelativePath(desktop, file).Replace('\\', '/'))
            .Where(file => !file.StartsWith("obj/") && !file.StartsWith("bin/"))
            .Where(file => File.ReadAllText(Path.Combine(desktop, file)).Contains("Mulip.Infrastructure"))
            .Order(StringComparer.Ordinal);

        Assert.Equal(["Composition/ServiceRegistration.cs", "Program.cs"], users);
    }

    private static XDocument LoadProject(string name) =>
        XDocument.Load(Path.Combine(RepositoryRoot.Path, "src", name, $"{name}.csproj"));
}
