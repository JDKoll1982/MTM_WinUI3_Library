using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Encodes the captured frames of one video take into a single MP4 file. The video session owns
/// when these calls happen; an implementation owns the Media Foundation details.
/// </summary>
public interface IService_WorkflowScreenshotVideoEncoder
{
    /// <summary>Opens the encoder for the take's one output file.</summary>
    ValueTask InitializeAsync(
        Model_WorkflowScreenshotVideoEncoderRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Appends one PNG frame; called only while the session is Recording.</summary>
    ValueTask AppendFrameAsync(byte[] framePng, CancellationToken cancellationToken = default);

    /// <summary>Finalizes the file and reports the encoded video metadata or an error.</summary>
    ValueTask<Model_WorkflowScreenshotVideoEncodeResult> CompleteAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Discards an empty or failed take without producing a video file. Must be a no-op when
    /// <see cref="InitializeAsync"/> was never called for the take.
    /// </summary>
    ValueTask AbortAsync();
}
