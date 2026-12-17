using Plumgen.Core.Biomes;
using Plumgen.Core.GameData;

namespace Plumgen.Core.Tests.GameData;

public class StandardListsTests
{
    [Fact]
    public void Has_the_Python_apps_lists()
    {
        // the generated model lists exclude the visual separators from the original data.
        Assert.Equal(48, StandardLists.Placements.Count);
        Assert.Equal("BARRENGRASSCLUM", StandardLists.Placements[0]);
        Assert.Equal(98, StandardLists.ModelsFor(PropCategory.DistantObjects).Count);
        Assert.Equal(284, StandardLists.ModelsFor(PropCategory.Landmarks).Count);
        Assert.Equal(211, StandardLists.ModelsFor(PropCategory.Objects).Count);
        Assert.Equal(168, StandardLists.ModelsFor(PropCategory.DetailObjects).Count);
        Assert.All(Enum.GetValues<PropCategory>().SelectMany(StandardLists.ModelsFor),
            model => Assert.EndsWith(".SCENE.MBIN", model, StringComparison.Ordinal));
    }

    [Fact]
    public void Knows_what_every_standard_placement_does()
    {
        Assert.All(StandardLists.Placements, placement => Assert.NotNull(StandardLists.SettingsOf(placement)));
        Assert.Equal("Coverage type: GridPatch\nPatch size: 586\nRegion scale: 0.1", StandardLists.SettingsOf("BIGHAZCROP")?.Describe());
        Assert.Null(StandardLists.SettingsOf("FORESTX"));
    }
}
