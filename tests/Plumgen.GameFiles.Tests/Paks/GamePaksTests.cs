using Plumgen.GameFiles.MbinCompiler;
using Plumgen.GameFiles.Paks;

namespace Plumgen.GameFiles.Tests.Paks;

public class GamePaksTests
{
    // a pcbanks folder with the test paks and one broken pak
    private static string MakePcbanks(TemporaryFolder folder)
    {
        string pcbanks = Path.Combine(folder.Path, "PCBANKS");
        Directory.CreateDirectory(pcbanks);
        foreach (string pak in new[] { "models.pak", "metadata.pak", "plain.pak" })
        {
            File.Copy(TestData.PathOf("Paks", pak), Path.Combine(pcbanks, pak));
        }
        File.WriteAllText(Path.Combine(pcbanks, "broken.pak"), "not a pak");
        File.WriteAllText(Path.Combine(pcbanks, "notes.txt"), "not a pak either, and not read");
        return pcbanks;
    }

    [Fact]
    public void Lists_every_paks_files_and_skips_a_broken_one()
    {
        using var folder = new TemporaryFolder();

        GamePaks paks = GamePaks.Read(MakePcbanks(folder));

        Assert.True(paks.Has("models/common/robots/walker.scene.mbin"));
        Assert.True(paks.Has("metadata/simulation/solarsystem/biomes/barren/barrenbiome.mbin")); // stored as ".../biomes/..."
        Assert.True(paks.Has("a/b/c.mbin"));
        Assert.Equal(8 + 2602 + 3, paks.PakPaths.Count);
        Assert.Single(paks.Skipped, skipped => skipped.StartsWith("broken.pak", StringComparison.Ordinal));
    }

    [Fact]
    public void Extracts_files_from_whichever_pak_has_them()
    {
        using var folder = new TemporaryFolder();
        GamePaks paks = GamePaks.Read(MakePcbanks(folder));
        string output = Path.Combine(folder.Path, "out");

        int extracted = paks.Extract(["models/common/robots/walker.scene.mbin", "a/d.txt", "not/there.mbin"], output);

        Assert.Equal(2, extracted);
        Assert.Equal(0x20000 - 0x200, new FileInfo(Path.Combine(output, "models/common/robots/walker.scene.mbin")).Length);
        Assert.Equal(0, new FileInfo(Path.Combine(output, "a/d.txt")).Length);
    }

    [Fact]
    public async Task Updating_the_vanilla_files_extracts_decompiles_and_replaces_them()
    {
        using var folder = new TemporaryFolder();
        GamePaks paks = GamePaks.Read(MakePcbanks(folder));
        var folders = new AppFolders(Path.Combine(folder.Path, "app"));
        string oldMxml = Path.Combine(folders.VanillaMxmls, "models/old/gone.scene.MXML");
        string readMe = Path.Combine(folders.VanillaMxmls, "readme.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(oldMxml)!);
        File.WriteAllText(oldMxml, "old");
        File.WriteAllText(readMe, "kept");
        string previous = Directory.CreateDirectory(Path.Combine(folders.ExtractedVanilla, "_new")).FullName;
        string note = Path.Combine(previous, "notes.txt");
        File.WriteAllText(note, "keep");

        VanillaUpdateResult result = await VanillaGameFiles.UpdateAsync(paks, new FakeMbinCompiler(), folders, cancellation: TestContext.Current.CancellationToken);

        // check the full biome folder and all scenes selected by the export patterns.
        Assert.Equal(2601 + 6, result.Extracted);
        Assert.Equal(2601 + 5, result.Decompiled);
        Assert.True(result.Replaced);
        Assert.Empty(result.Problems);
        Assert.True(File.Exists(Path.Combine(folders.VanillaMxmls, "models/common/robots/walker.scene.MXML")));
        Assert.True(File.Exists(Path.Combine(folders.VanillaMxmls, "metadata/simulation/solarsystem/BIOMES/barren/barrenbiome.MXML")));
        Assert.True(File.Exists(Path.Combine(folders.VanillaMbins, "models/common/robots/walker.scene.mbin")));
        Assert.False(File.Exists(oldMxml));
        Assert.True(File.Exists(readMe));
        Assert.Equal("keep", File.ReadAllText(note));
        Assert.Empty(Directory.EnumerateDirectories(folders.ExtractedVanilla, "_new_*"));
    }

    [Fact]
    public async Task When_nothing_decompiles_the_old_files_are_kept()
    {
        using var folder = new TemporaryFolder();
        GamePaks paks = GamePaks.Read(MakePcbanks(folder));
        var folders = new AppFolders(Path.Combine(folder.Path, "app"));
        string oldMxml = Path.Combine(folders.VanillaMxmls, "models/old/kept.scene.MXML");
        Directory.CreateDirectory(Path.GetDirectoryName(oldMxml)!);
        File.WriteAllText(oldMxml, "old");

        VanillaUpdateResult result = await VanillaGameFiles.UpdateAsync(paks, new FakeMbinCompiler(works: false), folders, cancellation: TestContext.Current.CancellationToken);

        Assert.False(result.Replaced);
        Assert.Contains(result.Problems, problem => problem.Contains("kept", StringComparison.Ordinal));
        Assert.True(File.Exists(oldMxml));
        Assert.Empty(Directory.EnumerateDirectories(folders.ExtractedVanilla, "_new_*"));
    }

    /// <summary>stands in for mbincompiler: "decompiles" each .mbin into an .mxml next to it.</summary>
    private sealed class FakeMbinCompiler(bool works = true) : IMbinCompiler
    {
        public string LogFile => "fake.log";

        public Task<DotNetCheck> CheckDotNetAsync(CancellationToken cancellation = default) => Task.FromResult(DotNetCheck.Fine);

        public Task<int> ConvertAsync(IReadOnlyList<string> folders, IProgress<WorkProgress>? progress = null, CancellationToken cancellation = default)
        {
            if (!works)
            {
                return Task.FromResult(1);
            }
            foreach (string mbin in folders.SelectMany(f => Directory.EnumerateFiles(f, "*.mbin", SearchOption.AllDirectories)).ToList())
            {
                File.WriteAllText(mbin[..^".mbin".Length] + ".MXML", "<Data/>");
            }
            return Task.FromResult(0);
        }
    }
}
