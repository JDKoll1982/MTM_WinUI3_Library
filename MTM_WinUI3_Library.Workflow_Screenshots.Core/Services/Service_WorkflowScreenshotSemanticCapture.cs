using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Converts host-observed pointer, navigation-key and text-field activity into approved semantic
/// interaction records for the active capture session. It never persists a typing stream: only
/// mouse clicks/wheel, navigation keys represented once as click-equivalent invoke events, and
/// coalesced text commits are recorded. Free text is written only for fields the host declares as
/// synthetic test data; passwords and secrets are always redacted. The same contract applies to
/// screenshot and video sessions.
/// </summary>
public sealed class Service_WorkflowScreenshotSemanticCapture
{
    private readonly Service_WorkflowScreenshotSession _session;
    private Model_WorkflowScreenshotControlObservation? _activeText;
    private string? _draftValue;
    private bool _hasUncommittedEdit;

    public Service_WorkflowScreenshotSemanticCapture(
        Service_WorkflowScreenshotSession session,
        Enum_WorkflowScreenshotCaptureMode captureMode = Enum_WorkflowScreenshotCaptureMode.Screenshots)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        CaptureMode = captureMode;
    }

    public Enum_WorkflowScreenshotCaptureMode CaptureMode { get; }

    public bool HasPendingTextEdit => _activeText is not null && _hasUncommittedEdit;

    /// <summary>Records a primary mouse click or double-click; the pointer target wins over focus.</summary>
    public Model_WorkflowScreenshotActivityEvent? ObserveMouseClick(
        string? button,
        bool isDoubleClick,
        Model_WorkflowScreenshotControlObservation? target,
        Model_WorkflowScreenshotControlObservation? focused,
        string? windowTitle = null)
    {
        var normalizedButton = NormalizeButton(button);
        if (normalizedButton is null)
        {
            return null;
        }

        if (!EnsureActive())
        {
            return null;
        }

        var observed = target ?? focused;
        if (_activeText is not null && (observed is null || !IsSameControl(_activeText, observed)))
        {
            CommitPendingText(windowTitle);
        }

        var controlId = observed is null ? null : _session.RegisterControl(observed.Descriptor);
        var activityEvent = _session.AddActivityEvent(
            Enum_WorkflowScreenshotActivityCategory.Interaction,
            "invoke",
            configure: item =>
            {
                item.ControlId = controlId;
                item.Button = normalizedButton;
                item.WindowTitle = ResolveWindowLabel(observed, windowTitle);
                if (isDoubleClick)
                {
                    item.DoubleClick = true;
                }
            });
        PersistIfRecorded(activityEvent);
        return activityEvent;
    }

    /// <summary>Records a mouse wheel interaction with its delta.</summary>
    public Model_WorkflowScreenshotActivityEvent? ObserveMouseWheel(
        int wheelDelta,
        Model_WorkflowScreenshotControlObservation? target,
        Model_WorkflowScreenshotControlObservation? focused,
        string? windowTitle = null)
    {
        if (!EnsureActive())
        {
            return null;
        }

        var observed = target ?? focused;
        var controlId = observed is null ? null : _session.RegisterControl(observed.Descriptor);
        var activityEvent = _session.AddActivityEvent(
            Enum_WorkflowScreenshotActivityCategory.Interaction,
            "wheel",
            configure: item =>
            {
                item.ControlId = controlId;
                item.WheelDelta = wheelDelta;
                item.WindowTitle = ResolveWindowLabel(observed, windowTitle);
            });
        PersistIfRecorded(activityEvent);
        return activityEvent;
    }

    /// <summary>
    /// Records an approved key press. Tab, Enter and the four arrow keys become one
    /// click-equivalent invoke event carrying the key name, modifiers and focused control. Any other
    /// key is ignored so no unrestricted typing stream can be captured.
    /// </summary>
    public Model_WorkflowScreenshotActivityEvent? ObserveKeyPress(
        string? key,
        string? modifiers,
        Model_WorkflowScreenshotControlObservation? focused,
        string? windowTitle = null)
    {
        var navigationKey = NormalizeNavigationKey(key);
        if (navigationKey is null || !EnsureActive())
        {
            return null;
        }

        if (_activeText is not null
            && navigationKey is "Tab" or "Enter"
            && (focused is null || IsSameControl(_activeText, focused)))
        {
            CommitPendingText(windowTitle);
        }

        var controlId = focused is null ? null : _session.RegisterControl(focused.Descriptor);
        var activityEvent = _session.AddActivityEvent(
            Enum_WorkflowScreenshotActivityCategory.Interaction,
            "invoke",
            configure: item =>
            {
                item.ControlId = controlId;
                item.Key = navigationKey;
                item.Modifiers = Helper_WorkflowScreenshotEventSanitizer.SanitizeLabel(modifiers, 48);
                item.WindowTitle = ResolveWindowLabel(focused, windowTitle);
            });
        PersistIfRecorded(activityEvent);
        return activityEvent;
    }

    /// <summary>
    /// Tracks a text-field draft in memory only. Nothing is written while the operator types; a
    /// sensitive or non-synthetic draft is discarded immediately.
    /// </summary>
    public void ObserveTextChanged(Model_WorkflowScreenshotControlObservation control, string? draftValue)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (!EnsureActive())
        {
            return;
        }

        if (_activeText is not null && !IsSameControl(_activeText, control))
        {
            CommitPendingText(null);
        }

        _activeText = control;
        if (IsSensitive(control))
        {
            _draftValue = null;
        }
        else if (control.IsDeclaredSyntheticData)
        {
            _draftValue = draftValue;
        }
        else
        {
            // Undeclared free text is discarded immediately and never retained in memory.
            _draftValue = null;
        }

        _hasUncommittedEdit = true;
    }

    /// <summary>Commits the pending text field when keyboard focus leaves it.</summary>
    public Model_WorkflowScreenshotActivityEvent? ObserveFocusChanged(
        Model_WorkflowScreenshotControlObservation? newFocus,
        string? windowTitle = null)
    {
        if (!EnsureActive())
        {
            return null;
        }

        if (_activeText is not null && (newFocus is null || !IsSameControl(_activeText, newFocus)))
        {
            var committed = CommitPendingText(windowTitle);
            _activeText = newFocus is { IsTextInput: true } ? newFocus : null;
            _draftValue = null;
            _hasUncommittedEdit = false;
            return committed;
        }

        if (_activeText is null && newFocus is { IsTextInput: true })
        {
            _activeText = newFocus;
            _draftValue = null;
            _hasUncommittedEdit = false;
        }

        return null;
    }

    /// <summary>
    /// Commits the pending text field on an unrelated UI change. Changes inside the active text
    /// box do not emit a commit, and repeated notifications are coalesced.
    /// </summary>
    public Model_WorkflowScreenshotActivityEvent? ObserveUiChange(
        bool isInsideActiveTextBox,
        string? windowTitle = null)
    {
        if (!EnsureActive() || isInsideActiveTextBox)
        {
            return null;
        }

        return CommitPendingText(windowTitle);
    }

    private bool EnsureActive()
    {
        if (_session.IsActive)
        {
            return true;
        }

        _activeText = null;
        _draftValue = null;
        _hasUncommittedEdit = false;
        return false;
    }

    private Model_WorkflowScreenshotActivityEvent? CommitPendingText(string? windowTitle)
    {
        if (_activeText is null || !_hasUncommittedEdit)
        {
            return null;
        }

        var active = _activeText;
        var controlId = _session.RegisterControl(active.Descriptor);
        if (controlId is null)
        {
            _activeText = null;
            _draftValue = null;
            _hasUncommittedEdit = false;
            return null;
        }

        var syntheticValue = !IsSensitive(active) && active.IsDeclaredSyntheticData
            ? _draftValue
            : null;
        var activityEvent = _session.AddActivityEvent(
            Enum_WorkflowScreenshotActivityCategory.Interaction,
            "commit",
            configure: item =>
            {
                item.ControlId = controlId;
                item.WindowTitle = ResolveWindowLabel(active, windowTitle);
                if (syntheticValue is not null)
                {
                    item.Value = syntheticValue;
                }
                else
                {
                    item.Redacted = true;
                }
            });
        _draftValue = null;
        _hasUncommittedEdit = false;
        PersistIfRecorded(activityEvent);
        return activityEvent;
    }

    private void PersistIfRecorded(Model_WorkflowScreenshotActivityEvent? activityEvent)
    {
        if (activityEvent is not null)
        {
            _session.SaveActivityLog();
        }
    }

    private static bool IsSensitive(Model_WorkflowScreenshotControlObservation observation)
    {
        if (observation.IsSensitive)
        {
            return true;
        }

        var descriptor = observation.Descriptor;
        return ContainsPasswordMarker(descriptor.Type)
            || ContainsPasswordMarker(descriptor.ClassName)
            || ContainsPasswordMarker(descriptor.AutomationId);
    }

    private static bool ContainsPasswordMarker(string? value) =>
        !string.IsNullOrEmpty(value)
        && (value.Contains("Password", StringComparison.OrdinalIgnoreCase)
            || value.Contains("Secret", StringComparison.OrdinalIgnoreCase));

    private static bool IsSameControl(
        Model_WorkflowScreenshotControlObservation left,
        Model_WorkflowScreenshotControlObservation right) =>
        string.Equals(ObservationKey(left), ObservationKey(right), StringComparison.Ordinal);

    private static string ObservationKey(Model_WorkflowScreenshotControlObservation observation)
    {
        var descriptor = Service_WorkflowScreenshotControlRegistry.Normalize(observation.Descriptor);
        return string.Join(
            "\u001f",
            descriptor.Type,
            string.IsNullOrWhiteSpace(descriptor.AutomationId) ? descriptor.Name ?? string.Empty : descriptor.AutomationId,
            descriptor.ClassName ?? string.Empty,
            descriptor.WindowLabel ?? string.Empty);
    }

    private static string? ResolveWindowLabel(Model_WorkflowScreenshotControlObservation? observation, string? windowTitle)
    {
        var label = observation?.Descriptor.WindowLabel;
        if (string.IsNullOrWhiteSpace(label))
        {
            label = windowTitle;
        }

        return Helper_WorkflowScreenshotEventSanitizer.SanitizeLabel(label);
    }

    private static string? NormalizeButton(string? button)
    {
        var value = (button ?? string.Empty).Trim().ToLowerInvariant();
        return value is "left" or "right" or "middle" ? value : null;
    }

    private static string? NormalizeNavigationKey(string? key)
    {
        var value = (key ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            return null;
        }

        if (value.StartsWith("Arrow", StringComparison.OrdinalIgnoreCase) && value.Length > 5)
        {
            value = value[5..];
        }
        else if (value.EndsWith("Arrow", StringComparison.OrdinalIgnoreCase) && value.Length > 5)
        {
            value = value[..^5];
        }

        return value.ToUpperInvariant() switch
        {
            "TAB" => "Tab",
            "ENTER" or "RETURN" => "Enter",
            "LEFT" => "Left",
            "RIGHT" => "Right",
            "UP" => "Up",
            "DOWN" => "Down",
            _ => null,
        };
    }
}
