using System.Text;
using Microsoft.Extensions.DependencyInjection;
using MTM_WinUI3_Library.Factory_Wayfinding.Controls;
using MTM_WinUI3_Library.Factory_Wayfinding.Core;
using MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure;
using MTM_WinUI3_Library.Factory_Wayfinding.Models;
using MTM_WinUI3_Library.Factory_Wayfinding.Services;
using MTM_WinUI3_Library.Factory_Wayfinding.ViewModels;
using MTM_WinUI3_Library.Factory_Wayfinding.Views;
using Xunit;

namespace MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests;

public sealed class Service_FactoryWayfindingMapProviderTests : IDisposable
{
    private readonly string _root;
    private readonly List<string> _applicationFolders = [];

    public Service_FactoryWayfindingMapProviderTests()
    {
        _root = Path.Combine(
            Path.GetTempPath(),
            "factory-wayfinding-winui-tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    [Fact]
    public async Task LoadAsync_WithAValidatedMapBesideACompleteSitePair_PublishesTheValidatedMapPlanFolder()
    {
        var validated = CreateValidatedSource(Unique("w12"));
        var sitePair = CreateSitePairSource(Unique("other-site"));

        using var container = BuildContainer(options =>
        {
            options.ValidatedMap = validated.Map;
            options.SiteRoot = sitePair.SiteRoot;
            options.Site = sitePair.Site;
        });

        var result = await LoadAsync(container);

        Assert.True(result.IsSuccess, Describe(result));
        Assert.Same(validated.Map, result.Session!.Map);
        Assert.Equal(validated.PlanFolder, result.Session.PlanDirectory);
    }

    [Fact]
    public async Task LoadAsync_WithAValidatedMapAlone_PublishesThatMapAndItsApplicationPlanFolder()
    {
        var validated = CreateValidatedSource(Unique("validated"));

        using var container = BuildContainer(options => options.ValidatedMap = validated.Map);

        var result = await LoadAsync(container);

        Assert.True(result.IsSuccess, Describe(result));
        Assert.Same(validated.Map, result.Session!.Map);
        Assert.Equal(validated.Site, result.Session.Map.Site);
        Assert.Equal(validated.PlanFolder, result.Session.PlanDirectory);
        Assert.Null(result.Session.SourcePath);
    }

    [Fact]
    public async Task LoadAsync_WithAMapFileAlone_PublishesThatMapAndItsOwnFolder()
    {
        var file = CreateFileSource(Unique("file-only"));

        using var container = BuildContainer(options => options.MapFilePath = file.MapFilePath);

        var result = await LoadAsync(container);

        Assert.True(result.IsSuccess, Describe(result));
        Assert.Equal(file.Site, result.Session!.Map.Site);
        Assert.Equal(file.Map.Floors.Length, result.Session.Map.Floors.Length);
        Assert.Equal(file.PlanFolder, result.Session.PlanDirectory);
        Assert.Equal(file.MapFilePath, result.Session.SourcePath);
    }

    [Fact]
    public async Task LoadAsync_WithACompleteSitePairAlone_PublishesTheSiteMapAndItsSiteFolder()
    {
        var sitePair = CreateSitePairSource(Unique("site-only"));

        using var container = BuildContainer(options =>
        {
            options.SiteRoot = sitePair.SiteRoot;
            options.Site = sitePair.Site;
        });

        var result = await LoadAsync(container);

        Assert.True(result.IsSuccess, Describe(result));
        Assert.Equal(sitePair.Site, result.Session!.Map.Site);
        Assert.Equal(sitePair.Map.Floors.Length, result.Session.Map.Floors.Length);
        Assert.Equal(sitePair.PlanFolder, result.Session.PlanDirectory);
        Assert.Equal(Path.Combine(sitePair.PlanFolder, "map.json"), result.Session.SourcePath);
    }

    [Fact]
    public async Task LoadAsync_WithAValidatedMapAndAMapFilePath_PublishesTheValidatedMapAndNeverOpensTheFile()
    {
        var validated = CreateValidatedSource(Unique("validated-wins"));
        var missingFile = Path.Combine(_root, "missing", "map.json");

        using var container = BuildContainer(options =>
        {
            options.ValidatedMap = validated.Map;
            options.MapFilePath = missingFile;
        });

        var result = await LoadAsync(container);

        Assert.True(result.IsSuccess, Describe(result));
        Assert.Same(validated.Map, result.Session!.Map);
        Assert.Equal(validated.PlanFolder, result.Session.PlanDirectory);
    }

    [Fact]
    public async Task LoadAsync_WithAMapFileAndACompleteSitePair_PublishesTheMapFileAndNeverOpensTheSite()
    {
        var file = CreateFileSource(Unique("file-wins"));
        var missingRoot = Path.Combine(_root, "missing-site-root");

        using var container = BuildContainer(options =>
        {
            options.MapFilePath = file.MapFilePath;
            options.SiteRoot = missingRoot;
            options.Site = "missing-site";
        });

        var result = await LoadAsync(container);

        Assert.True(result.IsSuccess, Describe(result));
        Assert.Equal(file.Site, result.Session!.Map.Site);
        Assert.Equal(file.Map.Floors.Length, result.Session.Map.Floors.Length);
        Assert.Equal(file.PlanFolder, result.Session.PlanDirectory);
        Assert.Equal(file.MapFilePath, result.Session.SourcePath);
    }

    [Fact]
    public async Task LoadAsync_WithAllThreeSources_PublishesTheValidatedMapAndOpensNoLosingSource()
    {
        var validated = CreateValidatedSource(Unique("validated-three"));
        var corruptFolder = Path.Combine(_root, "corrupt");
        Directory.CreateDirectory(corruptFolder);
        File.WriteAllText(Path.Combine(corruptFolder, "map.json"), "{ not a map", new UTF8Encoding(false));

        using var container = BuildContainer(options =>
        {
            options.ValidatedMap = validated.Map;
            options.MapFilePath = Path.Combine(corruptFolder, "map.json");
            options.SiteRoot = corruptFolder;
            options.Site = "missing-site";
        });

        var result = await LoadAsync(container);

        Assert.True(result.IsSuccess, Describe(result));
        Assert.Same(validated.Map, result.Session!.Map);
        Assert.Equal(validated.PlanFolder, result.Session.PlanDirectory);
        Assert.Null(result.Session.SourcePath);
    }

    [Fact]
    public async Task LoadAsync_WithAValidatedMapAndAnExplicitPlanDirectory_PublishesThatDirectory()
    {
        var validated = CreateValidatedSource(Unique("validated-plan"));
        var sitePair = CreateSitePairSource(Unique("losing-site"));
        var explicitPlan = CreatePlanFolder("explicit-plan");

        using var container = BuildContainer(options =>
        {
            options.ValidatedMap = validated.Map;
            options.PlanDirectory = explicitPlan;
            options.SiteRoot = sitePair.SiteRoot;
            options.Site = sitePair.Site;
        });

        var result = await LoadAsync(container);

        Assert.True(result.IsSuccess, Describe(result));
        Assert.Equal(explicitPlan, result.Session!.PlanDirectory);
        Assert.NotEqual(sitePair.PlanFolder, result.Session.PlanDirectory);
    }

    [Fact]
    public async Task LoadAsync_WithAMapFileAndAnExplicitPlanDirectory_IgnoresThePlanDirectory()
    {
        var file = CreateFileSource(Unique("file-plan"));
        var explicitPlan = CreatePlanFolder("explicit-plan-file");

        using var container = BuildContainer(options =>
        {
            options.MapFilePath = file.MapFilePath;
            options.PlanDirectory = explicitPlan;
        });

        var result = await LoadAsync(container);

        Assert.True(result.IsSuccess, Describe(result));
        Assert.Equal(file.PlanFolder, result.Session!.PlanDirectory);
    }

    [Fact]
    public async Task LoadAsync_WithASitePairAndAnExplicitPlanDirectory_IgnoresThePlanDirectory()
    {
        var sitePair = CreateSitePairSource(Unique("site-plan"));
        var explicitPlan = CreatePlanFolder("explicit-plan-site");

        using var container = BuildContainer(options =>
        {
            options.SiteRoot = sitePair.SiteRoot;
            options.Site = sitePair.Site;
            options.PlanDirectory = explicitPlan;
        });

        var result = await LoadAsync(container);

        Assert.True(result.IsSuccess, Describe(result));
        Assert.Equal(sitePair.PlanFolder, result.Session!.PlanDirectory);
    }

    [Fact]
    public async Task LoadAsync_WithTwoSourcesHoldingEqualText_StillObeysPrecedence()
    {
        var sharedSite = Unique("same");
        var validated = CreateValidatedSource(sharedSite);
        var sitePair = CreateSitePairSource(sharedSite);

        using var container = BuildContainer(options =>
        {
            options.ValidatedMap = validated.Map;
            options.SiteRoot = sitePair.SiteRoot;
            options.Site = sitePair.Site;
        });

        var result = await LoadAsync(container);

        Assert.True(result.IsSuccess, Describe(result));
        Assert.Equal(sharedSite, result.Session!.Map.Site);
        Assert.Equal(validated.PlanFolder, result.Session.PlanDirectory);
        Assert.NotEqual(sitePair.PlanFolder, result.Session.PlanDirectory);
    }

    [Fact]
    public async Task LoadAsync_WithWhitespaceOnlySourceSettings_TreatsThemAsNotSet()
    {
        var validated = CreateValidatedSource(Unique("validated-whitespace"));

        using var container = BuildContainer(options =>
        {
            options.ValidatedMap = validated.Map;
            options.MapFilePath = "   ";
            options.SiteRoot = "   ";
            options.Site = "   ";
        });

        var result = await LoadAsync(container);

        Assert.True(result.IsSuccess, Describe(result));
        Assert.Same(validated.Map, result.Session!.Map);
        Assert.Equal(validated.PlanFolder, result.Session.PlanDirectory);
    }

    [Fact]
    public async Task LoadAsync_WithAWhitespaceMapFilePathBesideASitePair_UsesTheSitePair()
    {
        var sitePair = CreateSitePairSource(Unique("site-whitespace"));

        using var container = BuildContainer(options =>
        {
            options.MapFilePath = "   ";
            options.SiteRoot = sitePair.SiteRoot;
            options.Site = sitePair.Site;
        });

        var result = await LoadAsync(container);

        Assert.True(result.IsSuccess, Describe(result));
        Assert.Equal(sitePair.Site, result.Session!.Map.Site);
        Assert.Equal(sitePair.PlanFolder, result.Session.PlanDirectory);
    }

    [Fact]
    public async Task LoadAsync_WithAValidatedMapThatHasNoSiteAndNoPlanDirectory_PublishesNoPlanFolder()
    {
        var validatedMap = DemoMaps.Load(string.Empty);

        using var container = BuildContainer(options => options.ValidatedMap = validatedMap);

        var result = await LoadAsync(container);

        Assert.True(result.IsSuccess, Describe(result));
        Assert.Same(validatedMap, result.Session!.Map);
        Assert.Null(result.Session.PlanDirectory);
    }

    [Fact]
    public async Task LoadAsync_Reload_KeepsTheSameSourceAndPublishesTheNextGeneration()
    {
        var validated = CreateValidatedSource(Unique("validated-reload"));
        var sitePair = CreateSitePairSource(Unique("losing-reload"));

        using var container = BuildContainer(options =>
        {
            options.ValidatedMap = validated.Map;
            options.SiteRoot = sitePair.SiteRoot;
            options.Site = sitePair.Site;
        });
        var provider = container.GetRequiredService<IService_FactoryWayfindingMapProvider>();

        var first = await provider.LoadAsync();
        var second = await provider.LoadAsync();

        Assert.True(first.IsSuccess, Describe(first));
        Assert.True(second.IsSuccess, Describe(second));
        Assert.Equal(1, first.Session!.Generation);
        Assert.Equal(2, second.Session!.Generation);
        Assert.Same(validated.Map, second.Session.Map);
        Assert.Equal(first.Session.PlanDirectory, second.Session.PlanDirectory);
        Assert.Equal(second.Session.PlanDirectory, provider.Current!.PlanDirectory);
    }

    [Fact]
    public void AddFactoryWayfinding_WithNoSourceSet_ThrowsTheDocumentedZeroSourceMessage()
    {
        var services = new ServiceCollection();

        var error = Assert.Throws<ArgumentException>(() => services.AddFactoryWayfinding(_ => { }));

        Assert.Equal(ZeroSourceMessage, WithoutParameterName(error));
        Assert.Equal("configure", error.ParamName);
        Assert.Empty(services);
    }

    [Fact]
    public void AddFactoryWayfinding_WithEverySourceBlankOrWhitespace_ThrowsTheDocumentedZeroSourceMessage()
    {
        var services = new ServiceCollection();

        var error = Assert.Throws<ArgumentException>(() => services.AddFactoryWayfinding(options =>
        {
            options.MapFilePath = "   ";
            options.SiteRoot = "  ";
            options.Site = " ";
        }));

        Assert.Equal(ZeroSourceMessage, WithoutParameterName(error));
        Assert.Empty(services);
    }

    [Fact]
    public void AddFactoryWayfinding_WithEachSourceAlone_RegistersAndResolvesTheAlwaysRegisteredServices()
    {
        var validated = CreateValidatedSource(Unique("registered-validated"));
        AssertRegisters(options => options.ValidatedMap = validated.Map);

        var file = CreateFileSource(Unique("registered-file"));
        AssertRegisters(options => options.MapFilePath = file.MapFilePath);

        var sitePair = CreateSitePairSource(Unique("registered-site"));
        AssertRegisters(options =>
        {
            options.SiteRoot = sitePair.SiteRoot;
            options.Site = sitePair.Site;
        });
    }

    [Fact]
    public void AddFactoryWayfinding_WithTwoAndThreeSourcesTogether_Registers()
    {
        var validated = CreateValidatedSource(Unique("registered-three"));
        var file = CreateFileSource(Unique("registered-two"));
        var sitePair = CreateSitePairSource(Unique("registered-sitepair"));

        AssertRegisters(options =>
        {
            options.MapFilePath = file.MapFilePath;
            options.SiteRoot = sitePair.SiteRoot;
            options.Site = sitePair.Site;
        });
        AssertRegisters(options =>
        {
            options.ValidatedMap = validated.Map;
            options.MapFilePath = file.MapFilePath;
            options.SiteRoot = sitePair.SiteRoot;
            options.Site = sitePair.Site;
        });
    }

    [Fact]
    public void AddFactoryWayfinding_WithAPartialSitePair_ThrowsNamingBothSettings()
    {
        var validated = CreateValidatedSource(Unique("registered-partial"));

        var error = Assert.Throws<ArgumentException>(() => new ServiceCollection().AddFactoryWayfinding(options =>
        {
            options.ValidatedMap = validated.Map;
            options.SiteRoot = "unused-site-root";
        }));

        Assert.Contains("SiteRoot", error.Message, StringComparison.Ordinal);
        Assert.Contains("Site", error.Message, StringComparison.Ordinal);
        Assert.Contains("Site is missing.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AddFactoryWayfinding_WithAValidatedMap_RegistersTheDirectCoreServices()
    {
        var validated = CreateValidatedSource(Unique("core-validated"));
        var services = new ServiceCollection();
        services.AddFactoryWayfinding(options => options.ValidatedMap = validated.Map);

        RegistrationAssertions.AlwaysRegistered(services);
        using var container = services.BuildServiceProvider();

        Assert.Same(validated.Map, container.GetService<FactoryMap>());
        Assert.NotNull(container.GetService<IAssetSearchService>());
        Assert.NotNull(container.GetService<IRouteService>());
        AssertResolvesAlwaysRegistered(container);
    }

    [Fact]
    public void AddFactoryWayfinding_WithAMapFilePath_RegistersNoDirectCoreService()
    {
        var file = CreateFileSource(Unique("core-file"));
        var services = new ServiceCollection();
        services.AddFactoryWayfinding(options => options.MapFilePath = file.MapFilePath);

        RegistrationAssertions.AlwaysRegistered(services);
        using var container = services.BuildServiceProvider();

        Assert.Null(container.GetService<FactoryMap>());
        Assert.Null(container.GetService<IAssetSearchService>());
        Assert.Null(container.GetService<IRouteService>());
        AssertResolvesAlwaysRegistered(container);
    }

    [Fact]
    public void AddFactoryWayfinding_WithACompleteSitePair_RegistersNoDirectCoreService()
    {
        var sitePair = CreateSitePairSource(Unique("core-site"));
        var services = new ServiceCollection();
        services.AddFactoryWayfinding(options =>
        {
            options.SiteRoot = sitePair.SiteRoot;
            options.Site = sitePair.Site;
        });

        RegistrationAssertions.AlwaysRegistered(services);
        using var container = services.BuildServiceProvider();

        Assert.Null(container.GetService<FactoryMap>());
        Assert.Null(container.GetService<IAssetSearchService>());
        Assert.Null(container.GetService<IRouteService>());
        AssertResolvesAlwaysRegistered(container);
    }

    [Fact]
    public void AddFactoryWayfinding_WithASearchLimitBelowOne_ThrowsArgumentOutOfRangeException()
    {
        var validated = CreateValidatedSource(Unique("range-limit"));

        Assert.Throws<ArgumentOutOfRangeException>(() => new ServiceCollection().AddFactoryWayfinding(options =>
        {
            options.ValidatedMap = validated.Map;
            options.SearchLimit = 0;
        }));
    }

    [Fact]
    public void AddFactoryWayfinding_WithANegativeSearchDebounce_ThrowsArgumentOutOfRangeException()
    {
        var validated = CreateValidatedSource(Unique("range-debounce"));

        Assert.Throws<ArgumentOutOfRangeException>(() => new ServiceCollection().AddFactoryWayfinding(options =>
        {
            options.ValidatedMap = validated.Map;
            options.SearchDebounce = TimeSpan.FromMilliseconds(-1);
        }));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(0d)]
    [InlineData(-5d)]
    public void AddFactoryWayfinding_WithAnInvalidMaximumGpsAccuracy_ThrowsArgumentOutOfRangeException(double accuracy)
    {
        var validated = CreateValidatedSource(Unique("range-gps"));

        Assert.Throws<ArgumentOutOfRangeException>(() => new ServiceCollection().AddFactoryWayfinding(options =>
        {
            options.ValidatedMap = validated.Map;
            options.MaximumGpsAccuracyMetres = accuracy;
        }));
    }

    [Fact]
    public async Task LoadAsync_WithACancelledToken_ThrowsTheCancellationExceptionUnchanged()
    {
        using var container = BuildContainer(options => options.ValidatedMap = DemoMaps.Load());
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => container.GetRequiredService<IService_FactoryWayfindingMapProvider>().LoadAsync(cancellation.Token));

        Assert.Null(container.GetRequiredService<IService_FactoryWayfindingMapProvider>().Current);
        Assert.IsAssignableFrom<OperationCanceledException>(error);
    }

    [Fact]
    public async Task LoadAsync_WithASiteNameThatHasPathSeparators_ReportsAMapLoadIssueAndPublishesNothing()
    {
        var siteRoot = Path.Combine(_root, "unsafe-site-root");
        Directory.CreateDirectory(siteRoot);
        using var container = BuildContainer(options =>
        {
            options.SiteRoot = siteRoot;
            options.Site = "../escape";
        });

        var result = await LoadAsync(container);

        Assert.False(result.IsSuccess);
        Assert.Null(result.Session);
        var issue = Assert.Single(result.Issues);
        Assert.Equal("MAP_LOAD_FAILED", issue.Code);
        Assert.Contains("simple folder name", issue.Message);
        Assert.Null(container.GetRequiredService<IService_FactoryWayfindingMapProvider>().Current);
    }

    public void Dispose()
    {
        foreach (var folder in _applicationFolders)
        {
            DeleteDirectory(folder);
        }

        DeleteEmptyDirectory(Path.Combine(AppContext.BaseDirectory, "maps"));
        DeleteDirectory(_root);
    }

    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}";

    private const string ZeroSourceMessage =
        "Factory Wayfinding requires ValidatedMap, MapFilePath, or both SiteRoot and Site.";

    private static string WithoutParameterName(ArgumentException error) =>
        error.Message.Split(" (Parameter '", StringSplitOptions.None)[0];

    private static void AssertRegisters(Action<FactoryWayfindingOptions> configure)
    {
        var services = new ServiceCollection();

        services.AddFactoryWayfinding(configure);

        RegistrationAssertions.AlwaysRegistered(services);
        using var container = services.BuildServiceProvider();
        AssertResolvesAlwaysRegistered(container);
    }

    private static void AssertResolvesAlwaysRegistered(IServiceProvider container)
    {
        Assert.NotNull(container.GetService<FactoryWayfindingOptions>());
        Assert.NotNull(container.GetService<IService_FactoryWayfindingMapProvider>());
        Assert.NotNull(container.GetService<ViewModel_FactoryWayfinding>());
    }

    private static async Task<FactoryWayfindingMapLoadResult> LoadAsync(ServiceProvider container) =>
        await container.GetRequiredService<IService_FactoryWayfindingMapProvider>().LoadAsync();

    private static string Describe(FactoryWayfindingMapLoadResult result) =>
        result.Issues.Count == 0
            ? "no issues"
            : string.Join("; ", result.Issues.Select(issue => $"{issue.Code}: {issue.Message}"));

    private static void DeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void DeleteEmptyDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any())
            {
                Directory.Delete(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private ServiceProvider BuildContainer(Action<FactoryWayfindingOptions> configure)
    {
        var services = new ServiceCollection();
        services.AddFactoryWayfinding(configure);
        return services.BuildServiceProvider();
    }

    private ValidatedSource CreateValidatedSource(string site)
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "maps", site);
        Directory.CreateDirectory(folder);
        _applicationFolders.Add(folder);
        WritePlanFile(folder);
        return new ValidatedSource(DemoMaps.Load(site), site, folder);
    }

    private FileSource CreateFileSource(string site)
    {
        var map = DemoMaps.Load(site);
        var folder = CreateSite(Path.Combine(_root, "file-root"), site, map);
        return new FileSource(map, site, Path.Combine(folder, "map.json"), folder);
    }

    private SitePairSource CreateSitePairSource(string site)
    {
        var map = DemoMaps.Load(site);
        var siteRoot = Path.Combine(_root, $"site-root-{site}");
        var folder = CreateSite(siteRoot, site, map);
        return new SitePairSource(map, siteRoot, site, folder);
    }

    private string CreatePlanFolder(string prefix)
    {
        var folder = Path.Combine(_root, $"{prefix}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        WritePlanFile(folder);
        return folder;
    }

    private string CreateSite(string siteRoot, string site, FactoryMap map)
    {
        var directory = Path.Combine(siteRoot, site);
        Directory.CreateDirectory(directory);
        WritePlanFile(directory);
        File.WriteAllText(
            Path.Combine(directory, "map.json"),
            FactoryMapJson.Serialize(map),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return directory;
    }

    private void WritePlanFile(string directory)
    {
        File.WriteAllText(
            Path.Combine(directory, "floor.svg"),
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "floor.svg")),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private sealed record ValidatedSource(FactoryMap Map, string Site, string PlanFolder);

    private sealed record FileSource(FactoryMap Map, string Site, string MapFilePath, string PlanFolder);

    private sealed record SitePairSource(FactoryMap Map, string SiteRoot, string Site, string PlanFolder);
}
