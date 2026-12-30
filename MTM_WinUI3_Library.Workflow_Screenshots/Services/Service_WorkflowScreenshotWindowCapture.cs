using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Contracts;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using SkiaSharp;
using static MTM_WinUI3_Library.Workflow_Screenshots.Services.Helper_WorkflowScreenshotWin32;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Services;

/// <summary>
/// Captures the host application's top-level windows (main window, dialogs and secondary windows)
/// via PrintWindow (PW_RENDERFULLCONTENT), compositing open popup windows (ComboBox dropdowns,
/// flyouts and menus) into the capture of the window they belong to.
/// </summary>
public sealed class Service_WorkflowScreenshotWindowCapture : ICapture_WorkflowScreenshotWindow
{
    private readonly Service_WorkflowScreenshotPopupComposer _popupComposer = new();

    public Task<byte[]> CapturePngAsync(IntPtr windowHandle, CancellationToken cancellationToken = default)
    {
        return Task.Run(() => CaptureWindowPng(windowHandle), cancellationToken);
    }

    public bool IsWindowCapturable(IntPtr windowHandle) =>
        windowHandle != IntPtr.Zero
        && IsWindow(windowHandle)
        && IsWindowVisible(windowHandle)
        && !IsIconic(windowHandle)
        && !IsCloaked(windowHandle);

    public IReadOnlyList<IntPtr> EnumerateAppWindows(IntPtr hostWindowHandle)
    {
        if (hostWindowHandle == IntPtr.Zero)
        {
            return [];
        }

        var currentPid = (uint)Environment.ProcessId;
        var sameProcessWindows = new HashSet<IntPtr>();
        EnumWindowsProc collect = (hwnd, lParam) =>
        {
            _ = Helper_WorkflowScreenshotWin32.GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == currentPid)
            {
                sameProcessWindows.Add(hwnd);
            }

            return true;
        };
        _ = EnumWindows(collect, IntPtr.Zero);

