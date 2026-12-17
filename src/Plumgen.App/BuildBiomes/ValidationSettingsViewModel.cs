using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Plumgen.Core.Common;
using Plumgen.Core.Validation;

namespace Plumgen.App.BuildBiomes;

/// <summary>numeric validation setting with its default value for reference.</summary>
public sealed partial class SettingRow : ViewModelBase
{
    public SettingRow(ValidationParameter parameter, double value)
    {
        Parameter = parameter;
        Label = new string('⚠', parameter.Danger) + (parameter.Danger > 0 ? " " : "") + parameter.Label;
        Text = PythonText.FormatG(value);
    }

    public ValidationParameter Parameter { get; }

    /// <summary>one warning symbol indicates crash risk. two indicate a high risk.</summary>
    public string Label { get; }

    public bool IsDangerous => Parameter.Danger > 0;

    public string DefaultText => $"default {PythonText.FormatG(Parameter.Default)}{(Parameter.Percentage ? "%" : "")}";

    [ObservableProperty]
    public partial string Text { get; set; }

    /// <summary>parsed value if it falls within the allowed range.</summary>
    public double? Value =>
        double.TryParse(Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
        && value >= Parameter.Low && value <= Parameter.High ? value : null;
}

/// <summary>a heading and its settings, in one column.</summary>
public sealed record SettingSection(string Heading, IReadOnlyList<SettingRow> Rows);

/// <summary>
/// edits validation thresholds and probabilities. reset fills in defaults, and save commits them to
/// <see cref="Result"/>.
/// </summary>
public sealed partial class ValidationSettingsViewModel : ViewModelBase
{
    private static readonly string[][] FixesLayout =
    [
        ["add_trees", "add_grass", "add_flowers", "improved_grass", "underwater", "upright", "fix_oversized",
         "crash_prone", "increase_density", "constrain", "bigger_small_trees", "giant_trees"],
        ["tree_variety", "grass_variety", "ruins_variety", "leaning"],
    ];

    private readonly List<SettingRow> _rows = [];

    public ValidationSettingsViewModel(ValidationSettings current)
    {
        Columns = FixesLayout.Select(column => (IReadOnlyList<SettingSection>)column.Select(option =>
        {
            var rows = ValidationSettings.Parameters.Where(p => p.Option == option)
                .Select(p => new SettingRow(p, current[p.Key])).ToList();
            _rows.AddRange(rows);
            return new SettingSection(OptionLabel(option), rows);
        }).ToList()).ToList();
    }

    public IReadOnlyList<IReadOnlyList<SettingSection>> Columns { get; }

    /// <summary>validation error for the current input, or an empty string when all values are valid.</summary>
    [ObservableProperty]
    public partial string ErrorText { get; private set; } = "";

    /// <summary>the row to fix (the window puts the cursor in its box).</summary>
    [ObservableProperty]
    public partial SettingRow? InvalidRow { get; private set; }

    /// <summary>returns null and sets <see cref="ErrorText"/> if any value is invalid or out of range.</summary>
    public ValidationSettings? Result()
    {
        foreach (SettingRow row in _rows)
        {
            if (row.Value is null)
            {
                ValidationParameter p = row.Parameter;
                ErrorText = $"{OptionLabel(p.Option)}: {p.Label} must be a number from {PythonText.FormatG(p.Low)} to {PythonText.FormatG(p.High)}.";
                InvalidRow = row;
                return null;
            }
        }
        ErrorText = "";
        InvalidRow = null;
        return new ValidationSettings(_rows.ToDictionary(row => row.Parameter.Key, row => row.Value!.Value));
    }

    [RelayCommand]
    private void ResetToDefaults()
    {
        foreach (SettingRow row in _rows)
        {
            row.Text = PythonText.FormatG(row.Parameter.Default);
        }
    }

    private static string OptionLabel(string option) =>
        option == "constrain" ? "Constrain (if the game crashes, all 4 categories)" : ValidationOptions.Find(option)?.Label ?? option;
}
