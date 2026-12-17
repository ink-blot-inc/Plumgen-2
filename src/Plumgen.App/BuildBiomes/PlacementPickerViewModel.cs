using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Plumgen.Core.GameData;

namespace Plumgen.App.BuildBiomes;

/// <summary>
/// previews the selected spawn pattern. double-click or use selected placement applies it to the prop.
/// </summary>
public sealed partial class PlacementPickerViewModel : ViewModelBase
{
    private readonly Action<string> _use;

    /// <param name="use">gives the selected prop the chosen placement.</param>
    public PlacementPickerViewModel(Action<string> use)
    {
        _use = use;
        Show(PickLists.Standard.Placements, currentPlacement: null, fromTemplate: false);
    }

    public ObservableCollection<string> Placements { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Info))]
    [NotifyCanExecuteChangedFor(nameof(UseCommand))]
    public partial string? SelectedPlacement { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UseCommand))]
    public partial bool HasProp { get; set; }

    /// <summary>"placement (spawn pattern)" or "placement (from template)".</summary>
    [ObservableProperty]
    public partial string Title { get; private set; } = "";

    /// <summary>spawn pattern details from the game's density list.</summary>
    public string Info => SelectedPlacement switch
    {
        null => "Click a placement to see what it does.",
        _ when StandardLists.SettingsOf(SelectedPlacement) is { } settings => $"{SelectedPlacement}:\n{settings.Describe()}",
        _ => $"{SelectedPlacement}:\nThe game doesn't know this placement, so props using it spawn nothing (like the X versions, " +
             "e.g. FORESTX). Only another mod's own SPAWNDENSITYLIST.MBIN could add it.",
    };

    /// <summary>shows <paramref name="placements"/> and selects <paramref name="currentPlacement"/> (if it's in the list).</summary>
    public void Show(IReadOnlyList<string> placements, string? currentPlacement, bool fromTemplate)
    {
        if (!Placements.SequenceEqual(placements))
        {
            Placements.Clear();
            foreach (string placement in placements)
            {
                Placements.Add(placement);
            }
        }
        SelectedPlacement = currentPlacement is not null && Placements.Contains(currentPlacement) ? currentPlacement : null;
        Title = fromTemplate ? "Placement (from template)" : "Placement (spawn pattern)";
    }

    private bool CanUse => HasProp && SelectedPlacement is not null;

    [RelayCommand(CanExecute = nameof(CanUse))]
    private void Use()
    {
        if (SelectedPlacement is { } placement)
        {
            _use(placement);
        }
    }
}
