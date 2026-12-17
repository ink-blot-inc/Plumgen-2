using CommunityToolkit.Mvvm.ComponentModel;
using Plumgen.Core.Biomes;

namespace Plumgen.App.BuildBiomes;

/// <summary>displays the model's folder and name. updates in place to preserve selection during edits.</summary>
/// <param name="index">the prop's position in its biome's list.</param>
public sealed partial class PropRow(int index, Prop prop) : ViewModelBase
{
    public int Index { get; } = index;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Label), nameof(SuggestionsText))]
    public partial Prop Prop { get; set; } = prop;

    public string Label => ModelNames.Short(Prop.ModelPath);

    /// <summary>"22 suggested" when the template has other props with this model (empty when none).</summary>
    public string SuggestionsText => Prop.Suggestions.Count > 0 ? $"{Prop.Suggestions.Count} suggested" : "";
}
