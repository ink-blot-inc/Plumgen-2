using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.Core.Planets;
using Plumgen.GameFiles.Export;
using Plumgen.GameFiles.GameData;
using Plumgen.GameFiles.MbinCompiler;

namespace Plumgen.GameFiles.Tests.Export;

/// <summary>
/// verifies that all export stages run in order and place the compiled files in the expected installation folders.
/// </summary>
public sealed class ModExportTests : IDisposable
{
    private readonly TemporaryFolder _workspace = new();
    private readonly AppFolders _folders;

    public ModExportTests()
    {
        _folders = new AppFolders(_workspace.Path);
        // build a minimal spawner input for every tile type. full snapshots additionally include models.
        if (RepoFiles.HasGameFiles)
        {
            _folders = new AppFolders(RepoFiles.SnapshotRoot);
            return;
        }
        foreach (string file in ModExport.RequiredVanillaFiles)
        {
            string target = Path.Combine(_folders.VanillaMxmls, file);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(Path.Combine(RepoFiles.Vanilla, file), target);
        }
        foreach (SubBiome subBiome in VanillaSpawner.Load().SubBiomes)
        {
            string target = Path.Combine(_folders.VanillaMxmls, SpawnerExport.FileOf(subBiome));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllText(target, "<Data><Property name=\"ExternalObjectLists\" /></Data>");
        }
    }

    public void Dispose() => _workspace.Dispose();

    private static readonly ModExportOptions Options = new("Planets_ by Me", "Spawner_ by Me", UpdatedModels: true, CustomHqTrees: false);

    private static Project MakeProject()
    {
        var project = new Project { Spawner = VanillaSpawner.Load() };
        var biome = new Biome("Biomes/My Mod/Biome 1");
        biome.Landmarks.Add(new Prop { ModelPath = "MODELS/PLANETS/BIOMES/COMMON/BUILDINGS/BUILDING.SCENE.MBIN", Placement = "FLORACLUMP", MaxScale = 2 });
        project.Biomes.Add(biome);
        SpawnerEdits.AddAll(project.Spawner, project.Biomes);
        return project;
    }

