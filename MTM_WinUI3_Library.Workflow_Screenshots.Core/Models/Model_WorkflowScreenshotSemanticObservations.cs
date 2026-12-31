namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

/// <summary>
/// One observed UI Automation control plus the host's classification of the field. The semantic
/// capture records free-text values only when the host declares the field as synthetic test data
/// and the field is not sensitive; passwords and secrets are always redacted.
/// </summary>
public sealed class Model_WorkflowScreenshotControlObservation
{
    public Model_WorkflowScreenshotControlDescriptor Descriptor { get; init; } = new();

    /// <summary>True for PasswordBox or other secret fields; their drafts are never retained or written.</summary>
    public bool IsSensitive { get; init; }

    /// <summary>True only for fields the host declares as synthetic test data whose committed value may be logged.</summary>
    public bool IsDeclaredSyntheticData { get; init; }

    /// <summary>True for text-entry controls that can produce a commit event.</summary>
    public bool IsTextInput { get; init; }
}
