using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

public interface IService_WorkflowScreenshotImageDiff
{
    /// <summary>
    /// Returns the percentage (0-100) of sampled pixels that changed noticeably between two PNG captures.
    /// </summary>
    double ComputeChangedPercent(byte[] previousPng, byte[] currentPng);
}

public sealed class Service_WorkflowScreenshotImageDiff : IService_WorkflowScreenshotImageDiff
{
    private const int ChannelDeltaThreshold = 24;
    private const int SampleStride = 4;

    public double ComputeChangedPercent(byte[] previousPng, byte[] currentPng)
    {
        ArgumentNullException.ThrowIfNull(previousPng);
        ArgumentNullException.ThrowIfNull(currentPng);

        if (previousPng.Length == 0 || currentPng.Length == 0)
        {
            return 100;
        }

        try
        {
            using var previous = Helper_WorkflowScreenshotBitmap.Decode(previousPng);
            using var current = Helper_WorkflowScreenshotBitmap.Decode(currentPng);
            if (previous.Width != current.Width || previous.Height != current.Height)
            {
                return 100;
            }

            long changed = 0;
            long total = 0;
            for (var y = 0; y < previous.Height; y += SampleStride)
            {
                for (var x = 0; x < previous.Width; x += SampleStride)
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
            return 100;
        }
    }
}
