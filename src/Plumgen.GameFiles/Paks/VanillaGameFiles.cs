using Plumgen.GameFiles.Export;
using Plumgen.GameFiles.MbinCompiler;

namespace Plumgen.GameFiles.Paks;

/// <summary>counts extracted and converted files and reports problems during a vanilla data refresh.</summary>
/// <param name="Extracted">files taken from the game's .pak files.</param>
/// <param name="Decompiled">of those, how many mbincompiler turned into mxml.</param>
/// <param name="Replaced">whether the old files were replaced (not when nothing could be decompiled).</param>
/// <param name="Problems">what needs checking, e.g. "12 files couldn't be decompiled".</param>
public sealed record VanillaUpdateResult(int Extracted, int Decompiled, bool Replaced, IReadOnlyList<string> Problems);

/// <summary>
/// refreshes the sub-biomes, model scenes and station parts required for export from the installed game archives.
/// </summary>
public static class VanillaGameFiles
{
    /// <summary>the folder with the planet types' and sub-biomes' files.</summary>
    public const string BiomesFolder = "METADATA/SIMULATION/SOLARSYSTEM/BIOMES/";

    /// <summary>scene patterns used by the model update step.</summary>
    public static readonly IReadOnlyList<string> ScenePatterns =
    [
        "*martianflag02.scene*", "*martianflag01.scene*", "*martianflag03.scene*", "*largeflag.scene*", "*deadtree01.scene*",
        "*deadtree02.scene*", "*largeplant01.scene*", "*bendytree01.scene*", "*largetree02.scene*", "*mediumprop01.scene*",
        "*mediumtree1.scene*", "*mediumtree2.scene*", "*largeplant1.scene*", "*mediumtree3.scene*", "*smalltree1.scene*",
        "*largetree1.scene*", "*treevariants.scene*", "*largemangrove.scene*", "*smalltree1bent.scene*",
        "*medglowingtree1.scene*", "*smallglowingtree1.scene*", "*smallspruce01.scene*", "*largebush1.scene*",
        "*largeplant03.scene*", "*smallcedar01.scene*", "*mediumumbrella01.scene*", "*mediumspruce01.scene*",
        "*mediumdeadtree01.scene*", "*largespruce01.scene*", "*construct01.scene*", "*diplodocus.scene*",
        "*diplodocusalien.scene*", "*diplopose.scene*", "*largepyramid.scene*", "*largefir01.scene*", "*panel.scene*",
        "*giantcube.scene*", "*tinycubes.scene*", "*giantspike.scene*", "*pillar1.scene*", "*squatpillar1.scene*",
        "*antelope.scene*", "*astronaut01.scene*", "*walker.scene*", "*smalltree3.scene*", "*stargatemain.scene*",
        "*stargatesmall.scene*", "*sailplant.scene*", "*mediumoak1.scene*", "*largeoak1.scene*",
    ];

    /// <summary>the files to extract (pak paths): the biomes folder, the scenes and the station parts.</summary>
    public static IReadOnlyList<string> Wanted(GamePaks paks) =>
        PakSelection.InFolders(paks.PakPaths, [BiomesFolder])
            .Concat(PakSelection.Matching(paks.PakPaths, [.. ScenePatterns, .. ModelsExport.StationParts]))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// extracts and decompiles the required files. preserve the existing cache if no files could be converted.
    /// </summary>
    public static async Task<VanillaUpdateResult> UpdateAsync(GamePaks paks, IMbinCompiler mbinCompiler, AppFolders folders,
        IProgress<WorkProgress>? progress = null, CancellationToken cancellation = default)
    {
        var problems = new List<string>();
        // a fresh folder: mbincompiler converts every file in the folders it's given
        string staging = SafePaths.Inside(folders.ExtractedVanilla, $"_new_{Guid.NewGuid():N}");
        try
        {
            IReadOnlyList<string> wanted = Wanted(paks);
            int extracted = paks.Extract(wanted, staging, progress);

            string[] toConvert = ["metadata", "models"];
            int exitCode = await mbinCompiler.ConvertAsync(
                toConvert.Select(folder => Path.Combine(staging, folder)).Where(Directory.Exists).ToList(), progress, cancellation).ConfigureAwait(false);
            string[] mbins = FilesEndingWith(staging, ".mbin");
            int decompiled = mbins.Count(mbin => File.Exists(MxmlOf(mbin)));
            if (DotNetCheck.MeansRuntimeMissing(exitCode))
            {
                problems.Add($"MBINCompiler couldn't start: it needs Microsoft's .NET Runtime, which isn't installed. Get it at {DotNetCheck.AllVersionsPage}.");
            }
            else if (exitCode != 0 || decompiled < mbins.Length)
            {
                problems.Add($"{mbins.Length - decompiled} of {mbins.Length} game files couldn't be decompiled. Details: {mbinCompiler.LogFile}");
            }
            if (decompiled == 0)
            {
                problems.Add("Nothing could be decompiled, so the files from last time are kept.");
                return new VanillaUpdateResult(extracted, 0, Replaced: false, problems);
            }

            progress?.Report(new WorkProgress(0, 0, "Replacing the vanilla game files"));
            DeleteFilesEndingWith(folders.VanillaMbins, ".mbin");
            DeleteFilesEndingWith(folders.ExtractedMxmls, ".mxml");
            foreach (string mbin in mbins)
            {
                string relative = Path.GetRelativePath(staging, mbin);
                Move(mbin, SafePaths.Inside(folders.VanillaMbins, relative));
                if (File.Exists(MxmlOf(mbin)))
                {
                    // preserve the biomes root expected by the exporter.
                    Move(MxmlOf(mbin), SafePaths.Inside(folders.ExtractedMxmls, WithBiomesFolder(Path.GetRelativePath(staging, MxmlOf(mbin)))));
                }
            }
            Log.Info($"Vanilla game files updated: {extracted} extracted, {decompiled} decompiled");
            return new VanillaUpdateResult(extracted, decompiled, Replaced: true, problems);
        }
        finally
        {
            DeleteFolder(staging);
        }
    }

    // replace the binary file extension with the compiler's xml extension.
    private static string MxmlOf(string mbin) => mbin[..^".mbin".Length] + ".MXML";

    private static string WithBiomesFolder(string relativePath)
    {
        string path = relativePath.Replace('\\', '/');
        const string Lower = "metadata/simulation/solarsystem/biomes/";
        return path.StartsWith(Lower, StringComparison.Ordinal) ? "metadata/simulation/solarsystem/BIOMES/" + path[Lower.Length..] : path;
    }

    private static string[] FilesEndingWith(string folder, string extension) =>
        Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false }).Where(f => f.EndsWith(extension, StringComparison.OrdinalIgnoreCase)).ToArray()
            : [];

    private static void DeleteFilesEndingWith(string folder, string extension)
    {
        SafePaths.RejectLink(folder);
        foreach (string file in FilesEndingWith(folder, extension))
        {
            File.Delete(file);
        }
    }

    private static void Move(string from, string to)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        File.Move(from, to, overwrite: true);
    }

    private static void DeleteFolder(string folder)
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