        var result = new List<IntPtr>();
        EnumWindowsProc filter = (hwnd, _) =>
        {
            if (IsOwnedByApp(hwnd, currentPid, sameProcessWindows)
                && IsAppWindowCandidate(hwnd, hostWindowHandle))
            {
                result.Add(hwnd);
            }

            return true;
        };
        _ = EnumWindows(filter, IntPtr.Zero);
        return result;
    }

    public IReadOnlyList<IntPtr> EnumeratePopupWindows(IntPtr hostWindowHandle)
    {
        if (hostWindowHandle == IntPtr.Zero)
        {
            return [];
        }

        var currentPid = (uint)Environment.ProcessId;
        var sameProcessWindows = new HashSet<IntPtr>();
        EnumWindowsProc collect = (hwnd, lParam) =>
        {
            _ = Helper_WorkflowScreenshotWin32.GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == currentPid)
            {
                sameProcessWindows.Add(hwnd);
            }

            return true;
        };
        _ = EnumWindows(collect, IntPtr.Zero);

        var result = new List<IntPtr>();
        EnumWindowsProc filter = (hwnd, _) =>
        {
            if (hwnd != hostWindowHandle
                && IsOwnedByApp(hwnd, currentPid, sameProcessWindows)
                && Helper_WorkflowScreenshotWindowClassification.IsPopupWindow(hwnd)
                && Helper_WorkflowScreenshotWindowClassification.BelongsToWindow(hwnd, hostWindowHandle)
                && GetWindowRect(hwnd, out var rect)
                && rect.Right - rect.Left > 0
                && rect.Bottom - rect.Top > 0)
            {
                result.Add(hwnd);
            }

            return true;
        };
        _ = EnumWindows(filter, IntPtr.Zero);
        return result;
    }

    public IntPtr GetForegroundWindowHandle() => GetForegroundWindow();

    public string? GetWindowTitle(IntPtr windowHandle)
    {
        if (windowHandle == IntPtr.Zero)
        {
            return null;
        }

        var length = GetWindowTextLengthW(windowHandle);
        if (length <= 0)
        {
            return null;
        }

        var builder = new StringBuilder(length + 1);
        _ = GetWindowTextW(windowHandle, builder, builder.Capacity);
        return builder.ToString();
    }

    private static bool IsOwnedByApp(IntPtr hwnd, uint currentPid, HashSet<IntPtr> sameProcessWindows)
    {
        _ = Helper_WorkflowScreenshotWin32.GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == currentPid || sameProcessWindows.Contains(hwnd))
        {
            return true;
        }

        var owner = GetWindow(hwnd, GW_OWNER);
        for (var depth = 0; depth < 32 && owner != IntPtr.Zero; depth++)
        {
            if (sameProcessWindows.Contains(owner))
            {
                return true;
            }

            _ = Helper_WorkflowScreenshotWin32.GetWindowThreadProcessId(owner, out uint ownerPid);
            if (ownerPid == currentPid)
            {
                return true;
            }

            owner = GetWindow(owner, GW_OWNER);
        }

        return false;
    }

    private static bool IsAppWindowCandidate(IntPtr hwnd, IntPtr hostWindowHandle)
    {
        if (!IsWindowVisible(hwnd) || IsIconic(hwnd) || IsCloaked(hwnd))
        {
            return false;
        }

        if (!GetWindowRect(hwnd, out var rect)
            || rect.Right - rect.Left <= 0
            || rect.Bottom - rect.Top <= 0)
        {
            return false;
        }

        if (hwnd == hostWindowHandle)
        {
            return true;
        }

        if (Helper_WorkflowScreenshotWindowClassification.IsPopupWindow(hwnd))
        {
            return false;
        }

        var exStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        return (exStyle & (WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE)) == 0;
    }

    private static bool IsCloaked(IntPtr hwnd) =>
        Helper_WorkflowScreenshotWindowClassification.IsCloaked(hwnd);

    private byte[] CaptureWindowPng(IntPtr hwnd)
    {
        var basePng = CapturePngBytes(
            hwnd,
            preserveAlpha: false,
            cropToVisibleBounds: false,
            out var baseRect);
        if (Helper_WorkflowScreenshotWindowClassification.IsPopupWindow(hwnd, requireVisible: false))
        {
            return basePng;
        }

        var popupWindows = EnumeratePopupWindows(hwnd);
        if (popupWindows.Count == 0)
        {
            return basePng;
        }

        var overlays = new List<Model_WorkflowScreenshotPopupOverlay>();
        for (var index = popupWindows.Count - 1; index >= 0; index--)
        {
            var popup = popupWindows[index];
            if (!IsWindowCapturable(popup))
            {
                continue;
            }

            try
            {
                var popupPng = CapturePngBytes(
                    popup,
                    preserveAlpha: true,
                    cropToVisibleBounds: true,
                    out var popupContentRect);
                var dpi = GetDpiForWindow(popup);
                var dpiScale = dpi > 0 ? dpi / 96.0 : 1.0;
                overlays.Add(new Model_WorkflowScreenshotPopupOverlay(
                    popupPng,
                    popupContentRect.Left,
                    popupContentRect.Top,
                    (float)(8.0 * dpiScale)));
            }
            catch
            {
                // A popup can close between enumeration and capture.
            }
        }

        return overlays.Count == 0
            ? basePng
            : _popupComposer.Compose(basePng, baseRect.Left, baseRect.Top, overlays);
    }

    private static byte[] CapturePngBytes(
        IntPtr hwnd,
        bool preserveAlpha,
        bool cropToVisibleBounds,
        out RECT contentRect)
    {
        if (!IsWindow(hwnd))
        {
            throw new InvalidOperationException("The application window is no longer available.");
        }

        if (!GetWindowRect(hwnd, out var rect))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not read the application window bounds.");
        }

        var width = rect.Right - rect.Left;
        var height = rect.Bottom - rect.Top;
        if (width <= 0 || height <= 0)
        {
            throw new InvalidOperationException("The application window has no drawable area.");
        }

        contentRect = rect;

        IntPtr memoryDc = IntPtr.Zero;
        IntPtr dib = IntPtr.Zero;
        IntPtr previousObject = IntPtr.Zero;
        try
        {
            memoryDc = CreateCompatibleDC(IntPtr.Zero);
            if (memoryDc == IntPtr.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not create a capture device context.");
            }

            var bitmapInfo = new BITMAPINFO
            {
                bmiHeader = new BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
                    biWidth = width,
                    biHeight = -height,
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = 0,
                },
            };

            dib = CreateDIBSection(memoryDc, ref bitmapInfo, 0, out var pixelBits, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero || pixelBits == IntPtr.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not allocate a capture bitmap.");
            }

            previousObject = SelectObject(memoryDc, dib);
            var printed = PrintWindow(hwnd, memoryDc, PW_RENDERFULLCONTENT)
                || PrintWindow(hwnd, memoryDc, 0);
            if (!printed)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "PrintWindow failed for the application window.");
            }

            var pixels = new byte[width * height * 4];
            Marshal.Copy(pixelBits, pixels, 0, pixels.Length);
            if (!preserveAlpha || !HasVisibleAlpha(pixels))
            {
                for (var i = 3; i < pixels.Length; i += 4)
                {
                    pixels[i] = 255;
                }
            }

            var outputPixels = pixels;
            var outputWidth = width;
            var outputHeight = height;
            if (cropToVisibleBounds
                && TryGetVisibleContentRect(hwnd, rect, out var visibleRect))
            {
                var cropLeft = visibleRect.Left - rect.Left;
                var cropTop = visibleRect.Top - rect.Top;
                var cropWidth = visibleRect.Right - visibleRect.Left;
                var cropHeight = visibleRect.Bottom - visibleRect.Top;
                var cropped = new byte[cropWidth * cropHeight * 4];
                var stride = cropWidth * 4;
                for (var row = 0; row < cropHeight; row++)
                {
                    var sourceOffset = ((cropTop + row) * width + cropLeft) * 4;
                    Buffer.BlockCopy(pixels, sourceOffset, cropped, row * stride, stride);
                }

                outputPixels = cropped;
                outputWidth = cropWidth;
                outputHeight = cropHeight;
                contentRect = visibleRect;
            }

            var alphaType = preserveAlpha ? SKAlphaType.Unpremul : SKAlphaType.Opaque;
            var info = new SKImageInfo(outputWidth, outputHeight, SKColorType.Bgra8888, alphaType);
            using var bitmap = new SKBitmap(info);
            Marshal.Copy(outputPixels, 0, bitmap.GetPixels(), outputPixels.Length);
            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            return data.ToArray();
        }
        finally
        {
            if (previousObject != IntPtr.Zero && memoryDc != IntPtr.Zero)
            {
                SelectObject(memoryDc, previousObject);
            }

            if (dib != IntPtr.Zero)
            {
                DeleteObject(dib);
            }

            if (memoryDc != IntPtr.Zero)
            {
                DeleteDC(memoryDc);
            }
        }
    }

    private static bool HasVisibleAlpha(byte[] pixels)
    {
        for (var i = 3; i < pixels.Length; i += 4)
        {
            if (pixels[i] != 0)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryGetVisibleContentRect(IntPtr hwnd, RECT fullRect, out RECT visibleRect)
    {
        visibleRect = fullRect;
        try
        {
            var size = Marshal.SizeOf<RECT>();
            if (DwmGetWindowAttributeRect(
                    hwnd,
                    DWMWA_EXTENDED_FRAME_BOUNDS,
                    out var extended,
                    size) != 0)
            {
                return false;
            }

            if (extended.Right <= extended.Left
                || extended.Bottom <= extended.Top
                || extended.Left < fullRect.Left
                || extended.Top < fullRect.Top
                || extended.Right > fullRect.Right
                || extended.Bottom > fullRect.Bottom)
            {
                return false;
            }

            visibleRect = extended;
            return true;
        }
        catch
        {
            return false;
        }
    }
}
