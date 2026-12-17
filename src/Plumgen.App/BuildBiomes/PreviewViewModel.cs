using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Plumgen.App.Dialogs;
using Plumgen.Core.Biomes;
using Plumgen.Core.Preview;

namespace Plumgen.App.BuildBiomes;

/// <summary>highlights the selected prop in both views and dims the others.</summary>
public sealed record PreviewHighlight(PropCategory Category, int Index);

/// <summary>
/// one category in the vanilla comparison chart, with its label, reference distribution and current value.
/// </summary>
/// <param name="VanillaAmounts">the vanilla biomes' amounts above 0, smallest first.</param>
/// <param name="Amount">this biome's amount (null: no biome).</param>
public sealed record ComparisonRow(string Title, string Description, IReadOnlyList<double> VanillaAmounts, double? Amount);

/// <summary>
/// displays prop positions, heights, estimated rendering cost and density relative to vanilla biomes.
/// </summary>
public sealed partial class PreviewViewModel : ViewModelBase
{
    /// <summary>width of the detail inset in metres. the game renders these props only at close range.</summary>
    public const double DetailExtent = 20;

    /// <summary>available map widths in metres.</summary>
    public static IReadOnlyList<double> ZoomLevels { get; } = [30, 60, 120, 240, 480, 960];

    private const int GridCells = 120; // a fixed cell count keeps sampling cost independent of zoom.
    private const int WarningLines = 4;
    private static readonly PropCategory[] MapLists = [PropCategory.DistantObjects, PropCategory.Landmarks, PropCategory.Objects];

    private readonly PreviewReference _reference;
    private readonly IDialogService _dialogs;
    private readonly Action<PropCategory, int> _selectProp;
    private readonly Action _coloursChanged;
    private Biome? _biome;
    private List<string> _details = [];

    /// <param name="selectProp">selects a prop in panel 2 (a click on its bar in the side view).</param>
    /// <param name="coloursChanged">called when 'colour biomes' or 'ignore detail warnings' changes.</param>
    public PreviewViewModel(PreviewReference reference, IDialogService dialogs, Action<PropCategory, int> selectProp, Action coloursChanged)
    {
        _reference = reference;
        _dialogs = dialogs;
        _selectProp = selectProp;
        _coloursChanged = coloursChanged;
        ComparisonIntro = $"How dense the selected biome is, compared with the game's own {reference.VanillaBiomes.Count} biomes " +
            "(the ones planets use as their ground).";
        Show(null, null);
    }

    // options (panel 1's colours)

    /// <summary>'colour biomes': panel 1 shows each biome's rating as its colour.</summary>
    [ObservableProperty]
    public partial bool ColourBiomes { get; set; } = true;

    /// <summary>
    /// excludes detail warnings from the colour rating. detail objects still contribute to the load estimate.
    /// </summary>
    [ObservableProperty]
    public partial bool IgnoreDetailWarnings { get; set; }

    partial void OnColourBiomesChanged(bool value) => _coloursChanged();

    partial void OnIgnoreDetailWarningsChanged(bool value)
    {
        _coloursChanged();
        Show(_biome, Highlight);
    }

    /// <summary>colour rating for the biome list, or null when colouring is disabled.</summary>
    public RatingLevel? LevelOf(Biome biome) => ColourBiomes ? BiomeRating.Rate(biome, _reference, IgnoreDetailWarnings).Level : null;

    // the map

    /// <summary>"biome: (name)  ·  normal: 0 warnings, 1.0× load".</summary>
    [ObservableProperty]
    public partial string BiomeText { get; private set; } = "";

    [ObservableProperty]
    public partial MapResult? Map { get; private set; }

    /// <summary>the close-up of detail objects.</summary>
    [ObservableProperty]
    public partial MapResult? Detail { get; private set; }

    [ObservableProperty]
    public partial PreviewHighlight? Highlight { get; private set; }

    /// <summary>the map's width (metres).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ExtentText))]
    [NotifyCanExecuteChangedFor(nameof(ZoomInCommand), nameof(ZoomOutCommand))]
    public partial double Extent { get; private set; } = 120;

    public string ExtentText => $"{Extent.ToString(CultureInfo.InvariantCulture)} m wide";

