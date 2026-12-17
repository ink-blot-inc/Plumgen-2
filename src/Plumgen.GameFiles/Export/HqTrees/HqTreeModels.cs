using System.Xml.Linq;
using Plumgen.GameFiles.Paks;

namespace Plumgen.GameFiles.Export.HqTrees;

/// <summary>report and diagnostics for custom tree generation.</summary>
/// <param name="Report">report lines, including any failures.</param>
/// <param name="Problems">what needs checking.</param>
public sealed record HqTreesResult(IReadOnlyList<string> Report, IReadOnlyList<string> Problems);

/// <summary>
/// builds glowing and leafless tree variants from the current game files. follow scene dependencies, redirect
/// references to each variant's folder and apply <see cref="HqTreeSettings"/> before compilation.
/// </summary>
public static class HqTreeModels
{
    /// <summary>
    /// writes custom tree sets under <c>CUSTOMMODELS</c> in <paramref name="outputFolder"/> using the supplied game
    /// files.
    /// </summary>
    /// <exception cref="GameFilesException">the trees can't be made (e.g. a game update moved them).</exception>
    public static async Task<HqTreesResult> MakeAsync(DecompiledGameFiles game, string outputFolder,
        IProgress<WorkProgress>? progress = null, CancellationToken cancellation = default)
    {
        // step 1: get the game's files
        if (game.Paks is { } paks)
        {
            await game.ExtractAsync(paks.PakPaths.Where(path => path.StartsWith(HqTreeSettings.HqTreesFolder, StringComparison.Ordinal) && IsShipped(path)), cancellation)
                .ConfigureAwait(false);
        }
        (SortedDictionary<string, string> files, SortedSet<string> notFound) = await CollectAsync(game, cancellation).ConfigureAwait(false);
        if (!files.ContainsKey(HqTreeSettings.HqTreeRef))
        {
            throw new GameFilesException($"{HqTreeSettings.HqTreeRef} isn't in the game files (moved or renamed by a game update?), so the custom HQ trees weren't made.");
        }

        // step 2: sort the materials into kinds
        List<Material> materials = files.Where(file => file.Key.EndsWith(".material.mbin", StringComparison.Ordinal))
            .Select(file => Material.Read(file.Key, file.Value))
            .ToList();
        var editor = new MaterialEditor(materials.Select(material => material.Root));
        var report = new List<string>
        {
            $"HQ tree files: {Count(files, "scene")} scenes, {Count(files, "descriptor")} descriptors, {Count(files, "material")} materials",
        };
        report.AddRange(DescribeMaterials(materials));

        // step 3: make the sets
        var kindOf = materials.ToDictionary(material => material.PakPath, material => material.Kind, StringComparer.Ordinal);
        foreach ((string variant, IReadOnlyDictionary<string, string?> lookOfKind) in HqTreeSettings.Variants)
        {
            var lookCounts = new SortedDictionary<string, int>(StringComparer.Ordinal);
            int number = 0;
            foreach ((string pakPath, string file) in files)
            {
                progress?.Report(new WorkProgress(++number, files.Count, $"Writing {variant}: {pakPath[(pakPath.LastIndexOf('/') + 1)..]}"));
                XDocument document = LxmlStyleWriter.Load(file);
                PointAtVariant(document.Root!, files, $"CUSTOMMODELS/{variant}\\");
                if (kindOf.TryGetValue(pakPath, out string? kind))
                {
                    string look = lookOfKind.GetValueOrDefault(kind) ?? "unchanged";
                    if (look != "unchanged")
                    {
                        editor.ApplyLook(document.Root!, HqTreeSettings.Looks[look]);
                    }
                    lookCounts[look] = lookCounts.GetValueOrDefault(look) + 1;
                }
                // mirror the game path under each variant's folder.
                LxmlStyleWriter.Save(document, SafePaths.Inside(Path.Combine(outputFolder, "CUSTOMMODELS", variant), pakPath[..^".mbin".Length] + ".MXML"), indent: "\t");
            }
            report.Add($"{variant} materials: {string.Join(", ", lookCounts.Select(look => $"{look.Key} {look.Value}"))}");
        }

        // compilation runs with the rest of the mod. report unresolved references now.
        List<string> problems = FindProblems(materials, editor, game.Paks, notFound);
        return new HqTreesResult([.. report, .. problems], problems);
    }

    private static bool IsShipped(string pakPath) =>
        HqTreeSettings.ShippedFileTypes.Any(type => pakPath.EndsWith(type, StringComparison.Ordinal));

    private static int Count(IDictionary<string, string> files, string type) => files.Keys.Count(path => path.Split('.')[^2] == type);

    // the scenes, descriptors and materials a file points at (pak paths)
    private static IEnumerable<string> References(string file) =>
        LxmlStyleWriter.Load(file).Descendants("Property")
            .Select(property => (string?)property.Attribute("value"))
            .Where(value => !string.IsNullOrEmpty(value))
            .Select(value => GamePaks.PakPath(value!))
            .Where(IsShipped);

