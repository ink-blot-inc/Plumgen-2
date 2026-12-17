using Avalonia.Headless.XUnit;
using Plumgen.App.BuildBiomes;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.GameFiles;

namespace Plumgen.App.Tests.BuildBiomes;

/// <summary>panel 5's tabs: choosing a prop's filename opens 'models &amp; suggested', where its model is picked.</summary>
public class RightTabsTests
{
    [AvaloniaFact]
    public void Choosing_Filename_opens_the_Models_tab_and_other_attributes_leave_it_as_it_is()
    {
        var project = new Project();
        var biome = new Biome("Biomes/Mine/Biome 1");
        biome.Landmarks.Add(new Prop { ModelPath = "MODELS/PLANETS/BIOMES/LUSH/TREE.SCENE.MBIN", Placement = "FLORACLUMP" });
        project.Biomes.Add(biome);
        var tab = new BuildBiomesViewModel(project, new AppFolders(Path.GetTempPath()), new StatusBarViewModel(), new FakeDialogs());
        tab.Biomes.Show(biome);
        tab.PropLists.Single(list => list.Category == PropCategory.Landmarks).SelectedRow = tab.PropLists.Single(list => list.Category == PropCategory.Landmarks).Rows[0];
        Assert.Equal(0, tab.RightTabIndex); // preview

        tab.Editor.SelectedAttribute = tab.Editor.Attributes.Single(row => row.Name == "MaxScale");
        Assert.Equal(0, tab.RightTabIndex);

        tab.Editor.SelectedAttribute = tab.Editor.Attributes.Single(row => row.Name == "Filename");
        Assert.Equal(BuildBiomesViewModel.ModelsTab, tab.RightTabIndex);
    }
}
