namespace Plumgen.GameFiles.Import;

/// <summary>source format used to interpret version-specific biome fields.</summary>
public enum ImportGameVersion
{
    /// <summary>worlds part 2 or later (feb 2025 – today).</summary>
    WorldsPart2OrLater,

    /// <summary>next to worlds part 1 (jul 2018 – jan 2025).</summary>
    NextToWorldsPart1,

    /// <summary>legacy attribute names used before the next update in july 2018.</summary>
    BeforeNext,
}
