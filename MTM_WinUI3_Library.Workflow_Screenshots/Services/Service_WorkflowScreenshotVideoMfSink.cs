using MTM_WinUI3_Library.Workflow_Screenshots.Helpers;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Services;

/// <summary>
/// The Windows sink writer behind <see cref="IService_WorkflowScreenshotVideoSink"/>: one MP4
/// with a single H.264 video stream at 30 fps and no audio track, written through Media
/// Foundation's sink writer on the take's own multithreaded worker thread.
/// </summary>
internal sealed class Service_WorkflowScreenshotVideoMfSink : IService_WorkflowScreenshotVideoSink
{
    private const int FixedFrameRate = 30;
    private const int BitsPerPixelForBitRate = 8;

    private IMFSinkWriter? _writer;

    // Kept beside the writer until disposal so the container attribute store outlives every call.
    private IMFAttributes? _sinkAttributes;
    private uint _streamIndex;
    private int _sampleBytes;
    private int _disposed;

    /// <inheritdoc />
    public void Open(string stagedPath, int width, int height, int frameRate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stagedPath);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frameRate);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (_writer is not null)
        {
            throw new InvalidOperationException("The Media Foundation sink is already open.");
        }

        IMFMediaType? outputType = null;
        IMFMediaType? inputType = null;
        IMFAttributes? attributes = null;
        IMFSinkWriter? writer = null;
        try
        {
            attributes = Helper_WorkflowScreenshotMediaFoundation.CreateSinkWriterAttributes(
                Helper_WorkflowScreenshotMediaFoundation.TranscodeContainerTypeMpeg4);
            writer = Helper_WorkflowScreenshotMediaFoundation.CreateSinkWriter(stagedPath, attributes);
            outputType = CreateVideoType(Helper_WorkflowScreenshotMediaFoundation.VideoFormatH264, width, height);
            Check(outputType.SetUINT32(Helper_WorkflowScreenshotMediaFoundation.AverageBitRate, BitRate(width, height)), "set the average bit rate");
            Check(writer.AddStream(outputType, out uint streamIndex), "add the video stream");
            inputType = CreateVideoType(Helper_WorkflowScreenshotMediaFoundation.VideoFormatRgb32, width, height);
            Check(inputType.SetUINT32(Helper_WorkflowScreenshotMediaFoundation.DefaultStride, (uint)(4 * width)), "set the input stride");
            Check(writer.SetInputMediaType(streamIndex, inputType, null), "set the input media type");
            Check(writer.BeginWriting(), "begin writing");

            _writer = writer;
            _sinkAttributes = attributes;
            _streamIndex = streamIndex;
            _sampleBytes = 4 * width * height;
            attributes = null;
            writer = null;
        }
        finally
        {
            Helper_WorkflowScreenshotMediaFoundation.Release(inputType);
            Helper_WorkflowScreenshotMediaFoundation.Release(outputType);
            Helper_WorkflowScreenshotMediaFoundation.Release(attributes);
            Helper_WorkflowScreenshotMediaFoundation.Release(writer);
        }
    }

    /// <inheritdoc />
    public void WriteSample(ReadOnlySpan<byte> rgb32TopDown, long timestamp100Ns, long duration100Ns)
    {
        var writer = _writer ?? throw new InvalidOperationException("The Media Foundation sink is not open.");
        if (rgb32TopDown.Length != _sampleBytes)
        {
            throw new ArgumentException($"A sample must be the canvas size of {_sampleBytes} bytes.", nameof(rgb32TopDown));
        }

        IMFMediaBuffer? buffer = null;
        IMFSample? sample = null;
        try
        {
            buffer = Helper_WorkflowScreenshotMediaFoundation.CreateMemoryBuffer((uint)rgb32TopDown.Length);
            Check(buffer.Lock(out nint destination, out _, out _), "lock the media buffer");
            try
            {
                unsafe
                {
                    rgb32TopDown.CopyTo(new Span<byte>((void*)destination, rgb32TopDown.Length));
                }
            }
            finally
            {
                Check(buffer.Unlock(), "unlock the media buffer");
            }

            Check(buffer.SetCurrentLength((uint)rgb32TopDown.Length), "set the media buffer length");
            sample = Helper_WorkflowScreenshotMediaFoundation.CreateSample();
            Check(sample.AddBuffer(buffer), "attach the media buffer to the sample");
            Check(sample.SetSampleTime(timestamp100Ns), "stamp the sample time");
            Check(sample.SetSampleDuration(duration100Ns), "stamp the sample duration");
            Check(writer.WriteSample(_streamIndex, sample), "write the sample");
        }
        finally
        {
            Helper_WorkflowScreenshotMediaFoundation.Release(sample);
            Helper_WorkflowScreenshotMediaFoundation.Release(buffer);
        }
    }

    void IService_WorkflowScreenshotVideoSink.Finalize()
    {
        var writer = _writer ?? throw new InvalidOperationException("The Media Foundation sink is not open.");
        Check(writer.Finalize(), "finalize the sink writer");
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        var writer = _writer;
        var attributes = _sinkAttributes;
        _writer = null;
        _sinkAttributes = null;
        _streamIndex = 0;
        _sampleBytes = 0;
        Helper_WorkflowScreenshotMediaFoundation.Release(writer);
        Helper_WorkflowScreenshotMediaFoundation.Release(attributes);
    }

    private static IMFMediaType CreateVideoType(Guid subtype, int width, int height)
    {
        var type = Helper_WorkflowScreenshotMediaFoundation.CreateMediaType();
        try
        {
            Check(type.SetGUID(Helper_WorkflowScreenshotMediaFoundation.MajorType, Helper_WorkflowScreenshotMediaFoundation.MediaTypeVideo), "set the major type");
            Check(type.SetGUID(Helper_WorkflowScreenshotMediaFoundation.Subtype, subtype), "set the subtype");
            Check(type.SetUINT64(Helper_WorkflowScreenshotMediaFoundation.FrameSize, ((ulong)(uint)width << 32) | (uint)height), "set the frame size");
            Check(type.SetUINT64(Helper_WorkflowScreenshotMediaFoundation.FrameRate, ((ulong)FixedFrameRate << 32) | 1), "set the frame rate");
            Check(type.SetUINT64(Helper_WorkflowScreenshotMediaFoundation.PixelAspectRatio, ((ulong)1 << 32) | 1), "set the pixel aspect ratio");
            Check(type.SetUINT32(Helper_WorkflowScreenshotMediaFoundation.InterlaceMode, Helper_WorkflowScreenshotMediaFoundation.VideoInterlaceProgressive), "set the interlace mode");
            return type;
        }
        catch
        {
            Helper_WorkflowScreenshotMediaFoundation.Release(type);
            throw;
        }
    }

    private static uint BitRate(int width, int height) =>
        (uint)Math.Max(1_000_000, (long)width * height * FixedFrameRate / BitsPerPixelForBitRate);

    private static void Check(int hr, string operation)
    {
        if (hr < 0)
        {
            throw new InvalidOperationException($"Media Foundation could not {operation} (HRESULT 0x{hr:X8}).");
        }
    }
}
