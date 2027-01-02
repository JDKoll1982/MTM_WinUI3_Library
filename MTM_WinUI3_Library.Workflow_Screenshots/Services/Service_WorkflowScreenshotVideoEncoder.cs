using System.Buffers;
using System.Threading.Channels;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Helpers;
using SkiaSharp;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Services;

/// <summary>
/// The Windows encoder adapter behind <see cref="IService_WorkflowScreenshotVideoEncoder"/>: one
/// video take runs on its own multithreaded worker thread, frames reach it through a bounded queue
/// of pooled copies, and it writes through a replaceable sink seam into a private staged file that
/// is moved onto the take's output path only when the sink finalized it. One instance serves
/// sequential takes; nothing is shared between them.
/// </summary>
internal sealed class Service_WorkflowScreenshotVideoEncoder : IService_WorkflowScreenshotVideoEncoder, IAsyncDisposable
{
    private const int FrameRateValue = 30;
    private const long FramePeriod100Ns = 10_000_000 / FrameRateValue;
    private const double FramePeriodMs = FramePeriod100Ns / 10_000.0;
    private const long MaxGapCredit100Ns = 2 * FramePeriod100Ns;
    private const int QueueCapacity = 4;

    private readonly Func<IService_WorkflowScreenshotVideoSink> _sinkFactory;
    private readonly TimeProvider _timeProvider;
    private readonly object _sync = new();

    private Enum_TakeState _state = Enum_TakeState.Idle;
    private Channel<QueuedFrame>? _queue;
    private Thread? _worker;
    private TaskCompletionSource<bool>? _workerFinished;
    private string _outputPath = string.Empty;
    private string _stagedPath = string.Empty;
    private string? _failure;
    private IService_WorkflowScreenshotVideoSink? _sink;
    private bool _sinkOpened;
    private byte[]? _canvasBuffer;
    private int _canvasWidth;
    private int _canvasHeight;
    private int _droppedFrames;
    private int _duplicatedFrames;
    private long _activeTicks;
    private long _lastSlot = -1;
    private long _lastArrival;
    private bool _frameSeen;
    private volatile bool _stopRequested;

