namespace VideoNR.Models;

internal sealed record TimelineHistoryEntry(TimelineStateSnapshot State, Guid? SelectedSegmentId, ClipItem[]? Library, SegmentNrProfile? Global);

internal sealed class TimelineHistory(IList<ClipItem>? library = null,
    Func<SegmentNrProfile>? getGlobal = null, Action<SegmentNrProfile>? setGlobal = null)
{
    internal event Action? Changed;

    private TimelineHistoryEntry Entry(TimelineStateSnapshot state, Guid? selected) =>
        new(state, selected, library?.ToArray(), getGlobal?.Invoke());

    private void Restore(TimelineSequence sequence, TimelineHistoryEntry entry)
    {
        if (library is not null && entry.Library is { } items && !library.SequenceEqual(items))
        {
            library.Clear();
            foreach (var item in items) library.Add(item);
        }
        sequence.RestoreSnapshot(entry.State);
        if (entry.Global is { } profile) setGlobal?.Invoke(profile);
        Changed?.Invoke();
    }

    private const int MaxEntries = 80;
    private readonly List<TimelineHistoryEntry> undoStack = [];
    private readonly List<TimelineHistoryEntry> redoStack = [];

    public bool CanUndo => undoStack.Count > 0;
    public bool CanRedo => redoStack.Count > 0;

    public void PushUndo(TimelineSequence sequence, Guid? selectedSegmentId) =>
        PushSnapshot(sequence.CaptureSnapshot(), selectedSegmentId);

    public void PushSnapshot(TimelineStateSnapshot snapshot, Guid? selectedSegmentId)
    {
        undoStack.Add(Entry(snapshot, selectedSegmentId));
        if (undoStack.Count > MaxEntries)
            undoStack.RemoveAt(0);
        redoStack.Clear();
        Changed?.Invoke();
    }

    public bool TryUndo(TimelineSequence sequence, Guid? currentSelectedId, out Guid? restoredSelectedId)
    {
        restoredSelectedId = currentSelectedId;
        if (undoStack.Count == 0) return false;

        redoStack.Add(Entry(sequence.CaptureSnapshot(), currentSelectedId));
        var previous = undoStack[^1];
        undoStack.RemoveAt(undoStack.Count - 1);
        Restore(sequence, previous);
        restoredSelectedId = previous.SelectedSegmentId;
        return true;
    }

    public bool TryRedo(TimelineSequence sequence, Guid? currentSelectedId, out Guid? restoredSelectedId)
    {
        restoredSelectedId = currentSelectedId;
        if (redoStack.Count == 0) return false;

        undoStack.Add(Entry(sequence.CaptureSnapshot(), currentSelectedId));
        var next = redoStack[^1];
        redoStack.RemoveAt(redoStack.Count - 1);
        Restore(sequence, next);
        restoredSelectedId = next.SelectedSegmentId;
        return true;
    }

    public void Clear()
    {
        undoStack.Clear();
        redoStack.Clear();
    }
}
