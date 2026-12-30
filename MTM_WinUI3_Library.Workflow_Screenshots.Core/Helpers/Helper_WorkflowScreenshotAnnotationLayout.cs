using SkiaSharp;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;

internal static class Helper_WorkflowScreenshotAnnotationLayout
{
    public const float CaptionFontSize = 20f;
    public const float CaptionPaddingHorizontal = 12f;
    public const float CaptionPaddingVertical = 8f;
    public const float CaptionLineHeight = 26f;
    public const float BadgeSize = 30f;

    private static readonly SKTypeface s_boldTypeface =
        SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold) ?? SKTypeface.Default;

    private static readonly SKTypeface s_regularTypeface =
        SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Normal) ?? SKTypeface.Default;

    public static float MeasureText(string text, float fontSize, bool bold)
    {
        using var font = new SKFont(bold ? s_boldTypeface : s_regularTypeface, fontSize);
        return font.MeasureText(text, out _);
    }

    public static SKSize MeasureCaptionPanel(string text)
    {
        var normalized = (text ?? string.Empty).Replace("\r\n", "\n");
        var lines = normalized.Split('\n');
        var widest = 0f;
        foreach (var line in lines)
        {
            widest = MathF.Max(widest, MeasureText(line, CaptionFontSize, bold: true));
        }

        return new SKSize(
            widest + CaptionPaddingHorizontal * 2,
            lines.Length * CaptionLineHeight + CaptionPaddingVertical * 2);
    }
}
