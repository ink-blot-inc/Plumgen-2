using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Plumgen.Core.Biomes;
using Plumgen.Core.Generation;

namespace Plumgen.App.BuildBiomes;

/// <summary>one potential prop in the generation settings.</summary>
public sealed partial class SlotRow : ViewModelBase
{
    private readonly Action _changed;
    private readonly Action<SlotRow> _remove;

    public SlotRow(GenerationSlot slot, Action changed, Action<SlotRow> remove)
    {
        _changed = changed;
        _remove = remove;
        Chance = slot.Chance;
        Match = slot.Match;
        Ruins = slot.Ruins;
    }

    /// <summary>"prop 1", "prop 2", ...</summary>
    [ObservableProperty]
    public partial string Label { get; set; } = "";

    /// <summary>% chance the prop is added (0-100).</summary>
    [ObservableProperty]
    public partial decimal Chance { get; set; }

    [ObservableProperty]
    public partial bool Match { get; set; }

    [ObservableProperty]
    public partial bool Ruins { get; set; }

    public GenerationSlot Slot => new((int)Math.Clamp(Chance, 0, 100), Match, Ruins);

    partial void OnChanceChanged(decimal value) => _changed();

    partial void OnMatchChanged(bool value) => _changed();

    partial void OnRuinsChanged(bool value) => _changed();

    [RelayCommand]
    private void Remove() => _remove(this);
}

/// <summary>generation slots and expected prop count for one category.</summary>
public sealed partial class SlotList : ViewModelBase
{
    private readonly Action _changed;

    public SlotList(PropCategory category, string name, Action changed)
    {
        Category = category;
        Name = name;
        _changed = changed;
    }

    public PropCategory Category { get; }

    public string Name { get; }

    public ObservableCollection<SlotRow> Rows { get; } = [];

    /// <summary>e.g. "landmarks (3)": the tab, with the average number of props.</summary>
    [ObservableProperty]
    public partial string Header { get; private set; } = "";

    /// <summary>e.g. "2 to 4 per biome, about 3 on average".</summary>
    [ObservableProperty]
    public partial string Summary { get; private set; } = "";

    public bool IsEmpty => Rows.Count == 0;

    public void Show(IEnumerable<GenerationSlot> slots)
    {
        Rows.Clear();
        foreach (GenerationSlot slot in slots)
        {
            Rows.Add(new SlotRow(slot, OnRowChanged, RemoveRow));
        }
        Refresh();
    }

    public List<GenerationSlot> Slots => Rows.Select(row => row.Slot).ToList();

    /// <summary>new slots start with a 50% chance.</summary>
    [RelayCommand(CanExecute = nameof(CanAdd))]
    private void Add()
    {
        Rows.Add(new SlotRow(new GenerationSlot(50), OnRowChanged, RemoveRow));
        OnRowChanged();
    }

    private bool CanAdd => Rows.Count < GenerationSettings.MaxSlots;

    private void RemoveRow(SlotRow row)
    {
        Rows.Remove(row);
        OnRowChanged();
    }

    private void OnRowChanged()
    {
        Refresh();
        _changed();
    }

    private void Refresh()
    {
        for (int i = 0; i < Rows.Count; i++)
        {
            Rows[i].Label = $"Prop {i + 1}";
        }
        (int always, int atMost, double average) = GenerationSettings.Summarize(Slots);
        string averageText = average.ToString("0.##", CultureInfo.InvariantCulture);
        Summary = atMost == 0 ? "None per biome" : always == atMost ? $"{always} per biome" : $"{always} to {atMost} per biome, about {averageText} on average";
        Header = $"{Name} ({averageText})";
        OnPropertyChanged(nameof(IsEmpty));
        AddCommand.NotifyCanExecuteChanged();
    }
}

/// <summary>a default density to start from (a radio button).</summary>
public sealed partial class DensityChoice(string name, string label, Action<DensityChoice> picked) : ViewModelBase
{
    public string Name { get; } = name;

    public string Label { get; } = label;

    private bool _updating;

    [ObservableProperty]
    public partial bool IsChecked { get; set; }

    /// <summary>custom density is available once the user saves a configuration.</summary>
    [ObservableProperty]
    public partial bool IsAvailable { get; set; } = true;

    /// <summary>select the matching preset without reapplying its settings.</summary>
    public void Show(bool isChecked)
    {
        _updating = true;
        IsChecked = isChecked;
        _updating = false;
    }

    partial void OnIsCheckedChanged(bool value)
    {
        if (value && !_updating)
        {
            picked(this);
        }
    }
}

