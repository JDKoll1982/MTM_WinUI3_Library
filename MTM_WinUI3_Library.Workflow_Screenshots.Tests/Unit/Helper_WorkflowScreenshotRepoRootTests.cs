using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Helper_WorkflowScreenshotRepoRootTests
{
    [Fact]
    public void Resolve_ShouldPreferSettingsOverride_WhenOverrideDirectoryExists()
    {
        var resolution = Helper_WorkflowScreenshotRepoRoot.Resolve(
            settingsOverride: @"C:\custom\repo",
            appBaseDirectory: @"C:\ignored\app",
            currentDirectory: @"C:\ignored\work",
            getEnvironmentVariable: _ => @"C:\env\repo",
            directoryExists: path => path is @"C:\custom\repo" or @"C:\env\repo",
            fileExists: _ => false);

        resolution.IsResolved.Should().BeTrue();
        resolution.Source.Should().Be("Settings override");
        resolution.RepoRoot.Should().Be(Path.GetFullPath(@"C:\custom\repo"));
    }

    [Fact]
    public void Resolve_ShouldFailWithDetail_WhenSettingsOverrideDoesNotExist()
    {
        var resolution = Helper_WorkflowScreenshotRepoRoot.Resolve(
            settingsOverride: @"C:\missing\repo",
            directoryExists: _ => false,
            fileExists: _ => false,
            getEnvironmentVariable: _ => null);

        resolution.IsResolved.Should().BeFalse();
        resolution.Source.Should().Be("Settings override");
        resolution.Detail.Should().Contain(@"C:\missing\repo");
    }

    [Fact]
    public void Resolve_ShouldUseEnvironmentVariable_WhenNoOverrideIsSet()
    {
        var resolution = Helper_WorkflowScreenshotRepoRoot.Resolve(
            settingsOverride: null,
            appBaseDirectory: @"C:\ignored\app",
            currentDirectory: null,
            getEnvironmentVariable: name => name == Helper_WorkflowScreenshotRepoRoot.EnvironmentVariableName
                ? @"C:\env\repo"
                : null,
            directoryExists: path => path == @"C:\env\repo",
            fileExists: _ => false);

        resolution.IsResolved.Should().BeTrue();
        resolution.Source.Should().Be("Environment variable");
        resolution.RepoRoot.Should().Be(Path.GetFullPath(@"C:\env\repo"));
    }

    [Fact]
    public void Resolve_ShouldWalkUpToGitRoot_WhenNoOverrideOrEnvironmentVariableSet()
    {
        using var temp = new TempDirectory();
        var gitFolder = temp.Combine(".git");
        Directory.CreateDirectory(gitFolder);
        var deepAppFolder = temp.Combine("src", "app", "bin");
        Directory.CreateDirectory(deepAppFolder);

        var resolution = Helper_WorkflowScreenshotRepoRoot.Resolve(
            settingsOverride: null,
            appBaseDirectory: deepAppFolder,
            currentDirectory: null,
            getEnvironmentVariable: _ => null);

        resolution.IsResolved.Should().BeTrue();
        resolution.Source.Should().Be("Auto-detected from application folder");
        resolution.RepoRoot.Should().Be(Path.GetFullPath(temp.Path));
    }

    [Fact]
    public void Resolve_ShouldReturnNotFound_WhenNoGitMarkerExists()
    {
        var resolution = Helper_WorkflowScreenshotRepoRoot.Resolve(
            settingsOverride: null,
            appBaseDirectory: @"C:\app",
            currentDirectory: @"C:\work",
            getEnvironmentVariable: _ => null,
            directoryExists: _ => false,
            fileExists: _ => false);

        resolution.IsResolved.Should().BeFalse();
        resolution.Source.Should().Be("Not found");
        resolution.Detail.Should().Contain(Helper_WorkflowScreenshotRepoRoot.EnvironmentVariableName);
    }

    [Fact]
    public void FindGitRoot_ShouldRecognizeGitFile_WhenWorktreeMarkerIsAFile()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(temp.Combine(".git"), "gitdir: elsewhere");
        var nested = temp.Combine("nested");
        Directory.CreateDirectory(nested);

        var found = Helper_WorkflowScreenshotRepoRoot.FindGitRoot(nested);

        found.Should().Be(Path.GetFullPath(temp.Path));
    }
}
