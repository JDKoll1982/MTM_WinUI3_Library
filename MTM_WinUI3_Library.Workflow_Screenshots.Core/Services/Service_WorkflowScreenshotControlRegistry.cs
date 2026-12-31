using System.Globalization;
using System.Text.RegularExpressions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Assigns short stable IDs (<c>c1</c>, <c>c2</c>, …) to deduplicated, sanitized UI Automation
/// control descriptors. Seeding from an existing controls file keeps identities stable across resume.
/// </summary>
public sealed class Service_WorkflowScreenshotControlRegistry
{
    private static readonly Regex s_shortIdPattern = new(@"^c(\d+)$", RegexOptions.Compiled);

    private readonly Dictionary<string, Model_WorkflowScreenshotControlDescriptor> _controls =
        new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _idByDescriptor = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _idByIdentity = new(StringComparer.Ordinal);
    private int _nextNumber = 1;

    public Service_WorkflowScreenshotControlRegistry(Model_WorkflowScreenshotControlsFile? existing = null)
    {
        if (existing?.Controls is null)
        {
            return;
        }

        foreach (var pair in existing.Controls)
        {
            if (string.IsNullOrWhiteSpace(pair.Key) || pair.Value is null)
            {
                continue;
            }

            var descriptor = Normalize(pair.Value);
            _controls[pair.Key] = descriptor;
            _idByDescriptor[BuildDescriptorKey(descriptor)] = pair.Key;
            var identity = BuildIdentityKey(descriptor);
            if (identity is not null)
            {
                _idByIdentity[identity] = pair.Key;
            }

            if (s_shortIdPattern.Match(pair.Key) is { Success: true } match
                && int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                _nextNumber = Math.Max(_nextNumber, number + 1);
            }
        }
    }

    public int Count => _controls.Count;

    public IReadOnlyDictionary<string, Model_WorkflowScreenshotControlDescriptor> Controls => _controls;

    public bool Contains(string? controlId) =>
        !string.IsNullOrWhiteSpace(controlId) && _controls.ContainsKey(controlId);

    public string Register(Model_WorkflowScreenshotControlDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        var normalized = Normalize(descriptor);
        if (string.IsNullOrWhiteSpace(normalized.Type))
        {
            throw new ArgumentException("A control descriptor requires a control type.", nameof(descriptor));
        }

        var descriptorKey = BuildDescriptorKey(normalized);
        if (_idByDescriptor.TryGetValue(descriptorKey, out var existingId))
        {
            return existingId;
        }

        var identity = BuildIdentityKey(normalized);
        if (identity is not null && _idByIdentity.TryGetValue(identity, out var identityId))
        {
            // A repeated registration of the same control keeps its short ID and records the latest descriptor.
            _idByDescriptor.Remove(BuildDescriptorKey(_controls[identityId]));
            _controls[identityId] = normalized;
            _idByDescriptor[descriptorKey] = identityId;
            return identityId;
        }

        string id;
        do
        {
            id = "c" + _nextNumber.ToString(CultureInfo.InvariantCulture);
            _nextNumber++;
        }
        while (_controls.ContainsKey(id));

        _controls[id] = normalized;
        _idByDescriptor[descriptorKey] = id;
        if (identity is not null)
        {
            _idByIdentity[identity] = id;
        }

        return id;
    }

    public Model_WorkflowScreenshotControlsFile ToFile() => new()
    {
        SchemaVersion = Model_WorkflowScreenshotControlsFile.CurrentSchemaVersion,
        Controls = new Dictionary<string, Model_WorkflowScreenshotControlDescriptor>(_controls, StringComparer.Ordinal),
    };

    public static Model_WorkflowScreenshotControlDescriptor Normalize(Model_WorkflowScreenshotControlDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        var bounds = descriptor.Bounds is { Length: 4 } raw ? raw : [0, 0, 0, 0];
        return new Model_WorkflowScreenshotControlDescriptor
        {
            Type = Helper_WorkflowScreenshotEventSanitizer.SanitizeLabel(descriptor.Type, 64) ?? string.Empty,
            Name = Helper_WorkflowScreenshotEventSanitizer.SanitizeLabel(descriptor.Name),
            AutomationId = Helper_WorkflowScreenshotEventSanitizer.SanitizeLabel(descriptor.AutomationId),
            ClassName = Helper_WorkflowScreenshotEventSanitizer.SanitizeLabel(descriptor.ClassName),
            Bounds = [Math.Max(0, bounds[0]), Math.Max(0, bounds[1]), Math.Max(0, bounds[2]), Math.Max(0, bounds[3])],
            WindowLabel = Helper_WorkflowScreenshotEventSanitizer.SanitizeLabel(descriptor.WindowLabel),
        };
    }

    private static string BuildDescriptorKey(Model_WorkflowScreenshotControlDescriptor descriptor) =>
        string.Join(
            "\u001f",
            descriptor.Type,
            descriptor.Name ?? string.Empty,
            descriptor.AutomationId ?? string.Empty,
            descriptor.ClassName ?? string.Empty,
            string.Join(",", descriptor.Bounds.Select(value => value.ToString(CultureInfo.InvariantCulture))),
            descriptor.WindowLabel ?? string.Empty);

    private static string? BuildIdentityKey(Model_WorkflowScreenshotControlDescriptor descriptor) =>
        string.IsNullOrWhiteSpace(descriptor.AutomationId)
            ? null
            : string.Join(
                "\u001f",
                descriptor.Type,
                descriptor.AutomationId,
                descriptor.WindowLabel ?? string.Empty);
}