    /// <summary>how tall each prop can be (the side view).</summary>
    [ObservableProperty]
    public partial IReadOnlyList<PropHeight> Heights { get; private set; } = [];

    /// <summary>height gap above the 95th percentile for vanilla biomes, or null if none qualifies.</summary>
    [ObservableProperty]
    public partial ScaleGap? Gap { get; private set; }

    /// <summary>the legend: how many props of each list stand on the map, e.g. "landmarks: 216".</summary>
    public ObservableCollection<string> Counts { get; } = ["", "", "", ""];

    /// <summary>context for the detail inset, selection or hovered height bar.</summary>
    [ObservableProperty]
    public partial string Note { get; private set; } = "";

    [ObservableProperty]
    public partial string PerformanceText { get; private set; } = "";

    /// <summary>short warnings, one per line (at most 4).</summary>
    [ObservableProperty]
    public partial string WarningsText { get; private set; } = "";

    [ObservableProperty]
    public partial bool HasHeavyProps { get; private set; }

    /// <summary>"details: 2 warnings, how this map is made..." (empty without a biome).</summary>
    [ObservableProperty]
    public partial string DetailsText { get; private set; } = "";

    // vs vanilla

    public string ComparisonIntro { get; }

    public ObservableCollection<ComparisonRow> Comparison { get; } = [];

    /// <summary>"most like (vanilla): lush/lushobjectsfull, ...".</summary>
    [ObservableProperty]
    public partial string ClosestText { get; private set; } = "";

    // showing a biome

    /// <summary>shows <paramref name="biome"/> (null: none), with <paramref name="highlight"/> drawn bright.</summary>
    public void Show(Biome? biome, PreviewHighlight? highlight)
    {
        _biome = biome;
        Highlight = highlight;
        if (biome is null)
        {
            BiomeText = "Select a biome in panel 1 to preview it.";
            Map = Detail = null;
            Heights = [];
            Gap = null;
            for (int i = 0; i < Counts.Count; i++)
            {
                Counts[i] = "";
            }
            PerformanceText = WarningsText = DetailsText = ClosestText = "";
            HasHeavyProps = false;
            _details = [];
            ShowComparison(null);
            ShowNote();
            return;
        }

        Rating rating = BiomeRating.Rate(biome, _reference, IgnoreDetailWarnings);
        int ignored = IgnoreDetailWarnings ? BiomeRating.Rate(biome, _reference).Warnings - rating.Warnings : 0;
        BiomeText = $"Biome: {biome.Name}  ·  {BiomeRating.NameOf(rating.Level)}: {rating.Warnings} warning{(rating.Warnings != 1 ? "s" : "")}" +
            $"{(ignored > 0 ? $" (+{ignored} detail, ignored)" : "")}, {N1(rating.LoadRatio)}× load";

        Map = SimulateMap(biome);
        Detail = BiomeMap.Simulate(biome, _reference, DetailExtent, [PropCategory.DetailObjects], 0.2);
        ShowCounts();
        ShowPerformanceAndWarnings(biome, Map);
        ShowComparison(biome);
        ShowNote();
    }

    /// <summary>update highlighting without resampling the map.</summary>
    public void HighlightProp(PreviewHighlight? highlight)
    {
        Highlight = highlight;
        ShowNote();
    }

    private MapResult SimulateMap(Biome biome) => BiomeMap.Simulate(biome, _reference, Extent, MapLists, Extent / GridCells);

    private void ShowCounts()
    {
        foreach (PropCategory category in Enum.GetValues<PropCategory>())
        {
            MapResult? map = category == PropCategory.DetailObjects ? Detail : Map;
            Counts[(int)category] = $"{VanillaComparison.NameOf(category)}: {map?.Counts.GetValueOrDefault(category) ?? 0}";
        }
    }