    public Service_WorkflowScreenshotVideoEncoder(
        Func<IService_WorkflowScreenshotVideoSink> sinkFactory,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(sinkFactory);
        ArgumentNullException.ThrowIfNull(timeProvider);
        _sinkFactory = sinkFactory;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public ValueTask InitializeAsync(
        Model_WorkflowScreenshotVideoEncoderRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        Thread worker;
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_state == Enum_TakeState.Disposed, this);
            if (_state != Enum_TakeState.Idle)
            {
                throw new InvalidOperationException("A video take is already open on this video encoder.");
            }

            if (string.IsNullOrWhiteSpace(request.OutputPath))
            {
                throw new ArgumentException("The take needs an output path.", nameof(request));
            }

            var outputPath = Path.GetFullPath(request.OutputPath);
            var folder = Path.GetDirectoryName(outputPath);
            if (string.IsNullOrWhiteSpace(folder))
            {
                throw new ArgumentException("The take's output path has no folder.", nameof(request));
            }

            Directory.CreateDirectory(folder);
            _outputPath = outputPath;
            _stagedPath = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(outputPath)}.{Guid.NewGuid():N}.partial");
            _failure = null;
            _sink = null;
            _sinkOpened = false;
            _canvasBuffer = null;
            _canvasWidth = 0;
            _canvasHeight = 0;
            _droppedFrames = 0;
            _duplicatedFrames = 0;
            _activeTicks = 0;
            _lastSlot = -1;
            _lastArrival = 0;
            _frameSeen = false;
            _stopRequested = false;
            _queue = Channel.CreateBounded<QueuedFrame>(new BoundedChannelOptions(QueueCapacity)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = false,
            });
            _workerFinished = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            worker = new Thread(RunWorker)
            {
                IsBackground = true,
                Name = "MTM Workflow Screenshot Video Encoder",
            };
            _worker = worker;
            _state = Enum_TakeState.Ready;
        }

        worker.Start();
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask AppendFrameAsync(byte[] framePng, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(framePng);
        cancellationToken.ThrowIfCancellationRequested();

        Channel<QueuedFrame>? queue;
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_state == Enum_TakeState.Disposed, this);
            if (_state == Enum_TakeState.Failed)
            {
                throw new InvalidOperationException(_failure ?? "The video encoder failed.");
            }

            if (_state is not (Enum_TakeState.Ready or Enum_TakeState.Writing))
            {
                throw new InvalidOperationException("No video take is open on this video encoder.");
            }

            queue = _queue;
        }

        if (queue is null)
        {
            // The take is already being stopped; the frame is one the encoder never encodes.
            Interlocked.Increment(ref _droppedFrames);
            return ValueTask.CompletedTask;
        }

        var arrival = _timeProvider.GetTimestamp();
        var buffer = ArrayPool<byte>.Shared.Rent(framePng.Length);
        Buffer.BlockCopy(framePng, 0, buffer, 0, framePng.Length);
        if (!queue.Writer.TryWrite(new QueuedFrame(arrival, buffer, framePng.Length)))
        {
            Interlocked.Increment(ref _droppedFrames);
            ArrayPool<byte>.Shared.Return(buffer);
        }

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public async ValueTask<Model_WorkflowScreenshotVideoEncodeResult> CompleteAsync(CancellationToken cancellationToken = default)
    {
        Task? finished;
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_state == Enum_TakeState.Disposed, this);
            if (_state == Enum_TakeState.Idle)
            {
                return Result("No video take is open on this video encoder.");
            }

            finished = _workerFinished?.Task;
            _queue?.Writer.TryComplete();
        }

        var cancelled = cancellationToken.IsCancellationRequested;
        if (finished is not null && !cancelled)
        {
            try
            {
                await finished.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                cancelled = true;
            }
        }

        // A worker that finished before the cancellation was noticed must not publish the file:
        // the token is checked again after the wait, not only while waiting.
        if (cancelled || cancellationToken.IsCancellationRequested)
        {
            await StopTakeAsync().ConfigureAwait(false);
            lock (_sync)
            {
                SetStateLocked(Enum_TakeState.Idle);
            }

            throw new OperationCanceledException(cancellationToken);
        }

        var error = _failure;
        if (error is null && !_sinkOpened)
        {
            error = "The video take recorded no frames.";
        }
        else if (error is null && !File.Exists(_stagedPath))
        {
            error = "The video sink produced no staged file.";
        }

        if (error is null)
        {
            try
            {
                File.Move(_stagedPath, _outputPath, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                error = $"The video file could not be placed at {_outputPath}: {ex.Message}";
            }
        }

        if (error is not null)
        {
            TryDeleteStagedFile();
        }

        lock (_sync)
        {
            _queue = null;
            _worker = null;
            SetStateLocked(Enum_TakeState.Idle);
        }

        return Result(error);
    }

    /// <inheritdoc />
    public async ValueTask AbortAsync()
    {
        lock (_sync)
        {
            if (_state is Enum_TakeState.Idle or Enum_TakeState.Disposed)
            {
                return;
            }
        }

        await StopTakeAsync().ConfigureAwait(false);
        lock (_sync)
        {
            SetStateLocked(Enum_TakeState.Idle);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        lock (_sync)
        {
            if (_state == Enum_TakeState.Disposed)
            {
                return;
            }

            _state = Enum_TakeState.Disposed;
        }

        await StopTakeAsync().ConfigureAwait(false);
    }

    private void RunWorker()
    {
        var queue = _queue!;
        var finished = _workerFinished!;
        bool comInitialized = false;
        bool mediaFoundationStarted = false;
        try
        {
            var comResult = Helper_WorkflowScreenshotMediaFoundation.CoInitialize();
            if (comResult < 0)
            {
                RecordFailure($"The video encoder worker could not join the multithreaded COM apartment (HRESULT 0x{comResult:X8}).");
                return;
            }

            comInitialized = true;
            Helper_WorkflowScreenshotMediaFoundation.Startup();
            mediaFoundationStarted = true;

            while (!_stopRequested)
            {
                if (!queue.Reader.TryRead(out QueuedFrame frame))
                {
                    if (!queue.Reader.WaitToReadAsync().AsTask().GetAwaiter().GetResult())
                    {
                        break;
                    }

                    continue;
                }

                try
                {
                    ProcessFrame(frame);
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(frame.Buffer);
                }
            }

            if (!_stopRequested && _failure is null)
            {
                _sink?.Finalize();
            }
        }
        catch (Exception ex)
        {
            RecordFailure(ex.Message);
        }
        finally
        {
            while (queue.Reader.TryRead(out QueuedFrame leftover))
            {
                ArrayPool<byte>.Shared.Return(leftover.Buffer);
            }

            ReleaseSink();
            if (_failure is not null || _stopRequested)
            {
                TryDeleteStagedFile();
            }

            if (mediaFoundationStarted)
            {
                Helper_WorkflowScreenshotMediaFoundation.Shutdown();
            }

            if (comInitialized)
            {
                Helper_WorkflowScreenshotMediaFoundation.CoUninitialize();
            }

            finished.TrySetResult(true);
        }
    }

    private void ProcessFrame(QueuedFrame frame)
    {
        // Decode the PNG the caller handed over, never the pooled tail behind it.
        var payload = frame.Length == frame.Buffer.Length ? frame.Buffer : frame.Buffer[..frame.Length];
        using var bitmap = Helper_WorkflowScreenshotBitmap.Decode(payload);
        if (_sink is null)
        {
            OpenSink(bitmap.Width, bitmap.Height);
        }

        var slot = NextSlot(frame.Arrival, out var duplicates);
        for (var index = 0; index < duplicates; index++)
        {
            WriteSampleAt(slot - duplicates + index);
            _duplicatedFrames++;
        }

        Helper_WorkflowScreenshotVideoCanvas.Compose(bitmap, _canvasWidth, _canvasHeight, _canvasBuffer!);
        WriteSampleAt(slot);
    }

    /// <summary>
    /// The slot of this frame on the adapter's own active clock: the silence since the previous
    /// frame is credited at most two frame periods, so a pause adds no time, and a slot that would
    /// repeat or step back moves one slot forward, so timestamps only ever increase.
    /// </summary>
    private long NextSlot(long arrival, out int duplicates)
    {
        if (!_frameSeen)
        {
            _frameSeen = true;
            _lastArrival = arrival;
            _activeTicks = 0;
            _lastSlot = -1;
        }
        else
        {
            var gap = _timeProvider.GetElapsedTime(_lastArrival, arrival).Ticks;
            _lastArrival = arrival;
            _activeTicks += Math.Clamp(gap, 0, MaxGapCredit100Ns);
        }

        var slot = _activeTicks / FramePeriod100Ns;
        if (slot <= _lastSlot)
        {
            slot = _lastSlot + 1;
        }

        duplicates = (int)(slot - _lastSlot - 1);
        _lastSlot = slot;
        return slot;
    }

    private void WriteSampleAt(long slot) =>
        _sink!.WriteSample(_canvasBuffer!, slot * FramePeriod100Ns, FramePeriod100Ns);

    private void OpenSink(int sourceWidth, int sourceHeight)
    {
        (_canvasWidth, _canvasHeight) = Helper_WorkflowScreenshotVideoCanvas.GetCanvasSize(sourceWidth, sourceHeight);
        _canvasBuffer = new byte[4 * _canvasWidth * _canvasHeight];
        var sink = _sinkFactory();
        try
        {
            sink.Open(_stagedPath, _canvasWidth, _canvasHeight, FrameRateValue);
        }
        catch
        {
            sink.Dispose();
            throw;
        }

        _sink = sink;
        _sinkOpened = true;
        SetState(Enum_TakeState.Writing);
    }

    private async Task StopTakeAsync()
    {
        Task? finished;
        Channel<QueuedFrame>? queue;
        lock (_sync)
        {
            _stopRequested = true;
            queue = _queue;
            finished = _workerFinished?.Task;
        }

        queue?.Writer.TryComplete();
        if (finished is not null)
        {
            await finished.ConfigureAwait(false);
        }

        TryDeleteStagedFile();
        lock (_sync)
        {
            _queue = null;
            _worker = null;
        }
    }

    private void ReleaseSink()
    {
        IService_WorkflowScreenshotVideoSink? sink;
        lock (_sync)
        {
            sink = _sink;
            _sink = null;
        }

        if (sink is null)
        {
            return;
        }

        try
        {
            sink.Dispose();
        }
        catch (Exception ex)
        {
            RecordFailure(ex.Message);
        }
    }

    private void RecordFailure(string message)
    {
        lock (_sync)
        {
            _failure ??= message;
            if (_state is Enum_TakeState.Ready or Enum_TakeState.Writing)
            {
                _state = Enum_TakeState.Failed;
            }
        }
    }

    private void SetState(Enum_TakeState state)
    {
        lock (_sync)
        {
            SetStateLocked(state);
        }
    }

    /// <summary>Moves the take on without ever overwriting the final <c>Disposed</c> state.</summary>
    private void SetStateLocked(Enum_TakeState state)
    {
        if (_state != Enum_TakeState.Disposed)
        {
            _state = state;
        }
    }

    private void TryDeleteStagedFile()
    {
        var stagedPath = _stagedPath;
        if (string.IsNullOrEmpty(stagedPath))
        {
            return;
        }

        try
        {
            if (File.Exists(stagedPath))
            {
                File.Delete(stagedPath);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The take is already ending; nothing at the final path depends on this file.
        }
    }

    private Model_WorkflowScreenshotVideoEncodeResult Result(string? error) =>
        new(
            error is null,
            _canvasWidth,
            _canvasHeight,
            FrameRateValue,
            _lastSlot < 0 ? 0 : (long)Math.Round((_lastSlot + 1) * FramePeriodMs),
            error)
        {
            DroppedFrames = Volatile.Read(ref _droppedFrames),
            DuplicatedFrames = _duplicatedFrames,
        };

    private readonly record struct QueuedFrame(long Arrival, byte[] Buffer, int Length);

    private enum Enum_TakeState
    {
        Idle,
        Ready,
        Writing,
        Failed,
        Disposed,
    }
}
