using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Services;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests.Unit;

public sealed class Helper_WorkflowScreenshotInternalWindowsTests
{
    [Fact]
    public void RegisterAndUnregister_ShouldTrackEachHandleUntilItIsRemoved()
    {
        var first = new IntPtr(0x5A01);
        var second = new IntPtr(0x5A02);
        try
        {
            Helper_WorkflowScreenshotInternalWindows.RegisterHandle(first);
            Helper_WorkflowScreenshotInternalWindows.RegisterHandle(second);

            Helper_WorkflowScreenshotInternalWindows.Contains(first).Should().BeTrue();
            Helper_WorkflowScreenshotInternalWindows.Contains(second).Should().BeTrue();

            Helper_WorkflowScreenshotInternalWindows.UnregisterHandle(first);

            Helper_WorkflowScreenshotInternalWindows.Contains(first).Should().BeFalse();
            Helper_WorkflowScreenshotInternalWindows.Contains(second).Should().BeTrue();
        }
        finally
        {
            Helper_WorkflowScreenshotInternalWindows.UnregisterHandle(first);
            Helper_WorkflowScreenshotInternalWindows.UnregisterHandle(second);
        }
    }

    [Fact]
    public void RegisterAndUnregister_ShouldBeIdempotent_AndIgnoreAnEmptyHandle()
    {
        var handle = new IntPtr(0x5A03);
        try
        {
            Helper_WorkflowScreenshotInternalWindows.RegisterHandle(IntPtr.Zero);
            Helper_WorkflowScreenshotInternalWindows.UnregisterHandle(IntPtr.Zero);
            Helper_WorkflowScreenshotInternalWindows.Contains(IntPtr.Zero).Should().BeFalse();

            Helper_WorkflowScreenshotInternalWindows.RegisterHandle(handle);
            Helper_WorkflowScreenshotInternalWindows.RegisterHandle(handle);
            Helper_WorkflowScreenshotInternalWindows.UnregisterHandle(handle);
            Helper_WorkflowScreenshotInternalWindows.UnregisterHandle(handle);

            Helper_WorkflowScreenshotInternalWindows.Contains(handle).Should().BeFalse();
        }
        finally
        {
            Helper_WorkflowScreenshotInternalWindows.UnregisterHandle(handle);
        }
    }
}