    private void ShowPerformanceAndWarnings(Biome biome, MapResult map)
    {
        LoadComparison? load = BiomeRating.CompareLoad(BiomePerformance.Load(biome, _reference), _reference);
        PerformanceText = $"Performance (estimate): {load?.Words}" +
            (load?.Ratio is { } ratio and not 0 ? $", {N1(ratio)}× a typical vanilla biome" : "") +
            " (props/triangles drawn near player).";

        IReadOnlyList<HeavyProp> heavy = BiomePerformance.HeavyProps(biome, _reference);
        var notes = map.Notes.ToList();
        if (map.Sample < 1)
        {
            notes.Add($"Showing a {Percent(map.Sample)} sample to keep the preview responsive.");
        }
        Heights = BiomePerformance.PropHeights(biome, _reference);
        ScaleGap? gap = BiomePerformance.ScaleGap(Heights);
        (double? share, bool warn) = gap is null ? (null, false) : BiomeRating.CompareScaleGap(gap.Ratio, _reference);
        Gap = warn ? gap : null;
        string gapText = "";
        if (Gap is { } shown)
        {
            // informational only. this does not affect the rating.
            notes.Insert(0, $"↕ Scale gap: nothing {N1(shown.Below)}-{N0(shown.Above)} m tall");
            gapText = share is { } percent
                ? $"Scale gap: no prop between {N1(shown.Below)} m ({shown.BelowName}) and {N1(shown.Above)} m ({shown.AboveName}) tall, a " +
                  $"{N0(shown.Ratio)}× jump: bigger than in {N0(percent)}% of vanilla biomes. In game this can look odd " +
                  "(e.g. giant trees over tiny grass): props in between (bushes, rocks, small trees) help."
                : $"Scale gap: no prop between {N1(shown.Below)} m and {N1(shown.Above)} m tall.";
        }

        List<string> lines = [.. heavy.Select(h => "⚠ " + h.Short), .. Gap is not null ? notes.Take(1) : []];
        if (lines.Count == 0)
        {
            lines = notes.Count > 0 ? notes : ["No heavy props."];
        }
        if (lines.Count > WarningLines) // additional warnings appear in the details view.
        {
            lines = [.. lines.Take(WarningLines - 1), $"+{lines.Count - WarningLines + 1} more (see details)"];
        }
        WarningsText = string.Join("\n", lines);
        HasHeavyProps = heavy.Count > 0;
        _details = [.. heavy.Select(h => h.Full), .. Gap is not null ? [gapText, .. notes.Skip(1)] : notes];
        DetailsText = heavy.Count > 0
            ? $"Details: {heavy.Count} warning{(heavy.Count != 1 ? "s" : "")}, how this map is made..."
            : "How this map is made...";
    }

    private void ShowComparison(Biome? biome)
    {
        IReadOnlyDictionary<PropCategory, ListDensity>? compared = biome is null ? null : VanillaComparison.Compare(biome, _reference);
        Comparison.Clear();
        foreach (PropCategory category in Enum.GetValues<PropCategory>())
        {
            List<double> vanilla = VanillaComparison.VanillaAmounts(category, _reference).Where(value => value > 0).ToList();
            if (compared is null)
            {
                Comparison.Add(new ComparisonRow(VanillaComparison.NameOf(category), "", vanilla, null));
                continue;
            }
            ListDensity density = compared[category];
            Comparison.Add(new ComparisonRow(
                $"{VanillaComparison.NameOf(category)}  ·  {density.Count} prop{(density.Count != 1 ? "s" : "")}",
                VanillaComparison.Describe(category, density, _reference), vanilla, density.Amount));
        }
        IReadOnlyList<string> closest = biome is null ? [] : VanillaComparison.Closest(biome, _reference);
        ClosestText = closest.Count > 0 ? "Most like (vanilla): " + string.Join(", ", closest) : "";
    }

    private void ShowNote()
    {
        if (Highlight is not { } highlight || Map is null)
        {
            Note = $"Square: detail objects, {DetailExtent.ToString(CultureInfo.InvariantCulture)} m\nSide view: hover/click a bar";
            return;
        }
        bool detail = highlight.Category == PropCategory.DetailObjects;
        int count = (detail ? Detail : Map)?.Dots.Count(dot => dot.Category == highlight.Category && dot.Index == highlight.Index) ?? 0;
        string name = _biome is null ? "" : BiomePerformance.ShortName(_biome.PropsIn(highlight.Category)[highlight.Index].ModelPath);
        Note = $"Selected: {name}\n{(count > 0 ? count.ToString(CultureInfo.InvariantCulture) : "none")} {(detail ? "in the close-up (left)" : "on the map")}";
    }

