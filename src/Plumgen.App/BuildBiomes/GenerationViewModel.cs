using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Plumgen.App.Dialogs;
using Plumgen.App.Shell;
using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.Common;
using Plumgen.Core.GameData;
using Plumgen.Core.Generation;
using Plumgen.GameFiles.Settings;

namespace Plumgen.App.BuildBiomes;

/// <summary>generates biomes and adds props from the default model set or the active template.</summary>
public sealed partial class GenerationViewModel : ViewModelBase
{
    private readonly Project _project;
    private readonly StatusBarViewModel _status;
    private readonly IDialogService _dialogs;
    private readonly EditHistory _history;
    private readonly TemplateChoiceViewModel _template;
    private readonly SettingsStore _settings;
    private readonly BiomeGenerator _generator;
    private readonly Func<Biome?> _selectedBiome;
    private readonly Action<Biome> _showBiome;
    private readonly Action<PropCategory> _propsAdded;
    private readonly char _nameLetter;
    private readonly long _nameNumber;
    private int _counter;
    private bool _configShown;

    /// <param name="showBiome">refreshes the list and selects the new biome.</param>
    /// <param name="propsAdded">refreshes the affected category after adding props.</param>
    public GenerationViewModel(Project project, StatusBarViewModel status, IDialogService dialogs, EditHistory history,
        TemplateChoiceViewModel template, SettingsStore settings, PythonRandom random, Func<Biome?> selectedBiome,
        Action<Biome> showBiome, Action<PropCategory> propsAdded)
    {
        _project = project;
        _status = status;
        _dialogs = dialogs;
        _history = history;
        _template = template;
        _settings = settings;
        _generator = new BiomeGenerator(random);
        _selectedBiome = selectedBiome;
        _showBiome = showBiome;
        _propsAdded = propsAdded;
        // group new biomes under a shared session path.
        _nameLetter = random.Choice("ABCDEFGHIJKLMNOPQRSTUVWXYZ".ToCharArray());
        _nameNumber = random.RandInt(1, 99);
        Config = GenerationConfigSetting.Read(settings.Settings);
        template.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TemplateChoiceViewModel.GenerateFromTemplate))
            {
                OnPropertyChanged(nameof(NewBiomeText));
                OnPropertyChanged(nameof(AddText));
            }
        };
    }

    /// <summary>the '+ new biome' settings in use.</summary>
    public GenerationConfig Config { get; private set; }

    /// <summary>
    /// restricts new props to the biome's theme when enabled. otherwise the generator samples the entire category.
    /// </summary>
    [ObservableProperty]
    public partial bool AddMatchesTheme { get; set; } = true;

    public string NewBiomeText => _template.GenerateFromTemplate ? "+ New (Template)" : "+ New Biome";

    public string AddText => _template.GenerateFromTemplate ? "+ Add (Template)" : "+ Add";

    // biome generation

    [RelayCommand]
    private Task NewBiomeAsync() => CreateAsync(1, blendMode: false);

    [RelayCommand]
    private async Task GenerateSeveralAsync()
    {
        if (await _dialogs.AskSeveralBiomesAsync() is { Count: > 0 } choice)
        {
            await CreateAsync(choice.Count, choice.BlendMode);
        }
    }

    /// <summary>'configure generated biomes...': how many props new biomes get.</summary>
    [RelayCommand]
    private async Task ConfigureAsync()
    {
        var editor = new GenerationConfigViewModel(Config, "Save");
        if (await _dialogs.EditGenerationConfigAsync(editor))
        {
            _configShown = true; // skip the first-use prompt if the user already opened the settings.
            UseConfig(editor.Result());
            _status.Show($"New biomes now get {Describe(Config)}.");
        }
    }

    private async Task CreateAsync(int count, bool blendMode)
    {
        if (!await ShowConfigFirstAsync(count) || await _template.LoadAsync() is not { } template)
        {
            return;
        }
        Func<PropCategory, IReadOnlyList<string>> modelsFor = _template.GenerateFromTemplate ? template.ModelsIn : StandardLists.ModelsFor;
        UndoPoint before = _history.Before([]);
        _generator.BlendMode = blendMode;
        Biome? last = null;
        for (int i = 0; i < count; i++)
        {
            last = _generator.Generate(NextName(), Config.Slots, modelsFor, template);
            _project.Biomes.Add(last);
        }
        _generator.BlendMode = false;
        _history.Done(count == 1 ? "New biome" : $"New {count} biomes", before);
        _showBiome(last!); // keep the new biome visible under the current filter.
        _status.Show(count == 1 ? $"Created '{last!.Name}'. Click a prop in panel II to edit it." : $"Created {count} new biomes.");
    }

    // shows generation settings on first use unless disabled. returns false on cancellation.
    private async Task<bool> ShowConfigFirstAsync(int count)
    {
        if (_configShown || !Config.ShowAtStart)
        {
            return true;
        }
        _configShown = true;
        var editor = new GenerationConfigViewModel(Config, count == 1 ? "Save & Create Biome" : $"Save & Create {count} Biomes");
        if (!await _dialogs.EditGenerationConfigAsync(editor))
        {
            return false;
        }
        UseConfig(editor.Result());
        return true;
    }

    private void UseConfig(GenerationConfig config)
    {
        Config = config;
        GenerationConfigSetting.Write(_settings.Settings, config);
        if (!_settings.Save())
        {
            _status.ShowError("These settings are used until PLUMGEN is closed, but couldn't be saved (details in plumgen.log).");
        }
    }

    private string NextName()
    {
        string name;
        do
        {
            _counter++;
            name = $"Biomes/Plumgen2_{_nameLetter}{_nameNumber}/Biome {_counter}";
        }
        while (_project.Biomes.Any(biome => biome.Name == name)); // a loaded preset may already use this name.
        return name;
    }

    private static string Describe(GenerationConfig config) =>
        config.Preset == GenerationSettings.Custom ? "your Custom Density" : $"'{GenerationSettings.Preset(config.Preset).Label}'";

    // adding props

    /// <summary>adds a prop from <paramref name="list"/> to the selected biome or to every biome.</summary>
    public async Task AddAsync(PropListViewModel list, bool everyBiome)
    {
        List<Biome> targets;
        if (everyBiome)
        {
            if (_project.Biomes.Count == 0)
            {
                _status.ShowError("There are no biomes yet. Click '+ New Biome' first.");
                return;
            }
            if (_project.Biomes.Count > 1 && !await _dialogs.ConfirmAsync("Add to Every Biome?",
                    $"Add a new {list.OneProp} to ALL {_project.Biomes.Count} biomes?\n\nPress Ctrl+Z to undo."))
            {
                _status.Show("Nothing added.");
                return;
            }
            targets = [.. _project.Biomes];
        }
        else if (_selectedBiome() is { } biome)
        {
            targets = [biome];
        }
        else
        {
            _status.ShowError($"Select a biome first (or use 'Add to every biome' to add a {list.OneProp} to every biome).");
            return;
        }
        if (await _template.LoadAsync() is not { } template)
        {
            return;
        }

        IReadOnlyList<string> models = _template.GenerateFromTemplate ? template.ModelsIn(list.Category) : StandardLists.ModelsFor(list.Category);
        UndoPoint before = _history.Before(targets);
        AddMode mode = AddMatchesTheme ? AddMode.Match : AddMode.Random;
        int added = targets.Count(biome => _generator.AddProp(biome, list.Category, mode, models, template));
        if (added > 0)
        {
            _history.Done($"Add {list.OneProp}" + (everyBiome ? " to all biomes" : ""), before);
        }
        _propsAdded(list.Category);

        if (added == 0)
        {
            _status.ShowError($"No {list.OneProp} was added: no model of this list is left that {(everyBiome ? "these biomes" : "this biome")} may get " +
                "(detail objects never repeat a model, and get at most one high-density grass).");
        }
        else if (everyBiome)
        {
            _status.Show($"Added a new {list.OneProp} to {added} of {targets.Count} biomes" + (added < targets.Count ? " (the others have every model already)." : "."));
        }
        else
        {
            _status.Show($"Added a new {list.OneProp} to '{targets[0].Name}'.");
        }
    }
}
