using System.Xml.Linq;
using Plumgen.Core.Biomes;
using Plumgen.Core.Common;

namespace Plumgen.GameFiles.Export;

/// <summary>writes one biome objects file per biome in the game's xml format.</summary>
public sealed class BiomeObjectsExport
{
    /// <summary>the vanilla file the empty biome objects file is made from (its mbincompiler header is kept).</summary>
    public const string EmptyFileSource = "metadata/simulation/solarsystem/BIOMES/objects/rare/underwaterspheres.MXML";

    private readonly XDocument _empty;
    private readonly PropEntries _entries;

    /// <param name="vanillaMxmls">folder containing the extracted vanilla files.</param>
    /// <param name="random">shared source for randomized prop colours.</param>
    public BiomeObjectsExport(string vanillaMxmls, PythonRandom random)
    {
        _empty = EmptyFile(Path.Combine(vanillaMxmls, EmptyFileSource));
        _entries = new PropEntries(random);
    }

    /// <summary>
    /// a biome objects file with empty prop lists: a vanilla one (for its header and root), its content replaced.
    /// </summary>
    public static XDocument EmptyFile(string vanillaFile)
    {
        XDocument document = LxmlStyleWriter.Load(vanillaFile);
        XElement root = document.Root!;
        root.RemoveNodes();
        root.Add(LxmlStyleWriter.Parse(ExportTemplates.Text("EmptyBiomeObjects")));
        return document;
    }

    /// <summary>converts a biome name into its relative mxml output path.</summary>
    public static string FileOf(string biomeName) =>
        "metadata/simulation/solarsystem/" + string.Join('/', biomeName.Split('/', '\\').Select(part => part.ToUpperInvariant().Replace(' ', '_'))) + ".MXML";

    /// <summary>writes <paramref name="biome"/>'s file into <paramref name="biomesFolder"/> (the biomes mod's mxml folder).</summary>
    public void Write(Biome biome, string biomesFolder) => Save(Build(biome), biome, biomesFolder);

    /// <summary>
    /// build files in biome order to preserve the sequence of random draws. completed files can be saved concurrently.
    /// </summary>
    public XDocument Build(Biome biome)
    {
        var document = new XDocument(_empty);
        XElement[] properties = document.Descendants("Property").ToArray();
        XElement Named(string name, int which = 0) => properties.Where(p => (string?)p.Attribute("name") == name).ElementAt(which);
        var lists = new Dictionary<PropCategory, XElement>
        {
            [PropCategory.DistantObjects] = Named("DistantObjects"),
            [PropCategory.Landmarks] = Named("Landmarks"),
            [PropCategory.Objects] = Named("Objects", 1), // the second: the first is the whole spawn data
            [PropCategory.DetailObjects] = Named("DetailObjects"),
        };
        foreach (PropCategory list in new[] { PropCategory.DistantObjects, PropCategory.Landmarks, PropCategory.Objects, PropCategory.DetailObjects })
        {
            int index = 0;
            // a model path without '.mbin' would crash the game: such props are left out
            foreach (Prop prop in biome.PropsIn(list).Where(prop => prop.ModelPath.Contains(".MBIN", StringComparison.Ordinal)))
            {
                lists[list].Add(_entries.For(list, prop, index++));
            }
        }
        return document;
    }

    /// <summary>saves a file made by <see cref="Build"/> (safe to call for several biomes at once).</summary>
    public static void Save(XDocument document, Biome biome, string biomesFolder) =>
        LxmlStyleWriter.Save(document, SafePaths.Inside(biomesFolder, FileOf(biome.Name)));
}