    // the side view

    /// <summary>shows the name of the prop under the pointer in the side view.</summary>
    public void Hover(PropHeight? column)
    {
        if (column is null)
        {
            ShowNote();
            return;
        }
        string size = column.High - column.Low < 0.05 ? $"{N1(column.Low)} m tall" : $"{N1(column.Low)}-{N1(column.High)} m tall";
        Note = $"{column.Name}\n{size}{(column.Known ? "" : " (a guess)")}";
    }

    /// <summary>selects the prop represented by the clicked height bar.</summary>
    public void Pick(PropHeight column) => _selectProp(column.Category, column.Index);

    // zoom, details

    [RelayCommand(CanExecute = nameof(CanZoomIn))]
    private void ZoomIn() => Zoom(-1);

    [RelayCommand(CanExecute = nameof(CanZoomOut))]
    private void ZoomOut() => Zoom(+1);

    private bool CanZoomIn => Extent > ZoomLevels[0];

    private bool CanZoomOut => Extent < ZoomLevels[^1];

    /// <summary>+1 = wider, -1 = closer (e.g. the mouse wheel).</summary>
    public void Zoom(int step)
    {
        int index = ZoomLevels.ToList().IndexOf(Extent) + step;
        if (index < 0 || index >= ZoomLevels.Count)
        {
            return;
        }
        Extent = ZoomLevels[index];
        if (_biome is not null)
        {
            Map = SimulateMap(_biome);
            ShowCounts();
            ShowNote();
        }
    }

    [RelayCommand]
    private Task ShowDetailsAsync()
    {
        var lines = new List<string>();
        if (_details.Count > 0)
        {
            lines.AddRange(["WARNINGS AND NOTES", "", .. _details.Select(text => "• " + text), ""]);
        }
        string extent = Extent.ToString(CultureInfo.InvariantCulture);
        lines.AddRange(
        [
            "HOW THIS MAP IS MADE", "",
            $"The map shows {extent} × {extent} m of flat ground with the player in the center. Zoom with the mouse wheel or the + and − buttons. " +
            "The smaller square shows detail objects up close across 20 × 20 m.",
            "",
            "Each dot represents a prop. Its width depends on the model and a random scale between MinScale and MaxScale. " +
            "Outlines show the spread of large props such as tree crowns.",
            "",
            "PLACEMENT AND COVERAGE", "",
            "Props with the same patch placement share a pattern. Coverage controls how much ground each prop can use. " +
            "For example, if trees have 20% coverage and grass has 60%, the trees can grow within a smaller part of the same grassy patches. " +
            "FlatDensity controls how many props appear per square metre within that area.",
            "",
            "PatchSize sets the size of each patch. For clustered placements, multiply PatchSize by RegionScale to estimate the width of a cluster. " +
            "For example, JAMESPATCH groups 2 m patches into regions about 80 m across. Zoom out to see the pattern.",
            "",
            "The preview uses its own random layout. In the game, slopes, altitude and terrain also affect where props appear.",
            "",
            "SIDE VIEW", "",
            "The bars show props from tallest to shortest. The solid part marks minimum height and the outline marks maximum height. " +
            "The white figure is 1.8 m tall. The scale compresses heights above 40 m. Hover over a bar for the prop name or click to select it.",
            "",
            "Red dashed lines mark a gap in prop heights larger than those in 95% of vanilla biomes. Try adding mid-sized props to fill the gap.",
            "",
            "PERFORMANCE", "",
            "The estimate compares nearby prop density and model triangle counts with a typical vanilla biome. " +
            "A value of 1.5× means about 50% more drawing work. Actual frame rates depend on your hardware.",
            "",
            "PLUMGEN flags props at ten times the highest density for that model in vanilla biomes. " +
            "For models with lights or particle effects, the warning appears above five times the vanilla maximum.",
        ]);
        return _dialogs.TellAsync("Biome Preview: Details", string.Join("\n", lines));
    }

    private static string Percent(double share) => N0(share * 100) + "%";

    // use a decimal point regardless of the system locale.
    private static string N1(double value) => value.ToString("F1", CultureInfo.InvariantCulture);

    private static string N0(double value) => value.ToString("F0", CultureInfo.InvariantCulture);
}
