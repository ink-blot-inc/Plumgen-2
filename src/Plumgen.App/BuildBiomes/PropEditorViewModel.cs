using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Plumgen.App.Shell;
using Plumgen.Core.Biomes;
using Plumgen.Core.Editing;

namespace Plumgen.App.BuildBiomes;

/// <summary>
/// edits the selected prop's attributes, model and placement. enter or save commits a typed value, and the arrow keys
/// adjust it by one step.
/// </summary>
public sealed partial class PropEditorViewModel : ViewModelBase
{
    private readonly StatusBarViewModel _status;
    private readonly Action<PropCategory, int> _propChanged;
    private readonly EditHistory _history;
    private PickLists _pickLists = PickLists.Standard;
    private Biome? _biome;
    private PropCategory _category;
    private int _index;

    /// <param name="propChanged">called after the prop changed: (list, position) of the changed prop.</param>
    public PropEditorViewModel(StatusBarViewModel status, EditHistory history, Action<PropCategory, int> propChanged)
    {
        _status = status;
        _history = history;
        _propChanged = propChanged;
        Models = new ModelPickerViewModel(UseModel);
        Placements = new PlacementPickerViewModel(UsePlacement);
        Suggestions = new SuggestionPickerViewModel(UseSuggestion);
    }

    public ObservableCollection<AttributeRow> Attributes { get; } = [];

    public ModelPickerViewModel Models { get; }

    public PlacementPickerViewModel Placements { get; }

