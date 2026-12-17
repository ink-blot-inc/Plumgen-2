using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Plumgen.Core.Validation;

namespace Plumgen.App.BuildBiomes;

/// <summary>one checkbox of the 'validate all biomes' window.</summary>
public sealed partial class OptionChoice : ViewModelBase
{
    private readonly Action _changed;

    public OptionChoice(ValidationOption option, bool isChecked, Action changed)
    {
        Option = option;
        _changed = changed;
        IsChecked = option.IsRequired || isChecked;
    }

    public ValidationOption Option { get; }

    public SettingRow? Multiplier { get; init; }

    public string Label => Option.Label + (Option.IsRequired ? "  (always on)" : "");

    /// <summary>required options can't be unticked.</summary>
    public bool IsEnabled => !Option.IsRequired;

    /// <summary>required options show their description inline. other options show it on hover.</summary>
    public bool ShowsHelp => Option.IsRequired;

    [ObservableProperty]
    public partial bool IsChecked { get; set; }

    partial void OnIsCheckedChanged(bool value) => _changed();
}

/// <summary>groups related validation options and their selection controls.</summary>
public sealed partial class OptionGroup : ViewModelBase
{
    public OptionGroup(string title, IReadOnlyList<OptionChoice> options)
    {
        Title = title;
        Options = options;
        Refresh();
    }

    public string Title { get; }

    public IReadOnlyList<OptionChoice> Options { get; }

    private IEnumerable<OptionChoice> Changeable => Options.Where(option => option.IsEnabled);

    /// <summary>skip the group toggle for required fixes and the standalone multiplier.</summary>
    public bool HasToggle => Changeable.Any(choice => choice.Multiplier is null);

    [ObservableProperty]
    public partial string ToggleText { get; private set; } = "";

    /// <summary>select all unless every option is already selected.</summary>
    [RelayCommand]
    private void Toggle()
    {
        bool tick = !Changeable.All(option => option.IsChecked);
        foreach (OptionChoice option in Changeable)
        {
            option.IsChecked = tick;
        }
    }

    public void Refresh() => ToggleText = Changeable.All(option => option.IsChecked) ? "deselect all" : "select all";
}

/// <summary>
/// options for 'validate all biomes', including advanced settings and reset.
/// </summary>
public sealed partial class ValidateOptionsViewModel : ViewModelBase
{
    private const string HoverHint = "Hover over an option for details. Variety changes only some props, so results can differ each time.";

    private readonly Func<Task<int>> _openAdvanced;
    private readonly List<OptionChoice> _choices;
    private readonly List<OptionGroup> _groups = [];

    /// <param name="ticked">previously selected rules or the default selection.</param>
    /// <param name="advancedChanged">number of nondefault settings.</param>
    /// <param name="openAdvanced">opens advanced settings and returns the updated count.</param>
    /// <param name="vloMultiplier">last multiplier used in this session.</param>
    public ValidateOptionsViewModel(int biomeCount, IReadOnlySet<string> ticked, int advancedChanged, Func<Task<int>> openAdvanced,
        double vloMultiplier = ValidationOptions.DefaultVloMultiplier)
    {
        _openAdvanced = openAdvanced;
        VloMultiplier = new SettingRow(ValidationOptions.VloSize, vloMultiplier);
        VloMultiplier.PropertyChanged += (_, _) => OnPropertyChanged(nameof(CanValidate));
        // require an explicit opt-in each time so repeated validation won't multiply sizes again.
        _choices = ValidationOptions.All.Select(option => option.Key == ValidationOptions.Vlo
            ? new OptionChoice(option, false, OnChanged) { Multiplier = VloMultiplier }
            : new OptionChoice(option, ticked.Contains(option.Key), OnChanged)).ToList();
        Vlo = _choices.Single(choice => choice.Option.Key == ValidationOptions.Vlo);
        string scope = biomeCount == 1 ? "this biome" : $"all {biomeCount} biomes";
        Intro = $"Choose fixes for {scope}. Press Ctrl+Z in the biome editor to undo all fixes together.";
        FixesColumns =
        [
            Groups("Always (prevents crashes)", "Add props (runs first)", Vlo.Option.Group, "Fixes (recommended)"),
            Groups("Fixes (optional)", "Variety (random)", "Density", "If the game crashes", "Risky"),
        ];
        AdvancedText = AdvancedLabel(advancedChanged);
        OnChanged();
    }

    public string Intro { get; }

    public OptionChoice Vlo { get; }

    public SettingRow VloMultiplier { get; }

    public bool CanValidate => !Vlo.IsChecked || VloMultiplier.Value.HasValue;

    /// <summary>two columns of validation options.</summary>
    public IReadOnlyList<IReadOnlyList<OptionGroup>> FixesColumns { get; }

    [ObservableProperty]
    public partial string HelpText { get; private set; } = HoverHint;

    /// <summary>"2 advanced settings changed" (empty: none).</summary>
    [ObservableProperty]
    public partial string AdvancedText { get; private set; }

    /// <summary>shows the description of the option under the pointer.</summary>
    public void ShowHelp(OptionChoice option) => HelpText = $"{option.Option.Label}: {option.Option.Help}";

    /// <summary>selected options, including all mandatory checks.</summary>
    public IReadOnlySet<string> Ticked() =>
        _choices.Where(choice => choice.IsChecked).Select(choice => choice.Option.Key).ToHashSet(StringComparer.Ordinal);

    [RelayCommand]
    private void ResetToDefaults()
    {
        VloMultiplier.Text = Plumgen.Core.Common.PythonText.FormatG(VloMultiplier.Parameter.Default);
        foreach (OptionChoice choice in _choices)
        {
            choice.IsChecked = choice.Option.IsRequired || ValidationOptions.DefaultKeys.Contains(choice.Option.Key);
        }
    }

    [RelayCommand]
    private async Task AdvancedAsync() => AdvancedText = AdvancedLabel(await _openAdvanced());

    private static string AdvancedLabel(int changed) =>
        changed == 0 ? "" : $"{changed} advanced setting{(changed == 1 ? "" : "s")} changed";

    private void OnChanged()
    {
        OnPropertyChanged(nameof(CanValidate));
        foreach (OptionGroup group in _groups)
        {
            group.Refresh();
        }
    }

    private List<OptionGroup> Groups(params string[] titles) => titles.Select(Group).ToList();

    private OptionGroup Group(string title)
    {
        var group = new OptionGroup(title, _choices.Where(choice => choice.Option.Group == title).ToList());
        _groups.Add(group);
        return group;
    }
}