/// <summary>
/// configures the number of prop slots, the probability of filling each slot and whether the prop must match the
/// biome's theme.
/// </summary>
public sealed partial class GenerationConfigViewModel : ViewModelBase
{
    private Dictionary<PropCategory, List<GenerationSlot>>? _customSlots;

    /// <param name="saveText">the save button, e.g. "save" or "save &amp; create biome".</param>
    public GenerationConfigViewModel(GenerationConfig current, string saveText)
    {
        _customSlots = current.CustomSlots;
        SaveText = saveText;
        ShowAtStart = current.ShowAtStart;
        Densities = [.. GenerationSettings.Presets.Select(p => new DensityChoice(p.Name, p.Label, Pick)),
            new DensityChoice(GenerationSettings.Custom, GenerationSettings.CustomLabel, Pick)];
        Lists =
        [
            new(PropCategory.DistantObjects, "Distant Objects", OnSlotsChanged),
            new(PropCategory.Landmarks, "Landmarks", OnSlotsChanged),
            new(PropCategory.Objects, "Objects", OnSlotsChanged),
            new(PropCategory.DetailObjects, "Detail Objects", OnSlotsChanged),
        ];
        ShowSlots(current.Slots);
    }

    public string SaveText { get; }

    public IReadOnlyList<DensityChoice> Densities { get; }

    public IReadOnlyList<SlotList> Lists { get; }

    [ObservableProperty]
    public partial bool ShowAtStart { get; set; }

    /// <summary>selected density preset or indication of unsaved changes.</summary>
    [ObservableProperty]
    public partial string DensityText { get; private set; } = "";

    /// <summary>shows save as custom density when no saved preset matches the current slots.</summary>
    [ObservableProperty]
    public partial bool IsChanged { get; private set; }

    public bool HasCustomDensity => _customSlots is not null;

    public static string HelpText =>
        "Chance controls how often a prop appears. At 50% you’ll get it in about half your biomes. " +
        "Match theme favors similar props, like frozen trees and rocks. Allow ruins includes structures such as broken walls.";

    public static string SafetyText =>
        "To prevent crashes, PLUMGEN limits high-density grass to one per biome and skips duplicate detail props.";

    /// <summary>current slot configuration.</summary>
    public Dictionary<PropCategory, List<GenerationSlot>> Slots => Lists.ToDictionary(list => list.Category, list => list.Slots);

    /// <summary>matching density preset, or null if the slots differ from all saved presets.</summary>
    public string? MatchingDensity =>
        GenerationSettings.MatchingPreset(Slots) ??
        (_customSlots is not null && GenerationSettings.SameSlots(Slots, _customSlots) ? GenerationSettings.Custom : null);

    /// <summary>saves the current slots as the user's custom density.</summary>
    [RelayCommand]
    private void SaveCustom()
    {
        _customSlots = Slots;
        OnPropertyChanged(nameof(HasCustomDensity));
        OnSlotsChanged();
    }

    /// <summary>persists the selected density across sessions. unmatched settings become the custom density.</summary>
    public GenerationConfig Result()
    {
        if (MatchingDensity is null)
        {
            SaveCustom();
        }
        return new GenerationConfig { Preset = MatchingDensity ?? GenerationSettings.DefaultPreset, CustomSlots = _customSlots, ShowAtStart = ShowAtStart };
    }

    private void Pick(DensityChoice choice)
    {
        ShowSlots(new GenerationConfig { Preset = choice.Name, CustomSlots = _customSlots }.Slots);
    }

    private void ShowSlots(Dictionary<PropCategory, List<GenerationSlot>> slots)
    {
        foreach (SlotList list in Lists)
        {
            list.Show(slots.GetValueOrDefault(list.Category, []));
        }
        OnSlotsChanged();
    }

    // select the matching preset or offer to save a custom density.
    private void OnSlotsChanged()
    {
        string? matching = MatchingDensity;
        foreach (DensityChoice choice in Densities)
        {
            choice.Show(choice.Name == matching);
        }
        IsChanged = matching is null;
        Densities[^1].IsAvailable = _customSlots is not null; // include custom density only after the first save.
        DensityText = matching switch
        {
            null => _customSlots is not null ? "Saving these changes replaces your custom density." : "Saving these changes creates a custom density.",
            GenerationSettings.Custom => "Your own default, saved with 'Save as Custom Density'.",
            _ => GenerationSettings.Preset(matching).Description,
        };
    }
}
