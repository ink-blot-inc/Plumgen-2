using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.GameFiles.Templates;

namespace Plumgen.GameFiles.Tests.Templates;

public class BiomeTemplateFileTests
{
    private const string MediumCactus = "MODELS/PLANETS/BIOMES/BARREN/PLANTS/MEDIUMCACTUS.SCENE.MBIN";

    [Fact]
    public void Reads_the_vanilla_template_like_the_Python_app()
    {
        // expected numbers: python's csv module on the same file
        BiomeTemplate template = BiomeTemplateFile.Load(RepoFiles.PathOf("Content", "_Biome Templates", "_Vanilla+Pre NMS.csv"));

        Assert.Equal("_Vanilla+Pre NMS.csv", template.Name);
        Assert.Equal(6429, template.Props.Count);

        Prop first = template.Props[0];
        Assert.Equal(PropType.Single, first.Type);
        Assert.Equal("MODELS/EFFECTS/HEAVYAIR/BUBBLES/BUBBLES.SCENE.MBIN", first.ModelPath);
        Assert.Equal("BLANKETCLUMPX", first.Placement);
        Assert.Equal(60, first.MaxAngle);
        Assert.Equal(0.005, first.FlatDensity);
        Assert.Equal(PropCategory.Objects, first.TemplateCategory);

        ValueList<Prop> cacti = template.PropsUsingModel(MediumCactus);
        Assert.Equal(22, cacti.Count);
        Assert.Equal(["FLORACLUMP", "BARRENROCKCLUMP", "FLORACLUMP"], cacti.Take(3).Select(p => p.Placement));
    }

    [Fact]
    public void Columns_are_found_by_name_and_backslashes_become_slashes()
    {
        // columns in another order, windows line breaks, a quoted value
        using var folder = new TemporaryFolder();
        string path = folder.File("my template.csv");
        string[] columns =
        [
            "Filename", "Type", "Placement", "MinHeight", "MaxHeight", "MinAngle", "MaxAngle", "MinScale", "MaxScale",
            "MinScaleY", "MaxScaleY", "PatchEdgeScaling", "MaxXZRotation", "MaxYRotation", "MaxRaise", "MaxLower",
            "DestroyedByPlayerShip", "DestroyedByTerrainEdit", "IsFloatingIsland", "CreaturesCanEat", "Coverage",
            "FlatDensity", "SlopeDensity", "SlopeMultiplier", "DrawDistance",
        ];
        File.WriteAllText(path, string.Join(',', columns) + "\r\n" +
            "\"MODELS\\ROCKS\\ROCK.SCENE.MBIN\",Instanced,ROCKCLUMP,-1,128,0,40,1,2,1,1,0,5,180,0,0,TRUE,TRUE,FALSE,FALSE,0.2,0.01,0.01,1,Landmarks\r\n");

        Prop rock = Assert.Single(BiomeTemplateFile.Load(path).Props);

        Assert.Equal("MODELS/ROCKS/ROCK.SCENE.MBIN", rock.ModelPath);
        Assert.Equal(PropType.Instanced, rock.Type);
        Assert.Equal(2, rock.MaxScale);
        Assert.False(rock.CreaturesCanEat);
        Assert.Equal(PropCategory.Landmarks, rock.TemplateCategory);
    }

    [Fact]
    public void A_missing_column_is_named_in_the_error()
    {
        using var folder = new TemporaryFolder();
        string path = folder.File("broken.csv");
        File.WriteAllText(path, "Type,Filename\nInstanced,MODELS/ROCK.SCENE.MBIN\n");

        var error = Assert.Throws<FormatException>(() => BiomeTemplateFile.Load(path));

        Assert.Contains("Placement", error.Message);
        Assert.Contains("broken.csv", error.Message);
    }
}
