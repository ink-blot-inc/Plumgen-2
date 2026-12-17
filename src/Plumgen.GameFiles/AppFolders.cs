namespace Plumgen.GameFiles;

/// <summary>resolves installation, workspace and game data paths.</summary>
/// <remarks>
/// the application folder is replaceable. a <c>portable.txt</c> marker keeps the workspace alongside it.
/// existing folders take precedence so upgrades preserve projects and extracted files.
/// </remarks>
public sealed class AppFolders
{
    /// <summary>the name of the folder of plumgen's own data when installed.</summary>
    public const string AppDataFolderName = "PLUMGEN Data";

    // record installed presets and templates so updates respect local deletions.
    private const string CopiedListName = "copied shipped files.txt";

    /// <summary>everything in one folder (a portable copy, a development build, tests).</summary>
    public AppFolders(string root)
        : this(root, root, root)
    {
    }

    public AppFolders(string userFiles, string appData, string program)
    {
        UserFiles = Path.GetFullPath(userFiles);
        AppData = Path.GetFullPath(appData);
        Program = Path.GetFullPath(program);
    }

    public static AppFolders ForCurrentUser(string program, string? executablePath = null)
    {
        // shipped content lives beside plumgen.dll. the portable marker follows the launcher.
        string root = string.Equals(Path.GetFileName(executablePath), "PLUMGEN.exe", StringComparison.OrdinalIgnoreCase)
            ? Path.GetDirectoryName(executablePath) ?? program
            : program;
        if (File.Exists(Path.Combine(root, "portable.txt")))
        {
            string workspace = Path.Combine(root, "Workspace");
            return new AppFolders(workspace, Path.Combine(workspace, "AppData"), program);
        }
        return Installed(program);
    }

    public static AppFolders Installed(string program) => new(
        Path.Combine(KnownFolder(Environment.SpecialFolder.MyDocuments), "PLUMGEN"),
        Path.Combine(KnownFolder(Environment.SpecialFolder.LocalApplicationData), AppDataFolderName),
        program);

    private string WorkspaceFolder(string name, string previous)
    {
        string old = Path.Combine(UserFiles, previous);
        return Directory.Exists(old) ? old : Path.Combine(UserFiles, name);
    }

    // resolve a known folder or fall back to the user's home directory. an empty path would resolve to the working
    // directory.
    private static string KnownFolder(Environment.SpecialFolder folder)
    {
        string path = Environment.GetFolderPath(folder);
        if (path.Length == 0)
        {
            path = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }
        return path.Length > 0 ? path : AppContext.BaseDirectory;
    }

    /// <summary>the folders users work with (see the class notes).</summary>
    public string UserFiles { get; }

    /// <summary>plumgen's own data (see the class notes).</summary>
    public string AppData { get; }

    /// <summary>the program and the files shipped with it: only read.</summary>
    public string Program { get; }

    // the user's folders

    /// <summary>where users put a mod's biomes folder before 'import biomes folder...'.</summary>
    public string BiomesToImport => WorkspaceFolder("Imports", "_BIOMES Xmls Folder Goes Here");

    /// <summary>where 'export mod' writes each new mod (one subfolder per export).</summary>
    public string ExportedMods => WorkspaceFolder("Exports", "__Exported Mod Files");

    /// <summary>saved biome presets (.json).</summary>
    public string Presets => WorkspaceFolder("Presets", "_Presets");

    /// <summary>biome templates (.csv): the props new biomes are made from.</summary>
    public string BiomeTemplates => WorkspaceFolder("Templates", "_Biome Templates");

    // plumgen's own data

    public string SettingsFile => Path.Combine(AppData, "user_settings.json");

    public string LogFile => Path.Combine(AppData, "plumgen.log");

    public string Tools => Path.Combine(AppData, "Tools");
    public string CompilerLibrary(string version) => Path.Combine(Tools, $"libMBIN_{version}.dll");

    /// <summary>the game's own files, extracted from its .pak files after a game update.</summary>
    public string ExtractedVanilla => Path.Combine(AppData, "_Extracted Vanilla Game Files");

    public string VanillaBiomes => Path.Combine(VanillaMxmls, "metadata", "simulation", "solarsystem", "BIOMES");

    public string VanillaModels => Path.Combine(VanillaMxmls, "models");

    /// <summary>the extracted game files as the game has them (binary).</summary>
    public string VanillaMbins => Path.Combine(ExtractedVanilla, "MBINs");

    /// <summary>where extracted game files are written as text.</summary>
    public string ExtractedMxmls => Path.Combine(ExtractedVanilla, "MXMLs");

    /// <summary>vanilla files extracted from the player's game for use during export.</summary>
    public string VanillaMxmls => ExtractedMxmls;

    // setting up

    /// <summary>
    /// creates the folders users are told to use, if they're missing (e.g. on the first start), and plumgen's own.
    /// </summary>
    public void CreateMissingFolders()
    {
        foreach (string folder in new[] { BiomesToImport, ExportedMods, Presets, BiomeTemplates, AppData })
        {
            Directory.CreateDirectory(folder);
        }
    }

    /// <summary>
    /// copies new presets and templates once. preserve local edits and remember previous installs so deleted files
    /// stay deleted. returns the number copied.
    /// </summary>
    public int CopyShippedFiles()
    {
        string list = Path.Combine(AppData, CopiedListName);
        var copied = new HashSet<string>(File.Exists(list) ? File.ReadAllLines(list) : [], StringComparer.OrdinalIgnoreCase);
        int count = 0;
        foreach ((string from, string to) in new[] { ("_Presets", Presets), ("_Biome Templates", BiomeTemplates) })
        {
            string shipped = Path.Combine(Program, "Content", from);
            if (!Directory.Exists(shipped))
            {
                continue;
            }
            foreach (string file in Directory.EnumerateFiles(shipped))
            {
                string name = $"{from}/{Path.GetFileName(file)}";
                string target = Path.Combine(to, Path.GetFileName(file));
                if (copied.Add(name) && !File.Exists(target))
                {
                    Directory.CreateDirectory(to);
                    File.Copy(file, target);
                    count++;
                }
            }
        }
        Directory.CreateDirectory(AppData);
        File.WriteAllLines(list, copied.Order(StringComparer.OrdinalIgnoreCase));
        return count;
    }
}
