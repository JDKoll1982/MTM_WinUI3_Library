using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MTM_WinUI3_Library.Factory_Wayfinding.TestHost;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var commandLine = Environment.GetCommandLineArgs();
        if (commandLine.Any(argument => string.Equals(argument, "--verify", StringComparison.OrdinalIgnoreCase)))
        {
            _ = VerificationRunner.RunAsync(commandLine);
            return;
        }

        try
        {
            _window = new Window
            {
                Title = "MTM Factory Wayfinding Test Window",
                Content = new MainPage(),
            };

            try
            {
                _window.AppWindow.Resize(new Windows.Graphics.SizeInt32(1440, 920));
            }
            catch (Exception)
            {
            }

            _window.Activate();
        }
        catch (Exception ex)
        {
            ShowStartupError(ex);
        }
    }

    private void ShowStartupError(Exception exception)
    {
        try
        {
            var directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MTM_WinUI3_Library",
                "Factory_Wayfinding_TestHost");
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
                Title = "MTM Factory Wayfinding Test Window - startup error",
                Content = new ScrollViewer
                {
                    Content = new TextBlock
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
