using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Plumgen.App.BuildBiomes;

/// <summary>model available for selection.</summary>
/// <param name="Path">full model path in the game archives.</param>
public sealed record ModelChoice(string Path)
{
    /// <summary>e.g. "barren / rocks / largerock".</summary>
    public string Label { get; } = ModelNames.ForList(Path);
}

/// <summary>
/// lists models compatible with the selected prop's category. changing the model preserves the prop's other
/// attributes.
/// </summary>
public sealed partial class ModelPickerViewModel : ViewModelBase
{
    private readonly Action<string> _use;
    private IReadOnlyList<string>? _shownPaths;

    /// <param name="use">applies the chosen model path to the selected prop.</param>
    public ModelPickerViewModel(Action<string> use)
    {
        _use = use;
    }

    public ObservableCollection<ModelChoice> Models { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UseCommand))]
    public partial ModelChoice? SelectedModel { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UseCommand))]
    public partial bool HasProp { get; private set; }

    /// <summary>"models" or "models (from template)".</summary>
    [ObservableProperty]
    public partial string Title { get; private set; } = "Models";

    /// <summary>shows <paramref name="paths"/> and selects the prop's current model (if it's in the list).</summary>
    public void Show(IReadOnlyList<string> paths, string currentPath, bool fromTemplate)
    {
        if (!ReferenceEquals(paths, _shownPaths))
        {
            // rebuilding the list resets its scroll position. reuse it while the model choices are unchanged.
            Models.Clear();
            foreach (string path in paths)
            {
                Models.Add(new ModelChoice(path));
            }
            _shownPaths = paths;
        }
        SelectedModel = Models.FirstOrDefault(model => model.Path == currentPath);
        HasProp = true;
        Title = fromTemplate ? "Models (from template)" : "Models";
    }

    /// <summary>clears the model list when no prop is selected.</summary>
    public void Clear()
    {
        Models.Clear();
        _shownPaths = null;
        SelectedModel = null;
        HasProp = false;
    }

    private bool CanUse => HasProp && SelectedModel is not null;

    [RelayCommand(CanExecute = nameof(CanUse))]
    private void Use()
    {
        if (SelectedModel is { } model)
        {
            _use(model.Path);
        }
    }
}