    [Fact]
    public async Task Exports_compiles_and_organizes_both_mods()
    {
        RepoFiles.RequireGameFiles();
        using var folder = new TemporaryFolder();
        var folders = new ExportedModFolders(folder.Path, new DateTime(2026, 10, 27, 23, 15, 0), Options);
        var steps = new List<string>();

        ModExportResult result = await new ModExport(_folders, new CompilingMbinCompiler(), new PythonRandom(1))
            .RunAsync(MakeProject(), Options, folders, new Dictionary<SubBiome, string>(), pcbanksFolder: null,
                new SynchronousProgress(p => { if (!steps.Contains(p.Step)) { steps.Add(p.Step); } }), TestContext.Current.CancellationToken);

        Assert.True(result.Compiled);
        Assert.Empty(result.Problems);
        Assert.Equal(Path.Combine(folder.Path, "New Mod 2026-10-27 231500"), folders.Root);
        Assert.Equal(["Step 1/6: Copying & updating model scenes", "Step 2/6: Making space station parts solid", "Step 3/6: Writing sub-biome tile types",
            "Step 4/6: Writing biome object files", "Step 5/6: Writing biomefilenames", "Step 6/6: Compiling & organizing exported mod files"], steps);

        // only compiled biomes and models belong in the installation folder.
        string biome = "metadata/simulation/solarsystem/BIOMES/MY_MOD/BIOME_1";
        Assert.True(File.Exists(Path.Combine(folders.ModBiomes, biome + ".MBIN")));
        Assert.All(Directory.EnumerateFiles(folders.ModBiomes, "*", SearchOption.AllDirectories),
            file => Assert.EndsWith(".MBIN", file, StringComparison.OrdinalIgnoreCase));
        Assert.False(File.Exists(Path.Combine(folders.MxmlBiomes, biome + ".MBIN")));
        Assert.True(File.Exists(Path.Combine(folders.ModBiomes, "models/common/robots/walker.scene.MBIN")));
        Assert.True(File.Exists(Path.Combine(folders.ModBiomes, "models/space/spacestation/modularparts/accs/podtower_acc.scene.MBIN")));
        // the spawner mod: as .exml, not compiled
        string[] spawner = Directory.EnumerateFiles(folders.ModSpawner, "*", SearchOption.AllDirectories).ToArray();
        Assert.Equal(1 + 103, spawner.Length);
        Assert.All(spawner, file => Assert.EndsWith(".EXML", file, StringComparison.Ordinal));
        Assert.True(File.Exists(Path.Combine(folders.ModSpawner, "metadata/simulation/solarsystem/BIOMES/biomefilenames.EXML")));
        Assert.Contains("BIOME_1.MBIN", File.ReadAllText(Path.Combine(folders.ModSpawner, "metadata/simulation/solarsystem/BIOMES/lush/lushbiome.EXML")), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Editable_files_stay_in_source_files_for_separate_and_combined_mods(bool combined)
    {
        using var folder = new TemporaryFolder();
        var options = Options with { UpdatedModels = false, SpawnerName = combined ? Options.BiomesName : Options.SpawnerName };
        var folders = new ExportedModFolders(folder.Path, DateTime.Now, options);

        var result = await new ModExport(_folders, new CompilingMbinCompiler(), new PythonRandom(1))
            .RunAsync(MakeProject(), options, folders, new Dictionary<SubBiome, string>(), null, cancellation: TestContext.Current.CancellationToken);

        Assert.True(result.Compiled);
        string biome = BiomeObjectsExport.FileOf("Biomes/My Mod/Biome 1");
        string creditsFile = Assert.Single(Directory.GetFiles(folders.Root, "Credits.txt", SearchOption.AllDirectories));
        Assert.Equal(Path.Combine(folders.Root, "Credits.txt"), creditsFile);
        string credits = File.ReadAllText(creditsFile);
        Assert.Contains($"made with PLUMGEN {AppInfo.Version}", credits, StringComparison.Ordinal);
        Assert.Contains("PLUMGEN by ink-blot-inc", credits, StringComparison.Ordinal);
        Assert.Contains("MBINCompiler by monkeyman192", credits, StringComparison.Ordinal);
        Assert.Contains("https://www.nexusmods.com/nomanssky/mods/4901", credits, StringComparison.Ordinal);
        Assert.Contains("https://github.com/ink-blot-inc/Plumgen-2", credits, StringComparison.Ordinal);
        Assert.Contains("mod folder or .pak file", credits, StringComparison.Ordinal);
        Assert.Contains("Import BIOMES folder", credits, StringComparison.Ordinal);
        Assert.DoesNotContain("permission", credits, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("HGPAKtool", credits, StringComparison.Ordinal);
        Assert.DoesNotContain(folder.Path, credits, StringComparison.OrdinalIgnoreCase);
        string spawner = SpawnerExport.BiomeFileNamesFile;
        Assert.True(File.Exists(Path.Combine(folders.MxmlBiomes, biome)));
        Assert.True(File.Exists(Path.Combine(folders.MxmlSpawner, spawner)));
        Assert.True(File.Exists(Path.Combine(folders.ModBiomes, Path.ChangeExtension(biome, ".MBIN"))));
        Assert.True(File.Exists(Path.Combine(folders.ModSpawner, Path.ChangeExtension(spawner, ".EXML"))));
        Assert.DoesNotContain(Directory.EnumerateFiles(folders.Mods, "*", SearchOption.AllDirectories),
            file => file.EndsWith(".MXML", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("Biomes/../../../../../outside")]
    [InlineData("../../../../../../outside")]
    public async Task A_biome_name_cant_make_the_export_write_outside_the_mod(string name)
    {
        // a name from a shared preset is cleaned when it's loaded; this is the export's own guard behind that
        using var folder = new TemporaryFolder();
        var project = new Project { Spawner = VanillaSpawner.Load() };
        var biome = new Biome(name);
        biome.Landmarks.Add(new Prop { ModelPath = "MODELS/PLANETS/BIOMES/COMMON/BUILDINGS/BUILDING.SCENE.MBIN", Placement = "FLORACLUMP" });
        project.Biomes.Add(biome);
        SpawnerEdits.AddAll(project.Spawner, project.Biomes);
        ModExportOptions options = Options with { UpdatedModels = false };
        var folders = new ExportedModFolders(Path.Combine(folder.Path, "exports"), DateTime.Now, options);

        InvalidDataException error = await Assert.ThrowsAsync<InvalidDataException>(() => new ModExport(_folders, null, new PythonRandom(1))
            .RunAsync(project, options, folders, new Dictionary<SubBiome, string>(), null, cancellation: TestContext.Current.CancellationToken));

        Assert.Contains("outside the mod's folder", error.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.EnumerateFiles(folder.Path, "OUTSIDE*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Of_biomes_with_the_same_name_the_last_ones_file_is_kept()
    {
        // concurrent writes must preserve the last biome for a repeated output path.
        using var folder = new TemporaryFolder();
        var project = new Project { Spawner = VanillaSpawner.Load() };
        for (int i = 0; i < 40; i++)
        {
            var biome = new Biome("Biomes/My Mod/Same");
            for (int j = 0; j < 20; j++)
            {
                biome.Landmarks.Add(new Prop { ModelPath = "MODELS/PLANETS/BIOMES/COMMON/BUILDINGS/BUILDING.SCENE.MBIN", Placement = "FLORACLUMP", MaxScale = i == 39 ? 7.5 : 1 });
            }
            project.Biomes.Add(biome);
        }
        SpawnerEdits.AddAll(project.Spawner, project.Biomes);
        ModExportOptions options = Options with { UpdatedModels = false };
        var folders = new ExportedModFolders(folder.Path, DateTime.Now, options);

        await new ModExport(_folders, null, new PythonRandom(1))
            .RunAsync(project, options, folders, new Dictionary<SubBiome, string>(), null, cancellation: TestContext.Current.CancellationToken);

        string written = File.ReadAllText(Path.Combine(folders.MxmlBiomes, BiomeObjectsExport.FileOf("Biomes/My Mod/Same")));
        Assert.Contains("name=\"MaxScale\" value=\"7.5\"", written, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"MaxScale\" value=\"1\"", written, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_MBINCompiler_the_files_are_written_but_not_compiled()
    {
        using var folder = new TemporaryFolder();
        var folders = new ExportedModFolders(folder.Path, DateTime.Now, Options with { UpdatedModels = false });

        ModExportResult result = await new ModExport(_folders, null, new PythonRandom(1))
            .RunAsync(MakeProject(), Options with { UpdatedModels = false }, folders, new Dictionary<SubBiome, string>(), null, cancellation: TestContext.Current.CancellationToken);

        Assert.False(result.Compiled);
        Assert.Contains(result.Problems, problem => problem.StartsWith("MBINCompiler wasn't found", StringComparison.Ordinal));
        Assert.True(File.Exists(Path.Combine(folders.MxmlSpawner, SpawnerExport.BiomeFileNamesFile)));
        Assert.False(Directory.Exists(folders.Mods));
        Assert.True(File.Exists(Path.Combine(folders.Root, "Credits.txt")));
    }

    [Fact]
    public async Task A_custom_sub_biome_is_made_from_its_file_or_reported()
    {
        using var folder = new TemporaryFolder();
        Project project = MakeProject();
        var mine = new SubBiome(@"_BIOMES Xmls Folder Goes Here\BIOMES\MyMod\mybiome.MXML");
        mine.TileTypes.Add(new TileTypeRow("Base", 1) { ObjectFiles = { SpawnerReferences.PathOf("Biomes/My Mod/Biome 1") } });
        var missing = new SubBiome(@"_BIOMES Xmls Folder Goes Here\BIOMES\MyMod\gone.MXML");
        project.Spawner.SubBiomes.AddRange([mine, missing]);
        string source = Path.Combine(RepoFiles.Vanilla, "metadata", "simulation", "solarsystem", "BIOMES", "lush", "lushbiome.MXML");
        var folders = new ExportedModFolders(folder.Path, DateTime.Now, Options with { UpdatedModels = false });

        ModExportResult result = await new ModExport(_folders, new CompilingMbinCompiler(), new PythonRandom(1))
            .RunAsync(project, Options with { UpdatedModels = false }, folders, new Dictionary<SubBiome, string> { [mine] = source }, null, cancellation: TestContext.Current.CancellationToken);

        Assert.True(File.Exists(Path.Combine(folders.ModSpawner, "metadata/simulation/solarsystem/BIOMES/MyMod/mybiome.EXML")));
        Assert.Equal("Custom sub-biome file not exported (no file to start from): Biomes / Mymod / Gone", Assert.Single(result.Problems));
    }

    [Fact]
    public async Task Custom_HQ_trees_need_the_games_files()
    {
        using var folder = new TemporaryFolder();
        var options = Options with { UpdatedModels = false, CustomHqTrees = true };
        var folders = new ExportedModFolders(folder.Path, DateTime.Now, options);

        ModExportResult result = await new ModExport(_folders, new CompilingMbinCompiler(), new PythonRandom(1))
            .RunAsync(MakeProject(), options, folders, new Dictionary<SubBiome, string>(), pcbanksFolder: Path.Combine(folder.Path, "none"), cancellation: TestContext.Current.CancellationToken);

        Assert.True(result.Compiled);
        Assert.StartsWith("Custom HQ trees not made", Assert.Single(result.Problems), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Custom_HQ_trees_are_made_from_the_paks_and_compiled_with_the_mod()
    {
        using var folder = new TemporaryFolder();
        string pcbanks = Path.Combine(folder.Path, "PCBANKS");
        Directory.CreateDirectory(pcbanks);
        File.Copy(TestData.PathOf("HqTrees", "hqtrees.pak"), Path.Combine(pcbanks, "hqtrees.pak"));
        var options = Options with { UpdatedModels = false, CustomHqTrees = true };
        var folders = new ExportedModFolders(Path.Combine(folder.Path, "out"), DateTime.Now, options);

        ModExportResult result = await new ModExport(_folders, new CompilingMbinCompiler(), new PythonRandom(1))
            .RunAsync(MakeProject(), options, folders, new Dictionary<SubBiome, string>(), pcbanks, cancellation: TestContext.Current.CancellationToken);

        Assert.True(File.Exists(Path.Combine(folders.ModBiomes, "CUSTOMMODELS/TREES_PRISM/models/planets/biomes/hqlush/hqtrees/hqtreeref.scene.MBIN")));
        Assert.True(File.Exists(Path.Combine(folders.Root, "HQ trees report.txt")));
        string credits = File.ReadAllText(Path.Combine(folders.Root, "Credits.txt"));
        Assert.Contains("HGPAKtool by monkeyman192", credits, StringComparison.Ordinal);
        Assert.Contains("Donation Points are allowed", credits, StringComparison.Ordinal);
        Assert.Contains("Forks and parallel versions", credits, StringComparison.Ordinal);
        Assert.Contains("README", credits, StringComparison.Ordinal);
        Assert.EndsWith(ExportCredits.ForMod(false), credits, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(folders.Root, "_HQ trees temp")));
        Assert.All(result.Problems, problem => Assert.StartsWith("Custom HQ trees: ", problem, StringComparison.Ordinal)); // the test files' own warnings
    }

    /// <summary>simulate both conversions. test archives contain xml with an mbin extension.</summary>
    private sealed class CompilingMbinCompiler : IMbinCompiler
    {
        public string LogFile => "fake.log";

        public Task<DotNetCheck> CheckDotNetAsync(CancellationToken cancellation = default) => Task.FromResult(DotNetCheck.Fine);

        public Task<int> ConvertAsync(IReadOnlyList<string> folders, IProgress<WorkProgress>? progress = null, CancellationToken cancellation = default)
        {
            foreach (string file in folders.SelectMany(f => Directory.EnumerateFiles(f, "*", SearchOption.AllDirectories)).ToList())
            {
                if (file.EndsWith(".mbin", StringComparison.Ordinal))
                {
                    File.Move(file, file[..^".mbin".Length] + ".MXML");
                }
                else if (file.EndsWith(".MXML", StringComparison.Ordinal))
                {
                    File.WriteAllText(file[..^".MXML".Length] + ".MBIN", "compiled");
                }
            }
            return Task.FromResult(0);
        }
    }

    // progress<t> reports later, on another thread; this one reports right away
    private sealed class SynchronousProgress(Action<ExportProgress> report) : IProgress<ExportProgress>
    {
        public void Report(ExportProgress value) => report(value);
    }
}
