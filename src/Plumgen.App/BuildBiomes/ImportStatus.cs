using Avalonia.Threading;
using Plumgen.App.Shell;

namespace Plumgen.App.BuildBiomes;

// keep only the latest file while the ui is busy. a queued update from a finished
// phase must never clear the next phase's status or a final error.
internal sealed class ImportStatus<T>(StatusBarViewModel status, Func<T, string> describe) : IProgress<T>, IDisposable
{
    private readonly Lock _gate = new();
    private T _latest = default!;
    private bool _pending;
    private bool _closed;
    private long _nextUpdate;

    public void Report(T value)
    {
        lock (_gate)
        {
            if (_closed)
            {
                return;
            }
            _latest = value;
            if (_pending)
            {
                return;
            }
            _pending = true;
        }
        Dispatcher.UIThread.Post(ShowLatest, DispatcherPriority.Background);
    }

    private void ShowLatest()
    {
        T value;
        lock (_gate)
        {
            if (_closed)
            {
                return;
            }
            long delay = _nextUpdate - Environment.TickCount64;
            if (delay > 0)
            {
                DispatcherTimer.RunOnce(ShowLatest, TimeSpan.FromMilliseconds(delay), DispatcherPriority.Background);
                return;
            }
            _pending = false;
            _nextUpdate = Environment.TickCount64 + 75;
            value = _latest;
        }
        status.Show(describe(value));
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _closed = true;
        }
    }
}
