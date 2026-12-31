namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;

/// <summary>
/// Deterministic frame source for Core capture/settling tests.
/// </summary>
internal sealed class TestFrameSource
{
    private readonly Queue<byte[]> _frames;

    public TestFrameSource(params byte[][] frames)
    {
        _frames = new Queue<byte[]>(frames ?? throw new ArgumentNullException(nameof(frames)));
    }

    public int Remaining => _frames.Count;

    public int ReadCount { get; private set; }

    public byte[] NextFrame()
    {
        if (_frames.Count == 0)
        {
            throw new InvalidOperationException("No scripted frames remain.");
        }

        ReadCount++;
        return _frames.Dequeue();
    }
}

/// <summary>
/// In-memory media sink for Core video-writer tests with optional failure injection.
/// </summary>
internal sealed class TestMediaSink
{
    private readonly List<byte[]> _frames = [];

    public IReadOnlyList<byte[]> Frames => _frames;

    public bool Completed { get; private set; }

    public int? FailOnFrameIndex { get; set; }

    public void WriteFrame(byte[] frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (FailOnFrameIndex == _frames.Count)
        {
            throw new IOException("Simulated encoder failure.");
        }

        _frames.Add(frame);
    }

    public void Complete() => Completed = true;
}
