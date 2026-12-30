using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

namespace MTM_WinUI3_Library.Workflow_Screenshots.ViewModels;

public partial class ViewModel_WorkflowScreenshots_Review : ObservableObject
{
    private readonly Service_WorkflowScreenshotReview _reviewService;
    private readonly string _workflowDirectory;
    private Model_WorkflowScreenshotReviewState? _state;
    private bool _isSyncingEditor;
    private bool _showOriginal;
    private bool _isActualSize;

    public ViewModel_WorkflowScreenshots_Review(
        Service_WorkflowScreenshotReview reviewService,
        string workflowDirectory)
    {
        _reviewService = reviewService ?? throw new ArgumentNullException(nameof(reviewService));
        _workflowDirectory = workflowDirectory ?? throw new ArgumentNullException(nameof(workflowDirectory));
        DecisionOptions = Enum.GetNames<Enum_WorkflowScreenshotReviewDecision>();
        Load();
    }

    public ObservableCollection<Model_WorkflowScreenshotReviewFrame> Frames { get; } = [];

    public IReadOnlyList<string> DecisionOptions { get; }

    [ObservableProperty]
    public partial Model_WorkflowScreenshotReviewFrame? SelectedFrame { get; set; }

    [ObservableProperty]
    public partial BitmapImage? PreviewImage { get; set; }

    [ObservableProperty]
    public partial Stretch PreviewStretch { get; set; } = Stretch.Uniform;

    [ObservableProperty]
    public partial string HeaderTitle { get; set; } = "Review a tutorial image";

