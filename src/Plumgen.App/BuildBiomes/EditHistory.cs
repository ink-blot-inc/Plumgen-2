using Plumgen.Core;
using Plumgen.Core.Biomes;
using Plumgen.Core.Editing;

namespace Plumgen.App.BuildBiomes;

/// <summary>editor selection to restore on undo or redo.</summary>
/// <param name="Attribute">name of the selected attribute.</param>
public sealed record EditorSelection(Biome? Biome, PropCategory? Category, int? PropIndex, string? Attribute)
{
    public static EditorSelection Nothing { get; } = new(null, null, null, null);
}

/// <summary>the state before a change: <see cref="EditHistory.Before(Biome)"/> takes it, <see cref="EditHistory.Done"/> records it.</summary>
public sealed record UndoPoint(ProjectSnapshot Snapshot, EditorSelection Selection);

/// <summary>
/// tracks edits and the current selection. capture the affected biomes before making a change, then record the undo
/// step once the edit succeeds.
/// </summary>
public sealed class EditHistory(Project project)
{
    private Func<EditorSelection> _currentSelection = () => EditorSelection.Nothing;

    /// <summary>history entries used for undo and redo labels and change notifications.</summary>
    public UndoHistory<EditorSelection> Steps { get; } = new();

    /// <summary>supplies the current editor selection for history snapshots.</summary>
    public void TrackSelection(Func<EditorSelection> currentSelection) => _currentSelection = currentSelection;

    /// <summary>captures the name and props of <paramref name="biome"/> before editing.</summary>
    public UndoPoint Before(Biome biome, bool withPlanetSettings = false) => Before([biome], withPlanetSettings);

    /// <summary>
    /// captures the project list and the contents of <paramref name="biomes"/>. pass an empty collection for changes
    /// to list membership alone.
    /// </summary>
    public UndoPoint Before(IEnumerable<Biome> biomes, bool withPlanetSettings = false) =>
        new(ProjectSnapshot.Take(project, biomes, withPlanetSettings), _currentSelection());

    /// <summary>records a successful edit as one undo step named <paramref name="description"/>.</summary>
    public void Done(string description, UndoPoint before) => Steps.Push(description, before.Snapshot, before.Selection);

    public UndoStep<EditorSelection>? Undo() => Steps.Undo();

    public UndoStep<EditorSelection>? Redo() => Steps.Redo();

    /// <summary>clears the previous project's edit history after import.</summary>
    public void Clear() => Steps.Clear();
}
