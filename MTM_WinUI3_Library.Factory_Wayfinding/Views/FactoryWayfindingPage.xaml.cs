using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using MTM_WinUI3_Library.Factory_Wayfinding.Core;
using MTM_WinUI3_Library.Factory_Wayfinding.Models;
using MTM_WinUI3_Library.Factory_Wayfinding.ViewModels;
using Windows.System;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Views;

/// <summary>
/// Reusable read-only employee wayfinding workflow: local map, search, details, route steps
/// and a back stack. Hosts supply a map snapshot (or local path) through AddFactoryWayfinding
/// and supply positioning samples through the view model or a later check-in UI.
/// </summary>
public sealed partial class FactoryWayfindingPage : Page
{
    private bool _subscribed;
    private bool _initialized;
    private bool _syncingQuery;
    private bool _syncingSelection;
    private ScrollViewer? _resultsScrollViewer;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _scrollCommitTimer;
    private bool _scrollTimerInitialized;
    private double _pendingScrollOffset;
    private DateTime _suppressScrollUntilUtc;

    public FactoryWayfindingPage(ViewModel_FactoryWayfinding viewModel)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        ViewModel.AttachDispatcher(DispatcherQueue);
        Loaded += OnPageLoaded;
        Unloaded += OnPageUnloaded;
    }

    public ViewModel_FactoryWayfinding ViewModel { get; }

    private void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        EnsureScrollTimer();
        if (!_subscribed)
        {
            ViewModel.PropertyChanged += OnViewModelPropertyChanged;
            ViewModel.AssetFocusRequested += OnAssetFocusRequested;
            ViewModel.RouteFocusRequested += OnRouteFocusRequested;
            ViewModel.ScrollRestoreRequested += OnScrollRestoreRequested;
            _subscribed = true;
        }

        SyncQueryFromViewModel();
        SyncResultsSelection();
        AttachResultsScrollViewer();

        if (!_initialized)
        {
            _initialized = true;
            if (!ViewModel.IsInitialized)
            {
                _ = InitializeViewModelAsync();
            }
        }
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        if (_subscribed)
        {
            ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            ViewModel.AssetFocusRequested -= OnAssetFocusRequested;
            ViewModel.RouteFocusRequested -= OnRouteFocusRequested;
            ViewModel.ScrollRestoreRequested -= OnScrollRestoreRequested;
            _subscribed = false;
        }

        _scrollCommitTimer?.Stop();
        DetachResultsScrollViewer();
        ViewModel.CancelPendingWork();
        ViewModel.EndPositionSession();
    }

    private void EnsureScrollTimer()
    {
        if (_scrollCommitTimer is null)
        {
            _scrollCommitTimer = DispatcherQueue.CreateTimer();
        }

        if (_scrollTimerInitialized)
        {
            return;
        }

        _scrollCommitTimer.Interval = TimeSpan.FromMilliseconds(150);
        _scrollCommitTimer.IsRepeating = false;
        _scrollCommitTimer.Tick += OnScrollCommitTimerTick;
        _scrollTimerInitialized = true;
    }

    private void OnScrollCommitTimerTick(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args)
    {
        if (DateTime.UtcNow < _suppressScrollUntilUtc)
        {
            return;
        }

        ViewModel.ResultsScrollOffset = _pendingScrollOffset;
    }

    private void SuppressScrollTracking()
    {
        _scrollCommitTimer?.Stop();
        _suppressScrollUntilUtc = DateTime.UtcNow.AddMilliseconds(350);
    }

    private async Task InitializeViewModelAsync()
    {
        try
        {
            await ViewModel.InitializeAsync();
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.Equals(e.PropertyName, nameof(ViewModel.Query), StringComparison.Ordinal))
        {
            SyncQueryFromViewModel();
            return;
        }

        if (string.Equals(e.PropertyName, nameof(ViewModel.Results), StringComparison.Ordinal) ||
            string.Equals(e.PropertyName, nameof(ViewModel.SelectedResult), StringComparison.Ordinal))
        {
            DispatcherQueue.TryEnqueue(SyncResultsSelection);
        }
    }

    private void SyncQueryFromViewModel()
    {
        var text = ViewModel.Query ?? string.Empty;
        if (string.Equals(SearchBox.Text ?? string.Empty, text, StringComparison.Ordinal))
        {
            return;
        }

        _syncingQuery = true;
        try
        {
            SearchBox.Text = text;
        }
        finally
        {
            _syncingQuery = false;
        }
    }

    private void SyncResultsSelection()
    {
        if (_syncingSelection || ResultsList is null)
        {
            return;
        }

        _syncingSelection = true;
        try
        {
            var target = ViewModel.SelectedResult;
            if (!ReferenceEquals(ResultsList.SelectedItem, target))
            {
                ResultsList.SelectedItem = target;
            }
        }
        finally
        {
            _syncingSelection = false;
        }
    }

    private void OnSearchTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (_syncingQuery)
        {
            return;
        }

        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
        {
            ViewModel.Query = sender.Text ?? string.Empty;
        }
    }

    private void OnSearchQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        if (ViewModel.SelectedResult is null && ViewModel.Results.Count > 0)
        {
            ViewModel.SelectResult(ViewModel.Results[0]);
        }
        else
        {
            ViewModel.ShowSelectedOnMap();
        }
    }

    private void OnSearchKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Down)
        {
            if (ViewModel.Results.Count > 0)
            {
                if (ViewModel.SelectedResult is null)
                {
                    SuppressScrollTracking();
                    ViewModel.SelectResult(ViewModel.Results[0]);
                    SyncResultsSelection();
                }

                ResultsList.Focus(FocusState.Programmatic);
                if (ResultsList.SelectedItem is null && ResultsList.Items.Count > 0)
                {
                    ResultsList.SelectedIndex = 0;
                }
            }

            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Escape)
        {
            ViewModel.Unwind();
            e.Handled = true;
        }
    }

    private void OnResultsListLoaded(object sender, RoutedEventArgs e)
    {
        AttachResultsScrollViewer();
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_subscribed && _resultsScrollViewer is null)
            {
                AttachResultsScrollViewer();
            }
        });
    }

    private void OnResultSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingSelection)
        {
            return;
        }

        if (ResultsList.SelectedItem is FactoryWayfindingResultItem item)
        {
            SuppressScrollTracking();
            ViewModel.SelectResult(item);
        }
    }

    private void OnResultsKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            ViewModel.ShowSelectedOnMap();
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Escape)
        {
            ViewModel.Unwind();
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Up && ResultsList.SelectedIndex <= 0)
        {
            SearchBox.Focus(FocusState.Programmatic);
            e.Handled = true;
        }
    }

    private void OnFindAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        SearchBox.Focus(FocusState.Programmatic);
        var textBox = FindDescendant<TextBox>(SearchBox);
        textBox?.SelectAll();
        args.Handled = true;
    }

    private void OnEscapeAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        ViewModel.Unwind();
        args.Handled = true;
    }

    private void OnBackClicked(object sender, RoutedEventArgs e) => ViewModel.Back();

    private void OnClearClicked(object sender, RoutedEventArgs e)
    {
        ViewModel.Clear();
        SearchBox.Focus(FocusState.Programmatic);
    }

    private void OnShowOnMapClicked(object sender, RoutedEventArgs e) => ViewModel.ShowSelectedOnMap();

    private async void OnTakeMeThereClicked(object sender, RoutedEventArgs e)
    {
        await ViewModel.TakeMeThereAsync();
        if (ViewModel.Steps.Count > 0)
        {
            StepsList.UpdateLayout();
            StepsList.Focus(FocusState.Programmatic);
        }
    }

    private void OnZoomInClicked(object sender, RoutedEventArgs e) => MapControl.ZoomIn();

    private void OnZoomOutClicked(object sender, RoutedEventArgs e) => MapControl.ZoomOut();

    private void OnFitMapClicked(object sender, RoutedEventArgs e) => MapControl.FitMap();

    private void OnPlanFailed(object? sender, string message) => ViewModel.ReportViewIssue(message);

    private void OnAssetFocusRequested(object? sender, string assetId) => MapControl.FocusAsset(assetId);

    private void OnRouteFocusRequested(object? sender, Route route)
    {
        if (route.Polyline is { Count: > 1 })
        {
            MapControl.FocusRoute(route);
        }
        else if (!string.IsNullOrWhiteSpace(ViewModel.SelectedAssetId))
        {
            MapControl.FocusAsset(ViewModel.SelectedAssetId);
        }
    }

    private void OnScrollRestoreRequested(object? sender, double offset)
    {
        SuppressScrollTracking();
        ViewModel.ResultsScrollOffset = Math.Max(0d, offset);
        DispatcherQueue.TryEnqueue(
            Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,
            () =>
            {
                if (!_subscribed || _resultsScrollViewer is null)
                {
                    return;
                }

                SuppressScrollTracking();
                ResultsList.UpdateLayout();
                _resultsScrollViewer.ChangeView(null, Math.Max(0d, offset), null, true);
            });
    }

    private void AttachResultsScrollViewer()
    {
        var scrollViewer = FindDescendant<ScrollViewer>(ResultsList);
        if (ReferenceEquals(scrollViewer, _resultsScrollViewer))
        {
            return;
        }

        DetachResultsScrollViewer();
        _resultsScrollViewer = scrollViewer;
        if (_resultsScrollViewer is not null)
        {
            _resultsScrollViewer.ViewChanged += OnResultsViewChanged;
        }
    }

    private void DetachResultsScrollViewer()
    {
        if (_resultsScrollViewer is not null)
        {
            _resultsScrollViewer.ViewChanged -= OnResultsViewChanged;
            _resultsScrollViewer = null;
        }
    }

    private void OnResultsViewChanged(object? sender, ScrollViewerViewChangedEventArgs e)
    {
        if (_syncingSelection || _resultsScrollViewer is null)
        {
            return;
        }

        _pendingScrollOffset = _resultsScrollViewer.VerticalOffset;
        EnsureScrollTimer();
        _scrollCommitTimer?.Stop();
        _scrollCommitTimer?.Start();
    }

    private static T? FindDescendant<T>(DependencyObject root) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T typed)
            {
                return typed;
            }

            var found = FindDescendant<T>(child);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }
}
