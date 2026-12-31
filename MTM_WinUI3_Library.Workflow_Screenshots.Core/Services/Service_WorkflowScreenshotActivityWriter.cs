using System.Text;
using System.Text.Json;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Single ordered writer for one session generation. At most one snapshot is in flight and one
/// newer snapshot may wait in a single pending slot; a newer cumulative snapshot replaces the
/// pending one (coalescing) so queue memory stays bounded while no event is lost. Controls are
/// always published before the activity snapshot that references them, stale generations are
/// rejected, and failures are surfaced without recursive logging.
/// </summary>
internal sealed class Service_WorkflowScreenshotActivityWriter : IDisposable
{
    private readonly object _sync = new();
    private readonly AutoResetEvent _signal = new(false);
    private readonly Action<string, byte[]>? _writeFaultInjector;
    private readonly Thread _worker;
    private PendingBatch? _pending;
    private PendingBatch? _inFlight;
    private bool _stopping;
    private bool _disposed;
    private bool _terminalEnqueued;
    private long _lastAcceptedGeneration;
    private long _bytesWritten;
    private long _snapshotsWritten;
    private long _coalescedSnapshots;
    private long _staleSnapshotsSkipped;
    private long _failedSnapshots;
    private int _peakPendingSnapshots;

    public Service_WorkflowScreenshotActivityWriter(Action<string, byte[]>? writeFaultInjector = null)
    {
        _writeFaultInjector = writeFaultInjector;
        _worker = new Thread(WorkerLoop)
        {
            IsBackground = true,
            Name = "MTM.WorkflowScreenshots.ActivityWriter",
        };
        _worker.Start();
    }

    /// <summary>Test-only delay applied before each snapshot write to exercise queue coalescing.</summary>
    internal TimeSpan WriteDelay { get; set; }

    public long BytesWritten => Interlocked.Read(ref _bytesWritten);

    public long SnapshotsWritten => Interlocked.Read(ref _snapshotsWritten);

    public long CoalescedSnapshots => Interlocked.Read(ref _coalescedSnapshots);

    public long StaleSnapshotsSkipped => Interlocked.Read(ref _staleSnapshotsSkipped);

    public long FailedSnapshots => Interlocked.Read(ref _failedSnapshots);

    public int PeakPendingSnapshots
    {
        get
        {
            lock (_sync)
            {
                return _peakPendingSnapshots;
            }
        }
    }

    public string? LastError { get; private set; }

    public string? LastErrorStage { get; private set; }

    public Task EnqueueAsync(
        Model_WorkflowScreenshotActivityLog activity,
        Model_WorkflowScreenshotControlsFile? controls,
        string activityPath,
        string controlsPath,
        long generation,
        bool terminal)
    {
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentException.ThrowIfNullOrWhiteSpace(activityPath);

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_sync)
        {
            if (_disposed)
            {
                return Task.CompletedTask;
            }

            if (_terminalEnqueued || generation < _lastAcceptedGeneration)
            {
                _staleSnapshotsSkipped++;
                return Task.CompletedTask;
            }

            _lastAcceptedGeneration = generation;
            if (terminal)
            {
                _terminalEnqueued = true;
            }

            if (_pending is not null)
            {
                // Replace the waiting cumulative snapshot; every older waiter completes when the newer one lands.
                _coalescedSnapshots++;
                var waiters = _pending.Waiters;
                waiters.Add(completion);
                _pending = new PendingBatch(activity, controls, activityPath, controlsPath, terminal, waiters);
            }
            else
            {
                _pending = new PendingBatch(activity, controls, activityPath, controlsPath, terminal, [completion]);
            }

            var queued = (_pending is null ? 0 : 1) + (_inFlight is null ? 0 : 1);
            _peakPendingSnapshots = Math.Max(_peakPendingSnapshots, queued);
        }

        _signal.Set();
        return completion.Task;
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _stopping = true;
        }

        _signal.Set();
        _worker.Join(TimeSpan.FromSeconds(10));
        lock (_sync)
        {
            _disposed = true;
        }

        _signal.Dispose();
    }

    private void WorkerLoop()
    {
        while (true)
        {
            PendingBatch? batch = null;
            lock (_sync)
            {
                if (_pending is not null)
                {
                    batch = _pending;
                    _pending = null;
                    _inFlight = batch;
                }
                else if (_stopping)
                {
                    return;
                }
            }

            if (batch is null)
            {
                _signal.WaitOne(50);
                continue;
            }

            Process(batch);
        }
    }

    private void Process(PendingBatch batch)
    {
        if (WriteDelay > TimeSpan.Zero)
        {
            Thread.Sleep(WriteDelay);
        }

        var stage = "controls";
        try
        {
            long bytes = 0;
            if (batch.Controls is not null && !string.IsNullOrWhiteSpace(batch.ControlsPath))
            {
                bytes += WriteAtomic(batch.ControlsPath, SerializeControls(batch.Controls));
            }

            stage = "activity";
            bytes += WriteAtomic(batch.ActivityPath, SerializeActivity(batch.Activity));
            Interlocked.Add(ref _bytesWritten, bytes);
            Interlocked.Increment(ref _snapshotsWritten);
            lock (_sync)
            {
                _inFlight = null;
            }

            foreach (var waiter in batch.Waiters)
            {
                waiter.TrySetResult();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            lock (_sync)
            {
                _inFlight = null;
                LastError = ex.Message;
                LastErrorStage = stage;
            }

            Interlocked.Increment(ref _failedSnapshots);
            var failure = new ActivityWriteException(stage, ex.Message, ex);
            foreach (var waiter in batch.Waiters)
            {
                waiter.TrySetException(failure);
            }
        }
    }

    private long WriteAtomic(string filePath, byte[] bytes)
    {
        _writeFaultInjector?.Invoke(filePath, bytes);
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(tempPath, bytes);
            File.Move(tempPath, filePath, overwrite: true);
            return bytes.LongLength;
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Best-effort cleanup of a partially written temporary file.
            }
        }
    }

    private static byte[] SerializeActivity(Model_WorkflowScreenshotActivityLog snapshot) =>
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(snapshot, WorkflowScreenshotJson.Options));

    private static byte[] SerializeControls(Model_WorkflowScreenshotControlsFile snapshot) =>
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(snapshot, WorkflowScreenshotJson.Options));

    private sealed record PendingBatch(
        Model_WorkflowScreenshotActivityLog Activity,
        Model_WorkflowScreenshotControlsFile? Controls,
        string ActivityPath,
        string ControlsPath,
        bool Terminal,
        List<TaskCompletionSource> Waiters);

    internal sealed class ActivityWriteException : IOException
    {
        public ActivityWriteException(string stage, string message, Exception innerException)
            : base(message, innerException)
        {
            Stage = stage;
        }

        public string Stage { get; }
    }
}
