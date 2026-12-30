using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Keeps a bounded history of contextual workflow-trigger signals (window title, page navigation,
/// host call) so the initialize window can resolve the current workflow context when it opens
/// after the signal has already fired.
/// </summary>
public sealed class Service_WorkflowScreenshotTriggerSignalHistory
{
    public const int DefaultCapacity = 32;

    private readonly object _sync = new();
    private readonly List<Model_WorkflowScreenshotTriggerSignal> _signals = [];
    private readonly int _capacity;

    public Service_WorkflowScreenshotTriggerSignalHistory(int capacity = DefaultCapacity)
    {
        _capacity = Math.Max(1, capacity);
    }

    public void Record(Model_WorkflowScreenshotTriggerSignal signal)
    {
        ArgumentNullException.ThrowIfNull(signal);
        if (!IsReplayable(signal.Kind))
        {
            return;
        }

        lock (_sync)
        {
            _signals.Add(signal);
            if (_signals.Count > _capacity)
            {
                _signals.RemoveRange(0, _signals.Count - _capacity);
            }
        }
    }

    public IReadOnlyList<Model_WorkflowScreenshotTriggerSignal> Snapshot()
    {
        lock (_sync)
        {
            return _signals.Count == 0 ? [] : _signals.ToArray();
        }
    }

    public static bool IsReplayable(Enum_WorkflowScreenshotTriggerKind kind) =>
        kind is Enum_WorkflowScreenshotTriggerKind.WindowTitle
            or Enum_WorkflowScreenshotTriggerKind.PageNavigation
            or Enum_WorkflowScreenshotTriggerKind.HostCall;
}
