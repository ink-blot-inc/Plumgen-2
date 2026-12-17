namespace Plumgen.Core.Editing;

/// <summary>stores an edit description, the previous project snapshot and the selection to restore.</summary>
/// <param name="Description">e.g. "edit <c>MaxScale</c>" (shown as "undo: edit <c>MaxScale</c>").</param>
public sealed record UndoStep<TSelection>(string Description, ProjectSnapshot Snapshot, TSelection Selection);

/// <summary>captures the project before each edit. undo saves the current state for redo.</summary>
/// <typeparam name="TSelection">editor selection restored with each snapshot.</typeparam>
public sealed class UndoHistory<TSelection>
{
    /// <summary>maximum number of saved edits.</summary>
    public const int MaxSteps = 50;

    /// <summary>limit total retained props for large imports.</summary>
    public const int MaxSavedProps = 1_000_000;

    private readonly List<UndoStep<TSelection>> _undo = [];
    private readonly List<UndoStep<TSelection>> _redo = [];

    /// <summary>raised when the available undo or redo steps change.</summary>
    public event Action? Changed;

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    /// <summary>description of the next undo step, or null if none is available.</summary>
    public string? NextUndo => _undo.Count > 0 ? _undo[^1].Description : null;

    /// <summary>description of the next redo step, or null if none is available.</summary>
    public string? NextRedo => _redo.Count > 0 ? _redo[^1].Description : null;

    /// <summary>records a completed edit with its previous state in <paramref name="before"/>.</summary>
    public void Push(string description, ProjectSnapshot before, TSelection selectionBefore)
    {
        _undo.Add(new UndoStep<TSelection>(description, before, selectionBefore));
        _redo.Clear(); // a new change makes the old "future" invalid
        while (_undo.Count > MaxSteps || (_undo.Count > 1 && SavedProps > MaxSavedProps))
        {
            _undo.RemoveAt(0);
        }
        Changed?.Invoke();
    }

    /// <summary>restores and returns the previous step, or null for an empty undo stack.</summary>
    public UndoStep<TSelection>? Undo() => Move(_undo, _redo);

    /// <summary>reapplies and returns the last undone step, or null for an empty redo stack.</summary>
    public UndoStep<TSelection>? Redo() => Move(_redo, _undo);

    /// <summary>forgets every step (e.g. after an import: the old steps belong to the replaced project).</summary>
    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
        Changed?.Invoke();
    }

    private int SavedProps => _undo.Concat(_redo).Sum(step => step.Snapshot.PropCount);

    private UndoStep<TSelection>? Move(List<UndoStep<TSelection>> from, List<UndoStep<TSelection>> to)
    {
        if (from.Count == 0)
        {
            return null;
        }
        UndoStep<TSelection> step = from[^1];
        from.RemoveAt(from.Count - 1);
        // save the current state of the same parts, so the step can be done again in the other direction
        to.Add(step with { Snapshot = step.Snapshot.TakeAgain() });
        step.Snapshot.Restore();
        Changed?.Invoke();
        return step;
    }
}
