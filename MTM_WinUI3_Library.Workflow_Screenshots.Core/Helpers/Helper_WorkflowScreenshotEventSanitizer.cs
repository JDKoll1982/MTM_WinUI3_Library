using System.Text;
using System.Text.RegularExpressions;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;

/// <summary>
/// Reduces host-supplied labels, messages and properties to a bounded, privacy-safe form before
/// they are persisted in the activity log or controls companion.
/// </summary>
public static class Helper_WorkflowScreenshotEventSanitizer
{
    public const int DefaultLabelLength = 120;
    public const int DefaultMessageLength = 300;
    public const int DefaultPropertyLength = 200;
    public const string RedactedPlaceholder = "[redacted]";

    private static readonly Regex s_sensitiveKeyPattern = new(
        @"password|passwd|pwd|secret|token|credential|api[-_ ]?key|connection[-_ ]?string|authorization",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex s_secretAssignmentPattern = new(
        @"\b(password|passwd|pwd|secret|token|api[-_]?key)\b(\s*[=:]\s*)([""']?)[^\s""';,]+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string? SanitizeLabel(string? value, int maxLength = DefaultLabelLength) =>
        SanitizeText(value, maxLength);

    public static string? SanitizeText(string? value, int maxLength = DefaultMessageLength)
    {
        if (string.IsNullOrWhiteSpace(value) || maxLength < 1)
        {
            return null;
        }

        var redacted = s_secretAssignmentPattern.Replace(value, "$1$2$3" + RedactedPlaceholder);
        var builder = new StringBuilder(Math.Min(redacted.Length, maxLength));
        var pendingSpace = false;
        foreach (var character in redacted)
        {
            if (char.IsControl(character) || char.IsWhiteSpace(character))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                if (builder.Length >= maxLength)
                {
                    break;
                }

                builder.Append(' ');
                pendingSpace = false;
            }

            if (builder.Length >= maxLength)
            {
                break;
            }

            builder.Append(character);
        }

        return builder.Length == 0 ? null : builder.ToString();
    }

    public static string SanitizeSeverity(string? severity)
    {
        var text = (severity ?? string.Empty).Trim();
        return text.Length is > 0 and <= 16 && text.All(char.IsLetter) ? text : "Information";
    }

    public static string? SanitizePropertyKey(string? key)
    {
        var text = SanitizeLabel(key, 64);
        if (text is null)
        {
            return null;
        }

        return text.All(character => char.IsLetterOrDigit(character) || character is '.' or '_' or '-' or ' ')
            ? text
            : null;
    }

    public static string? SanitizeExceptionType(Exception? exception) =>
        exception is null ? null : SanitizeLabel(exception.GetType().FullName, 180);

    public static string? SanitizeExceptionMessage(Exception? exception) =>
        exception is null ? null : RedactedPlaceholder;

    public static bool IsSensitivePropertyKey(string? key) =>
        !string.IsNullOrWhiteSpace(key) && s_sensitiveKeyPattern.IsMatch(key);

    public static object? SanitizePropertyValue(string key, object? value)
    {
        if (IsSensitivePropertyKey(key))
        {
            return RedactedPlaceholder;
        }

        return value switch
        {
            null => null,
            string text => SanitizeText(text, DefaultPropertyLength),
            bool or byte or sbyte or short or ushort or int or uint or long or ulong
                or float or double or decimal or DateTime or DateTimeOffset or Guid => value,
            Enum enumValue => enumValue.ToString(),
            _ => RedactedPlaceholder,
        };
    }
}
