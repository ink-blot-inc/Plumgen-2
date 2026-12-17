using Plumgen.Core.Biomes;
using Plumgen.Core.Planets;

namespace Plumgen.Core.Editing;

/// <summary>
/// captures biome order and optional planet settings for undo. copy only the affected biomes' names and lists.
/// immutable prop records can be shared across snapshots.
/// </summary>
public sealed class ProjectSnapshot
{
    private readonly Project _project;
    private readonly List<Biome> _order;
    private readonly List<SavedBiome> _biomes;
    private readonly SpawnerSettings? _spawner;

    private ProjectSnapshot(Project project, IEnumerable<Biome> biomes, bool withSpawner)
    {
        _project = project;
        _order = [.. project.Biomes];
        _biomes = biomes.Distinct().Select(biome => new SavedBiome(biome)).ToList();
        _spawner = withSpawner ? project.Spawner.Copy() : null;
    }

    /// <summary>
    /// saves list membership, names and props for the affected biomes, plus planet settings when
    /// <paramref name="withSpawner"/> is true.
    /// </summary>
    public static ProjectSnapshot Take(Project project, IEnumerable<Biome> biomes, bool withSpawner = false) =>
        new(project, biomes, withSpawner);

    /// <summary>prop count used to enforce the history memory limit.</summary>
    public int PropCount => _biomes.Sum(biome => biome.PropCount);

    /// <summary>captures the current state of the same biomes for redo.</summary>
    public ProjectSnapshot TakeAgain() => new(_project, _biomes.Select(saved => saved.Biome), _spawner is not null);

    /// <summary>puts the saved parts back.</summary>
    public void Restore()
    {
        _project.Biomes.Clear();
        _project.Biomes.AddRange(_order);
        foreach (SavedBiome saved in _biomes)
        {
            saved.Restore();
        }
        if (_spawner is not null)
        {
            _project.Spawner = _spawner.Copy(); // copy on restore because a snapshot can be applied more than once.
        }
    }

    private sealed class SavedBiome
    {
        private readonly string _name;
        private readonly Dictionary<PropCategory, Prop[]> _props;

        public SavedBiome(Biome biome)
        {
            Biome = biome;
            _name = biome.Name;
            _props = Enum.GetValues<PropCategory>().ToDictionary(category => category, category => biome.PropsIn(category).ToArray());
        }

        public Biome Biome { get; }

        public int PropCount => _props.Values.Sum(props => props.Length);

        public void Restore()
        {
            Biome.Name = _name;
            foreach ((PropCategory category, Prop[] props) in _props)
            {
                Biome.PropsIn(category).Clear();
                Biome.PropsIn(category).AddRange(props);
            }
        }
    }
}