    public SuggestionPickerViewModel Suggestions { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Description), nameof(KindHint), nameof(CanType), nameof(EditingWhat))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(NudgeUpCommand), nameof(NudgeDownCommand))]
    public partial AttributeRow? SelectedAttribute { get; set; }

    /// <summary>the text in the value box.</summary>
    [ObservableProperty]
    public partial string EditText { get; set; } = "";

    public bool HasProp => _biome is not null;

    /// <summary>whether the value accepts text input. filename and placement use pickers.</summary>
    public bool CanType => SelectedAttribute?.Attribute.IsTyped == true;

    public string Description => SelectedAttribute?.Attribute.Description ?? "Select an attribute in panel III to see what it does and change it.";

    public string KindHint => SelectedAttribute is null ? "" : $"Value: {SelectedAttribute.Attribute.KindHint}";

    /// <summary>display label combining the model and selected attribute.</summary>
    public string EditingWhat => SelectedProp is not { } prop
        ? "No prop selected"
        : SelectedAttribute is null ? ModelNames.Short(prop.ModelPath) : $"{ModelNames.Short(prop.ModelPath)}  ›  {SelectedAttribute.Name}";

    private Prop? SelectedProp => _biome?.PropsIn(_category)[_index];

    /// <summary>the prop shown (null if none).</summary>
    public Prop? Prop => SelectedProp;

    /// <summary>the list of the prop shown (null if none).</summary>
    public PropCategory? Category => _biome is null ? null : _category;

    /// <summary>shows prop <paramref name="index"/> of <paramref name="biome"/>'s list.</summary>
    public void Show(Biome biome, PropCategory category, int index)
    {
        // preserve the attribute selection across props for comparison.
        int selectedPosition = SelectedAttribute is null ? -1 : Attributes.IndexOf(SelectedAttribute);
        _biome = biome;
        _category = category;
        _index = index;

        Prop prop = biome.PropsIn(category)[index];
        Attributes.Clear();
        foreach (PropAttribute attribute in PropAttribute.All)
        {
            Attributes.Add(new AttributeRow(attribute, attribute.ValueText(prop)));
        }
        SelectedAttribute = selectedPosition >= 0 ? Attributes[selectedPosition] : null;
        ShowPickers(prop);
        OnPropertyChanged(nameof(HasProp));
        OnPropertyChanged(nameof(EditingWhat));
    }

    /// <summary>clears the editor when no prop is selected.</summary>
    public void Clear()
    {
        _biome = null;
        Attributes.Clear();
        SelectedAttribute = null;
        EditText = "";
        Models.Clear();
        Placements.HasProp = false;
        Suggestions.Clear();
        OnPropertyChanged(nameof(HasProp));
        OnPropertyChanged(nameof(EditingWhat));
    }

    /// <summary>switches the models and placement lists to <paramref name="lists"/> (standard, or a template's).</summary>
    public void UsePickLists(PickLists lists)
    {
        _pickLists = lists;
        if (SelectedProp is { } prop)
        {
            ShowPickers(prop);
        }
        else
        {
            Placements.Show(lists.Placements, Placements.SelectedPlacement, IsFromTemplate);
        }
    }

    private bool IsFromTemplate => _pickLists.Source.Length > 0;

    private void ShowPickers(Prop prop)
    {
        Models.Show(_pickLists.ModelsFor(_category), prop.ModelPath, IsFromTemplate);
        Placements.Show(_pickLists.Placements, prop.Placement, IsFromTemplate);
        Placements.HasProp = true;
        Suggestions.Show(prop);
    }

    partial void OnSelectedAttributeChanged(AttributeRow? value) => EditText = value?.Value ?? "";

    // changing the prop

    [RelayCommand(CanExecute = nameof(CanType))]
    private void Save()
    {
        if (SelectedAttribute is not { } row || SelectedProp is not { } prop)
        {
            return;
        }
        AttributeEdit edit = row.Attribute.Apply(prop, EditText);
        if (edit.Changed is null)
        {
            _status.ShowError(edit.Error ?? "That value can't be used.");
            return;
        }
        Replace(edit.Changed, $"Edit {row.Name}", $"Saved {row.Name} = {row.Attribute.ValueText(edit.Changed)} on {ModelNames.Short(edit.Changed.ModelPath)}.");
        // keep the trailing decimal in 2.0 so the arrow keys continue to step by 0.1.
        EditText = edit.BoxText ?? EditText;
    }

    [RelayCommand(CanExecute = nameof(CanType))]
    private void NudgeUp() => Nudge(ValueNudge.Up(EditText));

    [RelayCommand(CanExecute = nameof(CanType))]
    private void NudgeDown() => Nudge(ValueNudge.Down(EditText));

    private void Nudge(NudgeResult result)
    {
        if (result.NewText is not null)
        {
            EditText = result.NewText;
        }
        else
        {
            _status.ShowError(result.Explanation ?? "");
        }
    }

    private void UseModel(string modelPath)
    {
        if (SelectedProp is { } prop)
        {
            Replace(prop with { ModelPath = modelPath }, "Change model", $"Model changed to {ModelNames.Short(modelPath)}.");
        }
    }

    private void UsePlacement(string placement)
    {
        if (SelectedProp is { } prop)
        {
            Replace(prop with { Placement = placement }, "Change placement", $"Placement changed to {placement}.");
        }
    }

    private void UseSuggestion(SuggestionRow suggestion)
    {
        if (SelectedProp is { } prop)
        {
            Replace(SuggestedProps.Use(prop, suggestion.Prop), "Replace prop with suggestion",
                $"Replaced the prop with suggestion #{suggestion.Number} ({ModelNames.Short(suggestion.Prop.ModelPath)}).");
        }
    }

    // record the replacement as a single undo step and refresh all affected panels.
    private void Replace(Prop changed, string undoDescription, string message)
    {
        if (_biome is null)
        {
            return;
        }
        UndoPoint before = _history.Before(_biome);
        _biome.PropsIn(_category)[_index] = changed;
        _history.Done(undoDescription, before);
        foreach (AttributeRow row in Attributes)
        {
            row.Value = row.Attribute.ValueText(changed);
        }
        EditText = SelectedAttribute?.Value ?? "";
        ShowPickers(changed);
        _propChanged(_category, _index);
        OnPropertyChanged(nameof(EditingWhat));
        _status.Show(message);
    }
}