    [ObservableProperty]
    public partial string HeaderSubtitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SelectionSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ReviewNotes { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string BlockingIssuesText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ChecklistSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string PreviewModeText { get; set; } = "Fit · Rendered";

    [ObservableProperty]
    public partial string PreviewAutomationName { get; set; } = "No frame selected";

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = "Draft only · Resolve flagged frames before export.";

    [ObservableProperty]
    public partial bool SelectedForReview { get; set; }

    [ObservableProperty]
    public partial string SelectedFrameVisibleState { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SelectedFrameAltText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SelectedFrameInstruction { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SelectedFramePrivacyDisposition { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SelectedFrameIssue { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool SelectedFrameBlocking { get; set; }

    [ObservableProperty]
    public partial int SelectedDecisionIndex { get; set; }

    public Visibility PreviewImageVisibility => PreviewImage is null ? Visibility.Collapsed : Visibility.Visible;

    public void Load()
    {
        _state = _reviewService.Load(_workflowDirectory);
        var previousSource = SelectedFrame?.SourceFileName;
        _isSyncingEditor = true;
        try
        {
            Frames.Clear();
            foreach (var frame in _state.Frames)
            {
                Frames.Add(frame);
            }

            SelectedFrame = Frames.FirstOrDefault(frame =>
                    string.Equals(frame.SourceFileName, previousSource, StringComparison.OrdinalIgnoreCase))
                ?? Frames.FirstOrDefault();
        }
        finally
        {
            _isSyncingEditor = false;
        }

        SyncEditorFromSelection();
        UpdateSummary();
    }

    public void SaveDraft()
    {
        if (_state is null)
        {
            return;
        }

        ApplyEditorToSelectedChoice();
        try
        {
            _reviewService.SaveSidecar(_state.WorkflowDirectory, _state.Sidecar);
            StatusMessage = "Draft saved. Resolve flagged frames before export.";
            Load();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            StatusMessage = $"Could not save the review sidecar: {ex.Message}";
        }
    }

    public void SelectPrevious()
    {
        if (SelectedFrame is null || Frames.Count == 0)
        {
            return;
        }

        var index = Frames.IndexOf(SelectedFrame);
        SelectedFrame = Frames[(index - 1 + Frames.Count) % Frames.Count];
    }

    public void SelectNext()
    {
        if (SelectedFrame is null || Frames.Count == 0)
        {
            return;
        }

        var index = Frames.IndexOf(SelectedFrame);
        SelectedFrame = Frames[(index + 1) % Frames.Count];
    }

    public void SetOriginalView()
    {
        _showOriginal = true;
        LoadPreview();
    }

    public void SetRenderedView()
    {
        _showOriginal = false;
        LoadPreview();
    }

    public void SetFitMode()
    {
        _isActualSize = false;
        PreviewStretch = Stretch.Uniform;
        UpdatePreviewModeText();
    }

    public void SetActualSizeMode()
    {
        _isActualSize = true;
        PreviewStretch = Stretch.None;
        UpdatePreviewModeText();
    }

    partial void OnSelectedFrameChanged(Model_WorkflowScreenshotReviewFrame? value)
    {
        SyncEditorFromSelection();
        LoadPreview();
        UpdateSummary();
    }

    partial void OnSelectedForReviewChanged(bool value) => OnChoiceEdited();

    partial void OnSelectedFrameVisibleStateChanged(string value) => OnChoiceEdited();

    partial void OnSelectedFrameAltTextChanged(string value) => OnChoiceEdited();

    partial void OnSelectedFrameInstructionChanged(string value) => OnChoiceEdited();

    partial void OnSelectedFramePrivacyDispositionChanged(string value) => OnChoiceEdited();

    partial void OnSelectedFrameIssueChanged(string value) => OnChoiceEdited();

    partial void OnSelectedFrameBlockingChanged(bool value) => OnChoiceEdited();

    partial void OnSelectedDecisionIndexChanged(int value) => OnChoiceEdited();

    private void OnChoiceEdited()
    {
        if (_isSyncingEditor)
        {
            return;
        }

        ApplyEditorToSelectedChoice();
        UpdateSummary();
    }

    private void SyncEditorFromSelection()
    {
        _isSyncingEditor = true;
        try
        {
            if (SelectedFrame is null)
            {
                SelectedForReview = false;
                SelectedFrameVisibleState = string.Empty;
                SelectedFrameAltText = string.Empty;
                SelectedFrameInstruction = string.Empty;
                SelectedFramePrivacyDisposition = string.Empty;
                SelectedFrameIssue = string.Empty;
                SelectedFrameBlocking = false;
                SelectedDecisionIndex = 0;
                return;
            }

            var choice = SelectedFrame.Choice;
            SelectedForReview = choice.Selected;
            SelectedFrameVisibleState = choice.VisibleState ?? string.Empty;
            SelectedFrameAltText = choice.AltText ?? string.Empty;
            SelectedFrameInstruction = choice.Instruction ?? string.Empty;
            SelectedFramePrivacyDisposition = choice.PrivacyDisposition ?? string.Empty;
            SelectedFrameIssue = choice.Issue ?? string.Empty;
            SelectedFrameBlocking = choice.Blocking;
            var decisionIndex = Array.IndexOf(DecisionOptions.ToArray(), choice.Decision.ToString());
            SelectedDecisionIndex = Math.Max(0, decisionIndex);
        }
        finally
        {
            _isSyncingEditor = false;
        }
    }

    private void ApplyEditorToSelectedChoice()
    {
        if (SelectedFrame is null)
        {
            return;
        }

        var choice = SelectedFrame.Choice;
        choice.Selected = SelectedForReview;
        choice.VisibleState = NullIfBlank(SelectedFrameVisibleState);
        choice.AltText = NullIfBlank(SelectedFrameAltText);
        choice.Instruction = NullIfBlank(SelectedFrameInstruction);
        choice.PrivacyDisposition = NullIfBlank(SelectedFramePrivacyDisposition);
        choice.Issue = NullIfBlank(SelectedFrameIssue);
        choice.Blocking = SelectedFrameBlocking;
        if (SelectedDecisionIndex >= 0 && SelectedDecisionIndex < DecisionOptions.Count)
        {
            choice.Decision = Enum.Parse<Enum_WorkflowScreenshotReviewDecision>(
                DecisionOptions[SelectedDecisionIndex],
                ignoreCase: false);
        }
    }

    private void LoadPreview()
    {
        if (SelectedFrame is null)
        {
            PreviewImage = null;
            PreviewAutomationName = "No frame selected";
            UpdatePreviewModeText();
            OnPropertyChanged(nameof(PreviewImageVisibility));
            return;
        }

        var path = _showOriginal || string.IsNullOrWhiteSpace(SelectedFrame.RenderedPath)
            ? SelectedFrame.RawPath
            : SelectedFrame.RenderedPath!;
        if (!File.Exists(path))
        {
            PreviewImage = null;
        }
        else
        {
            var bitmap = new BitmapImage();
            bitmap.UriSource = new Uri(Path.GetFullPath(path));
            PreviewImage = bitmap;
        }

        PreviewAutomationName = SelectedFrame.Choice.AltText
            ?? SelectedFrame.StepName
            ?? SelectedFrame.SourceFileName;
        UpdatePreviewModeText();
        OnPropertyChanged(nameof(PreviewImageVisibility));
    }

    private void UpdatePreviewModeText()
    {
        PreviewModeText =
            $"{(_isActualSize ? "Actual size" : "Fit")} · {(_showOriginal ? "Original" : "Rendered")}";
    }

    private void UpdateSummary()
    {
        if (_state is null)
        {
            return;
        }

        var selectedCount = _state.Frames.Count(frame => frame.Choice.Selected);
        HeaderSubtitle = SelectedFrame is null
            ? $"{_state.WorkflowName} / {_state.Frames.Count:000} captured frames"
            : $"{_state.WorkflowName} / {SelectedFrame.StepLabel} of {_state.Frames.Count:000}";
        SelectionSummary = $"{_state.Frames.Count} captured frames / {selectedCount} selected for review";
        BlockingIssuesText = _state.BlockingIssues.Count == 0
            ? string.Empty
            : string.Join("\n", _state.BlockingIssues.Select(issue => "• " + issue));
        ReviewNotes = string.Join(
            "\n",
            _state.Warnings.Select(warning => "• " + warning)
                .Concat(_state.Frames.Where(frame => frame.Issues.Count > 0)
                    .SelectMany(frame => frame.Issues)
                    .Where(issue => !_state.BlockingIssues.Contains(issue))
                    .Select(issue => "• " + issue)
                    .Distinct()));
        var remaining = _state.BlockingIssues.Count + _state.Warnings.Count;
        ChecklistSummary = remaining == 0
            ? "All checks clear"
            : $"{remaining} check(s) remaining";
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
