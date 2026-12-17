using System.Reflection;
using Plumgen.App.Shell;
using Plumgen.Core.Biomes;
using Plumgen.GameFiles;

namespace Plumgen.App.Tests;

/// <summary>
/// enforce the dependency direction from the app to game files to core. neither library may reference ui code.
/// </summary>
public class ArchitectureTests
{
    private static string[] ReferencedAssemblies(Type typeInAssembly) =>
        typeInAssembly.Assembly.GetReferencedAssemblies().Select(name => name.Name ?? "").ToArray();

    [Fact]
    public void Core_uses_no_other_PLUMGEN_project_and_no_UI()
    {
        string[] references = ReferencedAssemblies(typeof(PropCategory));

        Assert.DoesNotContain(references, name => name.StartsWith("Plumgen.", StringComparison.Ordinal));
        Assert.DoesNotContain(references, name => name.StartsWith("Avalonia", StringComparison.Ordinal));
    }

    [Fact]
    public void GameFiles_uses_no_UI()
    {
        string[] references = ReferencedAssemblies(typeof(AppFolders));

        Assert.DoesNotContain("Plumgen.App", references);
        Assert.DoesNotContain(references, name => name.StartsWith("Avalonia", StringComparison.Ordinal));
    }

    [Fact]
    public void The_app_assembly_is_the_one_with_the_window()
    {
        // keeps this test honest: the three types above really are in three different assemblies
        Assembly[] assemblies = [typeof(PropCategory).Assembly, typeof(AppFolders).Assembly, typeof(MainWindow).Assembly];

        Assert.Equal(3, assemblies.Distinct().Count());
    }
}
