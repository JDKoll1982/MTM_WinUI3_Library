using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Contracts;
using SkiaSharp;
using static MTM_WinUI3_Library.Workflow_Screenshots.Services.Helper_WorkflowScreenshotWin32;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Services;

/// <summary>
/// Captures the host application's own top-level window via PrintWindow (PW_RENDERFULLCONTENT).
/// </summary>
public sealed class Service_WorkflowScreenshotWindowCapture : ICapture_WorkflowScreenshotWindow
{
    public Task<byte[]> CapturePngAsync(IntPtr windowHandle, CancellationToken cancellationToken = default)
    {
        return Task.Run(() => CapturePng(windowHandle), cancellationToken);
    }

    public bool IsWindowCapturable(IntPtr windowHandle) =>
        windowHandle != IntPtr.Zero
        && IsWindow(windowHandle)
        && IsWindowVisible(windowHandle)
        && !IsIconic(windowHandle);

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

    private static byte[] CapturePng(IntPtr hwnd)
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
            for (var i = 3; i < pixels.Length; i += 4)
            {
                pixels[i] = 255;
            }

            var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque);
            using var bitmap = new SKBitmap(info);
            Marshal.Copy(pixels, 0, bitmap.GetPixels(), pixels.Length);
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
}