    /// <summary>
    /// collect scenes, descriptors, materials and their dependencies by archive path. include referenced files outside
    /// the tree folder and report missing dependencies separately.
    /// </summary>
    private static async Task<(SortedDictionary<string, string> Files, SortedSet<string> NotFound)> CollectAsync(DecompiledGameFiles game, CancellationToken cancellation)
    {
        Dictionary<string, string> available = game.Find();
        var shipped = new HashSet<string>(available.Keys.Where(path => path.StartsWith(HqTreeSettings.HqTreesFolder, StringComparison.Ordinal) && IsShipped(path)), StringComparer.Ordinal);
        var notFound = new SortedSet<string>(StringComparer.Ordinal);
        var toCheck = new HashSet<string>(shipped, StringComparer.Ordinal);
        while (toCheck.Count > 0)
        {
            // follow remaining dependencies, including descriptors for referenced scenes.
            var wanted = new HashSet<string>(toCheck.SelectMany(path => References(available[path])).Where(path => !shipped.Contains(path)), StringComparer.Ordinal);
            var descriptors = wanted.Where(path => path.EndsWith(".scene.mbin", StringComparison.Ordinal))
                .Select(path => path.Replace(".scene.mbin", ".descriptor.mbin", StringComparison.Ordinal))
                .ToHashSet(StringComparer.Ordinal);
            string[] notAvailable = wanted.Union(descriptors).Where(path => !available.ContainsKey(path)).ToArray();
            if (game.Paks is not null && notAvailable.Length > 0)
            {
                await game.ExtractAsync(notAvailable, cancellation).ConfigureAwait(false);
                available = game.Find();
            }

            toCheck.Clear();
            foreach (string path in wanted.Union(descriptors).Where(path => available.ContainsKey(path) && shipped.Add(path)))
            {
                toCheck.Add(path);
            }
            notFound.UnionWith(wanted.Where(path => !available.ContainsKey(path)));
        }
        return (new SortedDictionary<string, string>(shipped.ToDictionary(path => path, path => available[path], StringComparer.Ordinal), StringComparer.Ordinal), notFound);
    }

    // redirect references to files shipped with the variant. leave other game paths intact.
    private static void PointAtVariant(XElement root, IDictionary<string, string> shipped, string prefix)
    {
        foreach (XElement property in root.Descendants("Property"))
        {
            string? value = (string?)property.Attribute("value");
            if (!string.IsNullOrEmpty(value) && shipped.ContainsKey(GamePaks.PakPath(value)))
            {
                property.SetAttributeValue("value", prefix + value);
            }
        }
    }

    // each kind, with its materials and their main textures
    private static IEnumerable<string> DescribeMaterials(List<Material> materials)
    {
        yield return "Materials by kind (material: textures):";
        foreach (var kind in materials.GroupBy(material => material.Kind).OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            yield return $"  {kind.Key}";
            foreach (var name in kind.GroupBy(material => material.Name).OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                IEnumerable<string> textures = name.Select(material => material.Texture.Split('/')[^1] is { Length: > 0 } texture ? texture : "(no texture)")
                    .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
                yield return $"    {name.Key}: {string.Join(", ", textures)}";
            }
        }
    }

    private static List<string> FindProblems(List<Material> materials, MaterialEditor editor, GamePaks? paks, SortedSet<string> notFound)
    {
        var problems = new List<string>();
        string[] newMaterials = materials.Select(material => material.Name).Where(name => !HqTreeSettings.KnownMaterials.Contains(name))
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        if (newMaterials.Length > 0)
        {
            problems.Add($"New materials since Custom Models 3.51 (check them in game): {string.Join(", ", newMaterials)}");
        }
        if (editor.RenamedFlags.Count > 0)
        {
            problems.Add($"Flags the game renamed since 3.51 (the new names were used): {string.Join(", ", editor.RenamedFlags.Select(flag => $"{flag.Old} -> {flag.New}"))}");
        }
        if (paks is not null)
        {
            string[] missingTextures = HqTreeSettings.Looks.Values.SelectMany(look => look.Textures).Select(texture => texture.Path)
                .Where(path => !paks.Has(GamePaks.PakPath(path))).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            if (missingTextures.Length > 0)
            {
                problems.Add($"WARNING, textures used by LOOKS aren't in the game (anymore?), trees will look broken: {string.Join(", ", missingTextures)}");
            }
        }
        if (notFound.Count > 0)
        {
            problems.Add($"WARNING, files the trees point at that weren't found (left pointing at the game's): {string.Join(", ", notFound)}");
        }
        return problems;
    }

    /// <summary>a tree material: its name ("bark1"), main texture (lower case) and kind.</summary>
    private sealed record Material(string PakPath, string Name, string Texture, string Kind, XElement Root)
    {
        public static Material Read(string pakPath, string file)
        {
            XElement root = LxmlStyleWriter.Load(file).Root!;
            string name = Path.GetFileName(file).Split('.')[0].ToLowerInvariant();
            string texture = HqTreeXml.Items(root, "Samplers")
                .Where(sampler => (string?)HqTreeXml.Child(sampler, "Name")?.Attribute("value") == "gDiffuseMap")
                .Select(sampler => ((string?)HqTreeXml.Child(sampler, "Map")?.Attribute("value") ?? "").ToLowerInvariant())
                .FirstOrDefault() ?? "";
            return new Material(pakPath, name, texture, KindOf(name, texture), root);
        }

        // the first rule that matches, else the default
        private static string KindOf(string name, string texture) =>
            HqTreeSettings.MaterialKinds.FirstOrDefault(rule =>
                rule.NameStartsWith.Any(start => name.StartsWith(start, StringComparison.Ordinal)) ||
                rule.TextureContains.Any(word => texture.Contains(word, StringComparison.Ordinal)))?.Kind ?? HqTreeSettings.DefaultKind;
    }
}
