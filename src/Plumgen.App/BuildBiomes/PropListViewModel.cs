using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Plumgen.Core.Biomes;

namespace Plumgen.App.BuildBiomes;

/// <summary>one of the 4 prop lists in panel 2 (distant objects, landmarks, objects or detail objects).</summary>
public sealed partial class PropListViewModel : ViewModelBase
{
    private readonly Action<PropListViewModel, PropRow> _selected;
    private readonly Func<PropListViewModel, bool, Task> _add;

    /// <param name="selected">reports a selection in this list.</param>
    /// <param name="oneProp">singular category label.</param>
    /// <param name="add">pass true to add to every biome or false for the selected biome.</param>
    public PropListViewModel(PropCategory category, string title, string oneProp, string hint, Action<PropListViewModel, PropRow> selected,
        Func<PropListViewModel, bool, Task> add)
    {
        _add = add;
        Category = category;
        Title = title;
        OneProp = oneProp;
        Hint = hint;
        _selected = selected;
    }

    public PropCategory Category { get; }

    /// <summary>e.g. "landmarks".</summary>
    public string Title { get; }

    /// <summary>e.g. "landmark".</summary>
    public string OneProp { get; }

    /// <summary>what goes in this list, e.g. "large props: trees, big rocks, buildings".</summary>
    public string Hint { get; }

    public ObservableCollection<PropRow> Rows { get; } = [];

    [ObservableProperty]
    public partial PropRow? SelectedRow { get; set; }

    /// <summary>"landmarks (3)".</summary>
    public string Header => $"{Title} ({Rows.Count})";

    /// <summary>shows <paramref name="biome"/>'s props of this list (none if null).</summary>
    public void Show(Biome? biome)
    {
        SelectedRow = null;
        Rows.Clear();
        if (biome is not null)
        {
            List<Prop> props = biome.PropsIn(Category);
            for (int i = 0; i < props.Count; i++)
            {
                Rows.Add(new PropRow(i, props[i]));
            }
        }
        OnPropertyChanged(nameof(Header));
    }

    /// <summary>updates the edited row in place to preserve selection.</summary>
    public void Update(int index, Prop prop) => Rows[index].Prop = prop;

    /// <summary>'+ add': a new prop in the selected biome.</summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private Task AddAsync() => _add(this, false);

    /// <summary>'add to every biome': a new prop in every biome.</summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private Task AddToAllAsync() => _add(this, true);

    // ignore selection changes caused by clearing the list.
    partial void OnSelectedRowChanged(PropRow? value)
    {
        if (value is not null)
        {
            _selected(this, value);
        }
    }
}
