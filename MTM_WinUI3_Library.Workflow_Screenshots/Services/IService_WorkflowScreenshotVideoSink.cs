namespace MTM_WinUI3_Library.Workflow_Screenshots.Services;

/// <summary>
/// The replaceable seam around the operating system's video sink. One instance serves one take,
/// and a test replaces it to fail open, write or finalize without a real encoder present.
/// </summary>
internal interface IService_WorkflowScreenshotVideoSink : IDisposable
{
    /// <summary>Creates the sink writer on the staged file, one video stream of the given canvas at 30 fps.</summary>
    void Open(string stagedPath, int width, int height, int frameRate);

    /// <summary>Writes one top-down RGB32 sample stamped with its time and duration in 100-nanosecond units.</summary>
    void WriteSample(ReadOnlySpan<byte> rgb32TopDown, long timestamp100Ns, long duration100Ns);

    /// <summary>Flushes and closes the container on the staged path.</summary>
#pragma warning disable CS0465 // The seam mirrors IMFSinkWriter.Finalize, pinned by contracts/encoding-boundary.md section 6.
    void Finalize();
#pragma warning restore CS0465
}
