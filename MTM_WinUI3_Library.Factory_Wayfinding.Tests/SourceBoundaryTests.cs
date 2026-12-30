using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Tests;

public sealed class SourceBoundaryTests
{
    private static readonly Regex ProhibitedApiPattern = new(
        @"Windows\s*\.\s*Devices\s*\.\s*WiFi|\bWlan\w*|\bWiFiAdapter\b|\b(?:B?SSID)\b|AzureMaps|BingMaps|OpenStreetMap|TileLayer|HttpClient|WebRequest|https?://(?!schemas\.microsoft\.com/|www\.w3\.org/)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly HashSet<string> ScannedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs",
        ".csproj",
        ".xaml",
        ".in",
        ".props",
        ".targets",
        ".appxmanifest",
    };

    [Fact]
    public void ProductionSources_ContainNoWirelessNetworkOrRemoteContentReferences()
    {
        var root = FindRepositoryRoot();
        var productionDirectories = Directory
            .EnumerateDirectories(root, "MTM_WinUI3_Library.Factory_Wayfinding*")
            .Where(directory => !directory.EndsWith(".Tests", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Assert.NotEmpty(productionDirectories);

        var filesScanned = 0;
        var hits = new List<string>();
        foreach (var directory in productionDirectories)
        {
            foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
            {
                if (Path.GetRelativePath(directory, file)
                    .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    .Any(part => part is "bin" or "obj"))
                {
                    continue;
                }

                if (!ScannedExtensions.Contains(Path.GetExtension(file)))
                {
                    continue;
                }

                filesScanned++;
                var lineNumber = 0;
                foreach (var line in File.ReadLines(file))
                {
                    lineNumber++;
                    if (ProhibitedApiPattern.IsMatch(line))
                    {
                        hits.Add($"{Path.GetRelativePath(root, file)}:{lineNumber}");
                    }
                }
            }
        }

        Assert.True(filesScanned > 0, "No production files were scanned.");
        Assert.Empty(hits);
    }

    [Fact]
    public void CoreProject_DoesNotReferenceWinUiPackages()
    {
        var root = FindRepositoryRoot();
        var coreProject = Path.Combine(
            root,
            "MTM_WinUI3_Library.Factory_Wayfinding.Core",
            "MTM_WinUI3_Library.Factory_Wayfinding.Core.csproj");
        var text = File.ReadAllText(coreProject);

        Assert.DoesNotContain("Microsoft.WindowsAppSDK", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Mapsui", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("UseWinUI", text, StringComparison.OrdinalIgnoreCase);
    }

    private static string FindRepositoryRoot([CallerFilePath] string sourceFile = "")
    {
        var directory = Path.GetDirectoryName(sourceFile);
        while (!string.IsNullOrWhiteSpace(directory))
        {
            if (File.Exists(Path.Combine(directory, "Directory.Build.props")) &&
                File.Exists(Path.Combine(directory, "MTM_WinUI3_Library.Workflow_Screenshots.slnx")))
            {
                return directory;
            }

            directory = Path.GetDirectoryName(directory);
        }

        throw new InvalidOperationException("Repository root was not found.");
    }
}
