namespace Plumgen.GameFiles.Tests;

public class AppFoldersTests
{
    [Fact]
    public void New_workspaces_use_short_folder_names()
    {
        var folders = new AppFolders("/plumgen");

        Assert.Equal("Imports", Path.GetFileName(folders.BiomesToImport));
        Assert.Equal("Exports", Path.GetFileName(folders.ExportedMods));
        Assert.Equal("Presets", Path.GetFileName(folders.Presets));
        Assert.Equal("Templates", Path.GetFileName(folders.BiomeTemplates));
        Assert.Equal("plumgen.log", Path.GetFileName(folders.LogFile));
    }

    [Fact]
    public void Creates_missing_folders_and_keeps_existing_ones()
    {
        using var temporary = new TemporaryFolder();
        var folders = new AppFolders(temporary.Path);
        Directory.CreateDirectory(folders.Presets);
        File.WriteAllText(Path.Combine(folders.Presets, "my preset.json"), "{}");

        folders.CreateMissingFolders();

        Assert.True(Directory.Exists(folders.BiomesToImport));
        Assert.True(Directory.Exists(folders.ExportedMods));
        Assert.True(File.Exists(Path.Combine(folders.Presets, "my preset.json")));
    }

    [Fact]
    public void A_portable_workspace_is_separate_from_the_defaults_and_legacy_folders_stay_accessible()
    {
        using var root = new TemporaryFolder();
        File.WriteAllText(root.File("portable.txt"), "");
        AppFolders folders = AppFolders.ForCurrentUser(root.Path);
        Assert.Equal(root.File("Workspace"), folders.UserFiles);
        string legacy = Path.Combine(folders.UserFiles, "_Presets");
        Directory.CreateDirectory(legacy);
        folders.CreateMissingFolders();
        Assert.Equal(legacy, folders.Presets);
        Assert.Equal(Path.Combine(folders.UserFiles, "Imports"), folders.BiomesToImport);
    }

    [Fact]
    public void Packaged_app_keeps_portable_projects_beside_the_executable_and_reads_content_from_App()
    {
        using var root = new TemporaryFolder();
        string program = Directory.CreateDirectory(root.File("App")).FullName;
        File.WriteAllText(root.File("portable.txt"), "");

        AppFolders folders = AppFolders.ForCurrentUser(program, root.File("PLUMGEN.exe"));

        Assert.Equal(program, folders.Program);
        Assert.Equal(Path.Combine(root.Path, "Workspace", "Imports"), folders.BiomesToImport);
        Assert.Equal(root.File("Workspace"), folders.UserFiles);
        Assert.Equal(Path.Combine(root.Path, "Workspace", "AppData"), folders.AppData);
        Assert.False(Directory.Exists(Path.Combine(program, "Workspace")));
    }

    // separate installation, workspace and application data directories.
    private sealed class Installed : IDisposable
    {
        private readonly TemporaryFolder _temporary = new();

        public Installed()
        {
            Folders = new AppFolders(Path.Combine(_temporary.Path, "Documents"), Path.Combine(_temporary.Path, "Data"), Path.Combine(_temporary.Path, "Program"));
        }

        public AppFolders Folders { get; }

        public string Shipped(params string[] parts)
        {
            string path = Path.Combine([Folders.Program, .. parts]);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "shipped");
            return path;
        }

        public void Dispose() => _temporary.Dispose();
    }

    [Fact]
    public void Installed_the_users_files_and_PLUMGENs_data_are_apart_from_the_program()
    {
        var folders = AppFolders.Installed("/program");

        // workspace paths must remain absolute even if the documents directory is unavailable.
        Assert.True(Path.IsPathRooted(folders.Presets));
        Assert.EndsWith(Path.Combine("PLUMGEN", "Presets"), folders.Presets, StringComparison.Ordinal);
        Assert.EndsWith(Path.Combine("PLUMGEN Data", "user_settings.json"), folders.SettingsFile, StringComparison.Ordinal);
        Assert.DoesNotContain(Directory.GetCurrentDirectory(), folders.Presets, StringComparison.Ordinal);
        Assert.Equal(Path.GetFullPath("/program"), folders.Program);
    }

    [Fact]
    public void Shipped_presets_and_templates_are_copied_once()
    {
        using var installed = new Installed();
        installed.Shipped("Content", "_Presets", "Lush.json");
        installed.Shipped("Content", "_Biome Templates", "Vanilla.csv");
        AppFolders folders = installed.Folders;

        Assert.Equal(2, folders.CopyShippedFiles());
        Assert.True(File.Exists(Path.Combine(folders.Presets, "Lush.json")));
        Assert.True(File.Exists(Path.Combine(folders.BiomeTemplates, "Vanilla.csv")));

        // preserve deletions and local edits while installing newly bundled files.
        File.Delete(Path.Combine(folders.Presets, "Lush.json"));
        File.WriteAllText(Path.Combine(folders.BiomeTemplates, "Vanilla.csv"), "mine");
        installed.Shipped("Content", "_Presets", "Toxic.json");

        Assert.Equal(1, folders.CopyShippedFiles());
        Assert.False(File.Exists(Path.Combine(folders.Presets, "Lush.json")));
        Assert.True(File.Exists(Path.Combine(folders.Presets, "Toxic.json")));
        Assert.Equal("mine", File.ReadAllText(Path.Combine(folders.BiomeTemplates, "Vanilla.csv")));
    }

    [Fact]
    public void In_one_folder_nothing_is_copied()
    {
        using var temporary = new TemporaryFolder();
        Directory.CreateDirectory(Path.Combine(temporary.Path, "_Presets"));
        File.WriteAllText(Path.Combine(temporary.Path, "_Presets", "Lush.json"), "{}");

        Assert.Equal(0, new AppFolders(temporary.Path).CopyShippedFiles());
    }

    [Fact]
    public void Only_game_files_extracted_from_the_players_game_are_used()
    {
        // even if a program folder had game files in it: plumgen never ships them, and never reads them from there
        using var installed = new Installed();
        AppFolders folders = installed.Folders;
        installed.Shipped("_Extracted Vanilla Game Files", "MXMLs", "x.MXML");

        Assert.Equal(folders.ExtractedMxmls, folders.VanillaMxmls);
        Assert.StartsWith(folders.AppData, folders.VanillaMxmls, StringComparison.Ordinal);
    }

    [Fact]
    public void Only_a_downloaded_MBINCompiler_is_used()
    {
        // even if a program folder had one in it: plumgen never ships mbincompiler, it downloads the latest
        using var installed = new Installed();
        AppFolders folders = installed.Folders;
        installed.Shipped("Tools", "MBINCompiler_v7.04.1.exe");

        Assert.Equal(Path.Combine(folders.AppData, "Tools", "libMBIN_v7.04.1.dll"), folders.CompilerLibrary("v7.04.1"));
    }
}
