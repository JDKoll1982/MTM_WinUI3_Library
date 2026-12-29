using SkiaSharp;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;

public static class Helper_WorkflowScreenshotBitmap
{
    public static SKBitmap Decode(byte[] imageBytes)
    {
        ArgumentNullException.ThrowIfNull(imageBytes);
        using var stream = new MemoryStream(imageBytes, writable: false);
        return Decode(stream);
    }

    public static SKBitmap Load(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        using var stream = File.OpenRead(filePath);
        return Decode(stream);
    }

    private static SKBitmap Decode(Stream stream)
    {
        using var codec = SKCodec.Create(stream)
            ?? throw new InvalidDataException("The image could not be decoded.");
        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        var bitmap = new SKBitmap(info);
        var result = codec.GetPixels(info, bitmap.GetPixels());
        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            bitmap.Dispose();
            throw new InvalidDataException($"The image could not be decoded (codec result: {result}).");
        }

        return bitmap;
    }
}
