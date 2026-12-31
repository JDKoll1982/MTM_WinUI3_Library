using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Full-frame comparison used by the settled-frame policy: counts changed pixels over every pixel
/// of the frame and reports "no comparison" when the frames cannot be compared.
/// </summary>
public interface IService_WorkflowScreenshotSettledFrameComparer
{
    /// <summary>
    /// Returns the percentage (0-100) of pixels that changed noticeably between two consecutive PNG
    /// frames over the whole frame, or <c>null</c> when the frames differ in size or cannot be decoded.
    /// </summary>
    double? CompareChangedPercent(byte[] previousPng, byte[] currentPng);
}

public sealed class Service_WorkflowScreenshotSettledFrameComparer : IService_WorkflowScreenshotSettledFrameComparer
{
    // Same per-channel predicate as Service_WorkflowScreenshotImageDiff, applied to every pixel without sampling.
    private const int ChannelDeltaThreshold = 24;

    public double? CompareChangedPercent(byte[] previousPng, byte[] currentPng)
    {
        ArgumentNullException.ThrowIfNull(previousPng);
        ArgumentNullException.ThrowIfNull(currentPng);

        if (previousPng.Length == 0 || currentPng.Length == 0)
        {
            return null;
        }

        try
        {
            using var previous = Helper_WorkflowScreenshotBitmap.Decode(previousPng);
            using var current = Helper_WorkflowScreenshotBitmap.Decode(currentPng);
            if (previous.Width != current.Width || previous.Height != current.Height)
            {
                return null;
            }

            long changed = 0;
            long total = 0;
            for (var y = 0; y < previous.Height; y++)
            {
                for (var x = 0; x < previous.Width; x++)
                {
                    var before = previous.GetPixel(x, y);
                    var after = current.GetPixel(x, y);
                    total++;
                    if (Math.Abs(before.Red - after.Red) > ChannelDeltaThreshold
                        || Math.Abs(before.Green - after.Green) > ChannelDeltaThreshold
                        || Math.Abs(before.Blue - after.Blue) > ChannelDeltaThreshold
                        || Math.Abs(before.Alpha - after.Alpha) > ChannelDeltaThreshold)
                    {
                        changed++;
                    }
                }
            }

            return total == 0 ? 0 : changed * 100.0 / total;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            return null;
        }
    }
}
