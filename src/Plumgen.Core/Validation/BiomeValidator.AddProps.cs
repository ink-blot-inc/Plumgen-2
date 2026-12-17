using Plumgen.Core.Biomes;
using Plumgen.Core.Generation;

namespace Plumgen.Core.Validation;

// 'add props (runs first)': add trees / grass / flowers, before any fix (so e.g. 'constrain' also limits the new props)
public sealed partial class BiomeValidator
{
    private void AddProps(IReadOnlyList<Biome> biomes, IReadOnlySet<string> enabled, BiomeTemplate? template,
        Func<PropCategory, IReadOnlyList<string>> modelsFor, Counts counts)
    {
        if (template is null)
        {
            if (enabled.Overlaps([ValidationOptions.AddTrees, ValidationOptions.AddGrass, ValidationOptions.AddFlowers]))
            {
                throw new ArgumentNullException(nameof(template), "'Add trees / grass / flowers' need the biome template (csv).");
            }
            return;
        }
        var generator = new BiomeGenerator(_random);
        foreach (string kind in new[] { ValidationOptions.AddTrees, ValidationOptions.AddGrass, ValidationOptions.AddFlowers }.Where(enabled.Contains))
        {
            foreach (Biome biome in biomes)
            {
                List<string>[] before = ModelsOf(biome);
                switch (kind)
                {
                    case ValidationOptions.AddTrees:
                        generator.AddTrees(biome, Setting("add_trees.landmark_chance") / 100, Setting("add_trees.distant_chance") / 100, modelsFor, template);
                        break;
                    case ValidationOptions.AddGrass:
                        generator.AddGrass(biome, Setting("add_grass.max_sparse"), Setting("add_grass.min_trees"), modelsFor, template);
                        break;
                    default:
                        generator.AddFlowers(biome, Setting("add_flowers.chance") / 100, modelsFor, template);
                        break;
                }
                // a prop was added, or a tree got leaves
                List<string>[] after = ModelsOf(biome);
                counts.Add(kind, before.Zip(after).Any(pair => !pair.First.SequenceEqual(pair.Second)) ? 1 : 0);
            }
        }
    }

    private static List<string>[] ModelsOf(Biome biome) =>
        CategoryOrder.Select(list => biome.PropsIn(list).Select(prop => prop.ModelPath).ToList()).ToArray();
}
