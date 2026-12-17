namespace Plumgen.GameFiles.Export.HqTrees;

/// <summary>classifies materials by the first matching rule, ignoring case.</summary>
/// <param name="Kind">"trunk", "leaf", "twig"...</param>
/// <param name="NameStartsWith">the material's file name starts with one of these ("<c>bark1.material.mbin</c>" -> "bark1").</param>
/// <param name="TextureContains">its main texture (its "<c>gDiffuseMap</c>") contains one of these.</param>
public sealed record MaterialKindRule(string Kind, IReadOnlyList<string> NameStartsWith, IReadOnlyList<string> TextureContains);

/// <summary>texture assigned to a material sampler.</summary>
/// <param name="Sampler">which slot, e.g. "<c>gDiffuseMap</c>".</param>
/// <param name="Path">the texture file.</param>
/// <param name="Srgb">true for colour textures.</param>
public sealed record LookTexture(string Sampler, string Path, bool Srgb);

/// <summary>material class, shader flags and textures for one tree variant.</summary>
public sealed record MaterialLook(string Class, IReadOnlyList<string> Flags, IReadOnlyList<LookTexture> Textures);

/// <summary>material overrides derived from the hand-edited tree models in "_lsgn3 custom models 3.51".</summary>
public static class HqTreeSettings
{
    /// <summary>which kind each tree material is; a material matching no rule is <see cref="DefaultKind"/>.</summary>
    public static readonly IReadOnlyList<MaterialKindRule> MaterialKinds =
    [
        // tree bark, and lambert1 (a default material without textures, used by one mesh)
        new("trunk", ["bark", "lambert"], ["woodlandbark"]),
        // the cross-shaped leaves of 8 trees
        new("leaf", [], ["hqcrossleaf"]),
        // pine needles and twigs (hqtwigwind, and hqfrond1 + hqfrond2 of trees 18 and 19)
        new("twig", [], ["hqpine", "twigbranch"]),
    ];

    /// <summary>fronds, caps, fruit, fungus, ivy, lilies, glowing leaves...</summary>
    public const string DefaultKind = "foliage";

    /// <summary>
    /// maps material types to <see cref="Looks"/> for each tree set. a null entry preserves the original material.
    /// </summary>
    public static readonly IReadOnlyList<(string Name, IReadOnlyDictionary<string, string?> LookOfKind)> Variants =
    [
        ("TREES_PRISM", new Dictionary<string, string?> { ["trunk"] = null, ["leaf"] = null, ["twig"] = "glowplant", ["foliage"] = "prism" }),
        ("TREES_NOLEAVES", new Dictionary<string, string?> { ["trunk"] = null, ["leaf"] = null, ["twig"] = "glowplant", ["foliage"] = "hidden" }),
    ];

    /// <summary>
    /// the looks. flags: _f01_diffusemap = colour texture, _f03_normalmap = bump texture, _f15_wind = sways in the wind,
    /// _f21_vertexcustom = extra data per vertex, _f25_masks_map = masks texture, _f36_doublesided = both sides.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, MaterialLook> Looks = new Dictionary<string, MaterialLook>
    {
        ["prism"] = new("DoubleSided", ["_F01_DIFFUSEMAP", "_F15_WIND", "_F21_VERTEXCUSTOM", "_F25_MASKS_MAP", "_F36_DOUBLESIDED"],
        [
            new("gDiffuseMap", "TEXTURES/PLANETS/BIOMES/FLORAL/MEDIUMCREATURE/PROCGLOWGRADIENT.BASE.DDS", Srgb: true),
            new("gMasksMap", "TEXTURES/PLANETS/BIOMES/FLORAL/MEDIUMCREATURE/PROCGLOWGRADIENT.BASE.MASKS.DDS", Srgb: false),
        ]),
        // no flags and no textures: the game doesn't draw the mesh
        ["hidden"] = new("DoubleSided", [], []),
        ["glowplant"] = new("DoubleSided", ["_F01_DIFFUSEMAP", "_F03_NORMALMAP", "_F36_DOUBLESIDED"],
        [
            new("gDiffuseMap", "TEXTURES/PLANETS/BIOMES/CAVE/MEDIUMPROP/MEDIUMGLOWPLANT.BASE.DDS", Srgb: true),
            new("gNormalMap", "TEXTURES/PLANETS/BIOMES/CAVE/MEDIUMPROP/MEDIUMGLOWPLANT.BASE.NORMAL.DDS", Srgb: false),
        ]),
    };

    /// <summary>the shader of every changed material.</summary>
    public const string LookShader = "SHADERS/UBERSHADER.SHADER.BIN";

    /// <summary>apply version 3.51 sampler overrides and retain the source texture values for newer fields.</summary>
    public static readonly IReadOnlyList<(string Setting, string Value)> SamplerSettings =
    [
        ("IsCube", "false"),
        ("UseCompression", "true"),
        ("UseMipMaps", "true"),
        ("MaterialAlternativeId", ""),
        ("TextureAddressMode", "Wrap"),
        ("TextureFilterMode", "Trilinear"),
        ("Anisotropy", "0"),
    ];

    /// <summary>report materials absent from version 3.51 for in-game review before assigning a new rule.</summary>
    public static readonly IReadOnlySet<string> KnownMaterials = new HashSet<string>(StringComparer.Ordinal)
    {
        "bark1", "bark11", "bark11wind", "bark2", "cap", "fruitmat", "fruitmat1", "fungusmat", "fungusmat1",
        "giantlilymat", "glowytreemat", "glowytreematwind", "hqfrond1", "hqfrond2", "hqfrond3", "hqfrond4", "hqfrond5",
        "hqfrond6", "hqfrond7", "hqfrond8", "hqfrond9", "hqfrond10", "hqtwigwind", "ivymat", "ivymat1", "lambert1",
        "leaf", "phong24",
    };

    // where the trees are in the game

    /// <summary>the folder with the hq trees (pak path). only changes if a game update moves them.</summary>
    public const string HqTreesFolder = "models/planets/biomes/hqlush/hqtrees/";

    /// <summary>the model plumgen's biomes use.</summary>
    public const string HqTreeRef = HqTreesFolder + "hqtreeref.scene.mbin";

    /// <summary>the kinds of files each set gets (no geometry: the edited scenes keep using the game's).</summary>
    public static readonly IReadOnlyList<string> ShippedFileTypes = [".scene.mbin", ".descriptor.mbin", ".material.mbin"];
}
