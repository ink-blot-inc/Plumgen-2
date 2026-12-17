using Plumgen.GameFiles.Import;

namespace Plumgen.App.BuildBiomes;

/// <summary>game version labels shared by messages and the version picker.</summary>
public static class GameVersionText
{
    public static string For(ImportGameVersion version) => version switch
    {
        ImportGameVersion.WorldsPart2OrLater => "Worlds Part 2 or later (Feb 2025 – today)",
        ImportGameVersion.NextToWorldsPart1 => "NEXT to Worlds Part 1 (Jul 2018 – Jan 2025)",
        _ => "Atlas Rises or earlier (before Jul 2018)",
    };
}
