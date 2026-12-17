using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Plumgen.Core.Biomes;
using Plumgen.Core.Editing;

namespace Plumgen.App.BuildBiomes;

/// <summary>one suggested prop: a prop from the biome template with the same model.</summary>
/// <param name="Number">1, 2, ... (its position in the list).</param>
/// <param name="IsCurrent">true when the selected prop has exactly these settings.</param>
public sealed record SuggestionRow(int Number, Prop Prop, bool IsCurrent)
{
    /// <summary>e.g. "#2  floraclump · scale 0.4–1.4 · coverage 0.23 · landmarks".</summary>
    public string Label { get; } = string.Create(CultureInfo.InvariantCulture,
        $"#{Number}  {Prop.Placement} · scale {Prop.MinScale}–{Prop.MaxScale} · coverage {Prop.Coverage} · {Prop.TemplateCategory}");

    public string CurrentMark => IsCurrent ? "current" : "";
}

/// <summary>
/// finds template props with the same model. applying a suggestion replaces all settings on the selected prop.
/// </summary>
public sealed partial class SuggestionPickerViewModel : ViewModelBase
{
    private readonly Action<SuggestionRow> _use;

    /// <param name="use">gives the selected prop all the settings of the chosen suggestion.</param>
    public SuggestionPickerViewModel(Action<SuggestionRow> use)
    {
        _use = use;
    }

    public ObservableCollection<SuggestionRow> Suggestions { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UseCommand))]
    public partial SuggestionRow? SelectedSuggestion { get; set; }

    [ObservableProperty]
    public partial string Hint { get; private set; } = "";

    /// <summary>selects the suggestion that matches the current settings of <paramref name="prop"/>.</summary>
    public void Show(Prop prop)
    {
        Suggestions.Clear();
        for (int i = 0; i < prop.Suggestions.Count; i++)
        {
            Suggestions.Add(new SuggestionRow(i + 1, prop.Suggestions[i], SuggestedProps.Matches(prop, prop.Suggestions[i])));
        }
        SelectedSuggestion = Suggestions.FirstOrDefault(row => row.IsCurrent);
        Hint = Suggestions.Count > 0
            ? "Props in the biome template (csv) with this model. Double-click one to copy all its settings to the prop."
            : "No suggestions for this prop. Pick a biome template (csv) above and click 'Refresh Suggested Props'.";
    }

    /// <summary>clears suggestions when no prop is selected.</summary>
    public void Clear()
    {
        Suggestions.Clear();
        SelectedSuggestion = null;
        Hint = "";
    }

    [RelayCommand(CanExecute = nameof(CanUse))]
    private void Use()
    {
        if (SelectedSuggestion is { } row)
        {
            _use(row);
        }
    }

    private bool CanUse => SelectedSuggestion is not null;
}
