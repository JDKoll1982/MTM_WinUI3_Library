using Microsoft.Extensions.DependencyInjection;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Contracts;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.ViewModels;
using MTM_WinUI3_Library.Workflow_Screenshots.Views;
using MTM_WinUI3_Library.Workflow_Screenshots.Windows;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Infrastructure;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the workflow screenshot services and settings page for a WinUI 3 host application.
    /// </summary>
    public static IServiceCollection AddWorkflowScreenshots(
        this IServiceCollection services,
        Action<Model_WorkflowScreenshotLibraryOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        var options = new Model_WorkflowScreenshotLibraryOptions();
        configure?.Invoke(options);

        services.AddSingleton(options);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IService_WorkflowScreenshotSettingsStore>(_ =>
            new Service_WorkflowScreenshotSettingsStore());
        services.AddSingleton<Service_WorkflowScreenshotWorkspace>();
        services.AddSingleton<Service_WorkflowScreenshotReview>();
        services.AddSingleton<IService_WorkflowScreenshotManifestStore, Service_WorkflowScreenshotManifestStore>();
        services.AddSingleton<Service_WorkflowScreenshotSession>();
        services.AddSingleton<ICapture_WorkflowScreenshotWindow, Service_WorkflowScreenshotWindowCapture>();
        services.AddSingleton<IService_WorkflowScreenshotImageDiff, Service_WorkflowScreenshotImageDiff>();
        services.AddSingleton<Service_WorkflowScreenshotWindowHooks>();
        services.AddSingleton<Service_WorkflowScreenshotUiObserver>();
        services.AddSingleton<IService_WorkflowScreenshotService, Service_WorkflowScreenshots>();
        services.AddSingleton<Service_WorkflowScreenshotManagementCommands>();
        services.AddTransient<IService_WorkflowScreenshotVideoEncoder>(provider =>
            new Service_WorkflowScreenshotVideoEncoder(
                () => new Service_WorkflowScreenshotVideoMfSink(),
                provider.GetRequiredService<TimeProvider>()));

        services.AddTransient<ViewModel_WorkflowScreenshots_Settings>();
        services.AddTransient<View_WorkflowScreenshots_Settings>();
        services.AddTransient<ViewModel_WorkflowScreenshots_Initialize>();
        services.AddTransient<Window_WorkflowScreenshots_Initialize>();

        services.AddTransient<ViewModel_WorkflowScreenshots_Manage>();
        services.AddTransient<Window_WorkflowScreenshots_Manage>();
        services.AddSingleton<Func<Window_WorkflowScreenshots_Manage>>(provider =>
            () => provider.GetRequiredService<Window_WorkflowScreenshots_Manage>());
        services.AddSingleton<IService_WorkflowScreenshotManagementWindow, Service_WorkflowScreenshotManagementWindow>();
        return services;
    }
}
