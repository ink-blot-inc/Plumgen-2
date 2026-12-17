using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;
using Plumgen.Core.Biomes;

namespace Plumgen.Core.Editing;

/// <summary>validates a shared edit before applying a constant or multiplier to multiple props.</summary>
public sealed partial class BulkChange
{
    private readonly Func<Prop, Prop> _change;

    private BulkChange(string attributeName, string summary, Func<Prop, Prop> change)
    {
        AttributeName = attributeName;
        Summary = summary;
        _change = change;
    }

    /// <summary>target attribute name.</summary>
    public string AttributeName { get; }

    /// <summary>what happens to each prop, e.g. "set to 2" or "multiplied by 2".</summary>
    public string Summary { get; }

    /// <summary>gives every prop the model <paramref name="modelPath"/> (picked in the models list).</summary>
    public static BulkChange Model(string modelPath) =>
        new("Filename", $"set to {modelPath}", prop => prop with { ModelPath = modelPath });

    /// <summary>gives every prop the placement <paramref name="placement"/> (picked in the placement list).</summary>
    public static BulkChange Placement(string placement) =>
        new("Placement", $"set to {placement}", prop => prop with { Placement = placement });

    /// <summary>
    /// in a bulk expression <c>a*b</c>, each prop supplies its own value for <c>a</c>. validate literal replacements
    /// against <paramref name="example"/>.
    /// </summary>
    public static bool TryFromValueBox(PropAttribute attribute, string typed, Prop example,
        [NotNullWhen(true)] out BulkChange? change, [NotNullWhen(false)] out string? error)
    {
        change = null;
        typed = typed.Trim();
        if (typed.Length == 0)
        {
            error = "Type the new value in the value box first (or e.g. 1*2 to double every value).";
            return false;
        }

        Match multiply = Multiplication().Match(typed);
        if (multiply.Success)
        {
            string factorText = multiply.Groups[2].Value;
            error = attribute.Kind switch
            {
                AttributeKind.PropType => "Type can't be multiplied. Enter 'Instanced' or 'Single' instead.",
                AttributeKind.YesNo => $"{attribute.Name} is TRUE or FALSE, so it can't be multiplied.",
                AttributeKind.WholeNumber when factorText.Contains('.') =>
                    $"{attribute.Name} must be a whole number, so it can only be multiplied by a whole number (e.g. 1*2).",
                AttributeKind.WholeNumber or AttributeKind.Number when !double.TryParse(factorText, NumberStyles.Float, CultureInfo.InvariantCulture, out _) =>
                    $"'{factorText}' isn't a number.",
                AttributeKind.WholeNumber or AttributeKind.Number => null,
                _ => $"{attribute.Name} can't be multiplied.",
            };
            if (error is not null)
            {
                return false;
            }
            double factor = double.Parse(factorText, CultureInfo.InvariantCulture);
            change = new BulkChange(attribute.Name, $"multiplied by {factorText}", prop => Multiplied(attribute, prop, factor));
            return true;
        }

        AttributeEdit check = attribute.Apply(example, typed);
        if (check.Changed is null)
        {
            error = check.Error ?? "That value can't be used.";
            return false;
        }
        string newValue = attribute.ValueText(check.Changed);
        change = new BulkChange(attribute.Name, $"set to {newValue}", prop => attribute.Apply(prop, typed).Changed ?? prop);
        error = null;
        return true;
    }

    /// <summary>
    /// changes the props of <paramref name="categories"/> in <paramref name="biomes"/>; returns how many props it
    /// changed.
    /// </summary>
    public int ApplyTo(IEnumerable<Biome> biomes, IReadOnlyCollection<PropCategory> categories)
    {
        int changed = 0;
        foreach (Biome biome in biomes)
        {
            foreach (PropCategory category in categories)
            {
                List<Prop> props = biome.PropsIn(category);
                for (int i = 0; i < props.Count; i++)
                {
                    Prop newProp = _change(props[i]);
                    changed += newProp == props[i] ? 0 : 1;
                    props[i] = newProp;
                }
            }
        }
        return changed;
    }

    // multiply each prop's own value by the common factor.
    private static Prop Multiplied(PropAttribute attribute, Prop prop, double factor)
    {
        double value = double.Parse(attribute.ValueText(prop), CultureInfo.InvariantCulture);
        return attribute.Apply(prop, (value * factor).ToString("R", CultureInfo.InvariantCulture)).Changed ?? prop;
    }

    [GeneratedRegex(@"^([\d.]+)\s*\*\s*([\d.]+)$")]
    private static partial Regex Multiplication();
}
