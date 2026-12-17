using System.Globalization;
using System.Text.Json;
using Plumgen.Core.Biomes;
using Plumgen.Core.Editing;

namespace Plumgen.GameFiles.Tests.Editing;

/// <summary>
/// checks arrow-key adjustments and saved values against plumgen 1 fixtures. separate cases cover trimmed input,
/// case-insensitive values and rejection of nonfinite numbers.
/// </summary>
public sealed class AttributeEditingTests
{
    private static readonly JsonElement Expected =
        JsonDocument.Parse(File.ReadAllText(TestData.PathOf("Editing", "expected.json"))).RootElement;

    [Fact]
    public void Up_and_down_give_the_same_text_as_the_Python_app()
    {
        Assert.All(Expected.GetProperty("nudge").EnumerateArray(), nudge =>
        {
            string text = nudge.GetProperty("text").GetString()!;
            Assert.True(nudge.GetProperty("up").GetString() == ValueNudge.Up(text).NewText, $"▲ on '{text}'");
            Assert.True(nudge.GetProperty("down").GetString() == ValueNudge.Down(text).NewText, $"▼ on '{text}'");
        });
    }

    [Fact]
    public void Pressing_up_or_down_again_and_again_gives_the_same_texts_as_the_Python_app()
    {
        Assert.All(Expected.GetProperty("chains").EnumerateArray(), chain =>
        {
            string start = chain.GetProperty("start").GetString()!;
            Assert.Equal(Texts(chain.GetProperty("up")), Pressed(start, ValueNudge.Up));
            Assert.Equal(Texts(chain.GetProperty("down")), Pressed(start, ValueNudge.Down));
        });
    }

    [Fact]
    public void Save_takes_and_stores_the_same_values_as_the_Python_app()
    {
        Assert.All(Expected.GetProperty("save").EnumerateArray(), save =>
        {
            string text = save.GetProperty("text").GetString()!;
            string name = save.GetProperty("attribute").GetString()!;
            PropAttribute attribute = PropAttribute.All.Single(a => a.Name == name);
            AttributeEdit edit = attribute.Apply(new Prop { ModelPath = "MODELS/X.SCENE.MBIN", Placement = "FLORACLUMP" }, text);
            JsonElement result = save.GetProperty("result");
            string what = $"{name} = '{text}'";

            if (result.ValueKind == JsonValueKind.Null)
            {
                Assert.True(edit.Changed is null, $"{what}: the Python app refuses it");
                return;
            }
            Assert.True(edit.Changed is not null, $"{what}: the Python app takes it ({edit.Error})");
            string stored = result.GetProperty("stored").GetString()!;
            string value = attribute.ValueText(edit.Changed);
            if (attribute.Kind is AttributeKind.WholeNumber or AttributeKind.Number)
            {
                // compare numeric values at the editor's stored precision of five decimal places.
                Assert.True(PropNumbers.Round(double.Parse(stored, CultureInfo.InvariantCulture)) == double.Parse(value, CultureInfo.InvariantCulture), $"{what}: stored {value}, Python {stored}");
            }
            else
            {
                Assert.True(stored == value, $"{what}: stored {value}, Python {stored}");
            }
            // check the displayed text separately because it controls the next increment.
            string box = result.GetProperty("box").GetString()!;
            bool sameBox = box == edit.BoxText ||
                (double.TryParse(box, CultureInfo.InvariantCulture, out double pythonNumber) && box.Contains('.', StringComparison.Ordinal) &&
                 Plumgen.Core.Common.PythonText.FloatRepr(PropNumbers.Round(pythonNumber)) == edit.BoxText);
            Assert.True(sameBox, $"{what}: value box '{edit.BoxText}', Python '{box}'");
        });
    }

    private static string[] Texts(JsonElement array) => [.. array.EnumerateArray().Select(text => text.GetString()!)];

    private static List<string> Pressed(string start, Func<string, NudgeResult> button)
    {
        var texts = new List<string>();
        string text = start;
        for (int i = 0; i < 12 && button(text).NewText is { } next; i++)
        {
            texts.Add(text = next);
        }
        return texts;
    }
}
