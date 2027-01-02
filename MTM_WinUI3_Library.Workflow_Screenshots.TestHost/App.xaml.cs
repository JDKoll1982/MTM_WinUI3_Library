using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Infrastructure;
using MTM_WinUI3_Library.Workflow_Screenshots.Services;

namespace MTM_WinUI3_Library.Workflow_Screenshots.TestHost;

public partial class App : Application
{
    private Window? _window;
    private ServiceProvider? _services;
    private TestHostFixture? _fixture;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            _fixture = new TestHostFixture();
            var services = new ServiceCollection();
            services.AddWorkflowScreenshots(options => options.AppName = "Synthetic Capture Laboratory");
            services.AddSingleton<IService_WorkflowScreenshotSettingsStore>(new TestHostSettingsStore(_fixture));
            services.AddSingleton<Service_WorkflowScreenshots>();
            services.AddSingleton<IService_WorkflowScreenshotService>(provider =>
                new Helper_DelayingWorkflowScreenshotService(
                    provider.GetRequiredService<Service_WorkflowScreenshots>(),
                    _fixture));
            _services = services.BuildServiceProvider();

            var screenshotService = _services.GetRequiredService<IService_WorkflowScreenshotService>();
            var page = new MainPage(screenshotService, _fixture);
            _window = new Window
            {
                Title = "MTM Workflow Screenshots Test Host",
                Content = page,
            };

            try
            {
                _window.AppWindow.Resize(new global::Windows.Graphics.SizeInt32(1240, 820));
            }
            catch (Exception)
            {
            }

            _window.Activate();
            screenshotService.Attach(_window);
            _window.Closed += (_, _) => Shutdown();

            if (screenshotService is IDisposable disposable)
            {
                _ = disposable;
            }
        }
        catch (Exception ex)
        {
            ShowStartupError(ex);
        }
    }

    private void Shutdown()
    {
        _services?.Dispose();
        _services = null;
        _fixture?.Dispose();
        _fixture = null;
    }

    private void ShowStartupError(Exception exception)
    {
        try
        {
            var directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MTM_WinUI3_Library",
                "Workflow_Screenshots_TestHost");
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "startup-error.log"), exception.ToString());
        }
        catch (Exception)
        {
        }

        try
        {
            _window = new Window
            {
                Title = "MTM Workflow Screenshots Test Host - startup error",
                Content = new Microsoft.UI.Xaml.Controls.ScrollViewer
                {
                    Content = new Microsoft.UI.Xaml.Controls.TextBlock
                    {
                        Text = exception.ToString(),
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(16),
                    },
                },
            };
            _window.Activate();
        }
        catch (Exception)
        {
        }
    }
}
