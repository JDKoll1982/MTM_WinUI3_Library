using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using System.Xml;
using SkiaSharp;
using Svg.Skia;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Helpers;

internal static class Helper_FactoryWayfindingPlanImage
{
    private static readonly Regex UnsafeSvgPattern = new(
        @"<!DOCTYPE|<!ENTITY|<script|href|@import|url\((?!#)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly ConcurrentDictionary<string, CachedPlan> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static byte[] LoadRasterBytes(string planPath, string plan)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(planPath);
        var info = new FileInfo(planPath);
        if (!info.Exists)
        {
            throw new FileNotFoundException($"Plan file '{Path.GetFileName(planPath)}' was not found.", planPath);
        }

        var key = info.FullName;
        if (Cache.TryGetValue(key, out var cached) &&
            cached.LastWriteUtc == info.LastWriteTimeUtc &&
            cached.Length == info.Length)
        {
            return cached.Bytes;
        }

        byte[] bytes;
        if (plan.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
        {
            bytes = RasterizeSvg(planPath);
        }
        else
        {
            bytes = File.ReadAllBytes(planPath);
        }

        Cache[key] = new CachedPlan(info.LastWriteTimeUtc, info.Length, bytes);
        return bytes;
    }

    private static byte[] RasterizeSvg(string planPath)
    {
        var text = File.ReadAllText(planPath);
        if (UnsafeSvgPattern.IsMatch(text))
        {
            throw new InvalidDataException("SVG plan contains scripts, entities, links or external references.");
        }

        var readerSettings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true,
        };
        using var stringReader = new StringReader(text);
        using var reader = XmlReader.Create(stringReader, readerSettings);
        using var svg = new SKSvg();
        var picture = svg.Load(reader);
        if (picture is null)
        {
            throw new InvalidDataException("SVG plan could not be rendered.");
        }

        using var stream = new MemoryStream();
        if (!svg.Save(stream, SKColors.White, SKEncodedImageFormat.Png, 100, 1f, 1f))
        {
            throw new InvalidDataException("SVG plan could not be rasterized to PNG.");
        }

        return stream.ToArray();
    }

    private sealed record CachedPlan(DateTime LastWriteUtc, long Length, byte[] Bytes);
}
