using Plumgen.Core.Biomes;
using Plumgen.Core.Planets;

namespace Plumgen.Core;

/// <summary>biomes and planet assignments shared by all editor tabs.</summary>
public sealed class Project
{
    public List<Biome> Biomes { get; } = [];

    public SpawnerSettings Spawner { get; set; } = new();
}
