using System.Reflection;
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

public sealed class ServiceCollectionExtensionsTests
{
    private const string SiteRootPath = "unused-site-root";
    private const string MapFilePath = "unused-map-file\\map.json";

    [Fact]
    public void AddFactoryWayfinding_WithALoneSiteRootBesideAMapFilePath_ThrowsNamingBothSettings()
    {
        AssertPartialSitePairRejected(
            options =>
            {
                options.MapFilePath = MapFilePath;
                options.SiteRoot = SiteRootPath;
            },
            "Site is missing.");
    }

    [Fact]
    public void AddFactoryWayfinding_WithALoneSiteRootAlone_ThrowsNamingTheMissingSite()
    {
        AssertPartialSitePairRejected(options => options.SiteRoot = SiteRootPath, "Site is missing.");
    }

    [Fact]
    public void AddFactoryWayfinding_WithALoneSiteRootBesideAValidatedMap_ThrowsNamingTheMissingSite()
    {
        var validatedMap = DemoMaps.Load();

        AssertPartialSitePairRejected(
            options =>
            {
                options.ValidatedMap = validatedMap;
                options.SiteRoot = SiteRootPath;
            },
            "Site is missing.");
    }

    [Fact]
    public void AddFactoryWayfinding_WithALoneSiteRootBesideEveryOtherSource_ThrowsNamingTheMissingSite()
    {
        var validatedMap = DemoMaps.Load();

        AssertPartialSitePairRejected(
            options =>
            {
                options.ValidatedMap = validatedMap;
                options.MapFilePath = MapFilePath;
                options.SiteRoot = SiteRootPath;
            },
            "Site is missing.");
    }

    [Fact]
    public void AddFactoryWayfinding_WithALoneSiteAlone_ThrowsNamingTheMissingSiteRoot()
    {
        AssertPartialSitePairRejected(options => options.Site = "demo", "SiteRoot is missing.");
    }

    [Fact]
    public void AddFactoryWayfinding_WithALoneSiteBesideAMapFilePath_ThrowsNamingTheMissingSiteRoot()
    {
        AssertPartialSitePairRejected(
            options =>
            {
                options.MapFilePath = MapFilePath;
                options.Site = "demo";
            },
            "SiteRoot is missing.");
    }

    [Fact]
    public void AddFactoryWayfinding_WithALoneSiteBesideAValidatedMap_ThrowsNamingTheMissingSiteRoot()
    {
        var validatedMap = DemoMaps.Load();

        AssertPartialSitePairRejected(
            options =>
            {
                options.ValidatedMap = validatedMap;
                options.Site = "demo";
            },
            "SiteRoot is missing.");
    }

    [Fact]
    public void AddFactoryWayfinding_WithALoneSiteBesideEveryOtherSource_ThrowsNamingTheMissingSiteRoot()
    {
        var validatedMap = DemoMaps.Load();

        AssertPartialSitePairRejected(
            options =>
            {
                options.ValidatedMap = validatedMap;
                options.MapFilePath = MapFilePath;
                options.Site = "demo";
            },
            "SiteRoot is missing.");
    }

    [Fact]
    public void AddFactoryWayfinding_WithAWhitespaceSiteRootAndASiteBesideAMapFilePath_ThrowsNamingTheMissingSiteRoot()
    {
        AssertPartialSitePairRejected(
            options =>
            {
                options.MapFilePath = MapFilePath;
                options.SiteRoot = "   ";
                options.Site = "demo";
            },
            "SiteRoot is missing.");
    }

    [Fact]
    public void AddFactoryWayfinding_WithASiteRootAndAWhitespaceSiteBesideAMapFilePath_ThrowsNamingTheMissingSite()
    {
        AssertPartialSitePairRejected(
            options =>
            {
                options.MapFilePath = MapFilePath;
                options.SiteRoot = SiteRootPath;
                options.Site = "   ";
            },
            "Site is missing.");
    }

    [Fact]
    public void AddFactoryWayfinding_WithACompleteSitePair_RegistersTheOptionsAndProvider()
    {
        var services = new ServiceCollection();

        services.AddFactoryWayfinding(options =>
        {
            options.SiteRoot = SiteRootPath;
            options.Site = "demo";
        });

        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(FactoryWayfindingOptions));
        using var container = services.BuildServiceProvider();
        var options = container.GetRequiredService<FactoryWayfindingOptions>();
        Assert.Equal(SiteRootPath, options.SiteRoot);
        Assert.Equal("demo", options.Site);
    }

    [Fact]
    public void ServiceCollectionExtensions_KeepsItsNamespaceAndExactlyTheTwoAddFactoryWayfindingOverloads()
    {
        var type = typeof(ServiceCollectionExtensions);

        Assert.Equal("MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure.ServiceCollectionExtensions", type.FullName);
        var overloads = type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(method => method.Name == "AddFactoryWayfinding")
            .ToArray();

        Assert.Equal(2, overloads.Length);
        Assert.Contains(overloads, method => Parameters(method).SequenceEqual([typeof(IServiceCollection), typeof(FactoryMap)]));
        Assert.Contains(
            overloads,
            method => Parameters(method).SequenceEqual([typeof(IServiceCollection), typeof(Action<FactoryWayfindingOptions>)]));
        Assert.All(overloads, method => Assert.Equal(typeof(IServiceCollection), method.ReturnType));
    }

    [Fact]
    public void FactoryWayfindingOptions_ExposesExactlyTheEightExistingOptions()
    {
        var properties = typeof(FactoryWayfindingOptions)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(property => property.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            [
                "MapFilePath",
                "MaximumGpsAccuracyMetres",
                "PlanDirectory",
                "SearchDebounce",
                "SearchLimit",
                "Site",
                "SiteRoot",
                "ValidatedMap",
            ],
            properties);
    }

    [Fact]
    public void InfrastructureNamespace_ExposesOnlyTheOptionsAndTheRegistrationType()
    {
        var names = typeof(FactoryWayfindingOptions).Assembly
            .GetExportedTypes()
            .Where(type => type.Namespace == "MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure")
            .Select(type => type.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(["FactoryWayfindingOptions", "ServiceCollectionExtensions"], names);
    }

    [Fact]
    public void AddFactoryWayfinding_BothOverloadsConfiguredTheSameWay_RegisterTheSameServices()
    {
        var map = DemoMaps.Load();
        var byMap = new ServiceCollection();
        byMap.AddFactoryWayfinding(map);
        var byCallback = new ServiceCollection();
        byCallback.AddFactoryWayfinding(options => options.ValidatedMap = map);

        Assert.Equal(DescribeRegistrations(byMap), DescribeRegistrations(byCallback));
    }

    [Fact]
    public async Task AddFactoryWayfinding_ResolvedFromANestedScope_SeesTheSameOptionsProviderAndSessionAsTheRoot()
    {
        var folder = CreateMapFolder(DemoMaps.Load());
        try
        {
            var services = new ServiceCollection();
            services.AddFactoryWayfinding(options => options.MapFilePath = Path.Combine(folder, "map.json"));
            using var root = services.BuildServiceProvider();

            var rootOptions = root.GetRequiredService<FactoryWayfindingOptions>();
            var rootProvider = root.GetRequiredService<IService_FactoryWayfindingMapProvider>();
            using var scope = root.CreateScope();
            var scopedOptions = scope.ServiceProvider.GetRequiredService<FactoryWayfindingOptions>();
            var scopedProvider = scope.ServiceProvider.GetRequiredService<IService_FactoryWayfindingMapProvider>();

            Assert.Same(rootOptions, scopedOptions);
            Assert.Same(rootProvider, scopedProvider);

            var rootViewModel = root.GetRequiredService<ViewModel_FactoryWayfinding>();
            var scopedViewModel = scope.ServiceProvider.GetRequiredService<ViewModel_FactoryWayfinding>();

            Assert.NotSame(rootViewModel, scopedViewModel);

            var result = await scopedProvider.LoadAsync();

            Assert.True(result.IsSuccess, DescribeLoad(result));
            Assert.Same(result.Session, rootProvider.Current);
            Assert.Same(rootProvider, root.GetRequiredService<IService_FactoryWayfindingMapProvider>());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void AddFactoryWayfinding_ViewModel_IsCreatedPerResolution()
    {
        var services = new ServiceCollection();
        services.AddFactoryWayfinding(options => options.ValidatedMap = DemoMaps.Load());
        using var container = services.BuildServiceProvider();

        var first = container.GetRequiredService<ViewModel_FactoryWayfinding>();
        var second = container.GetRequiredService<ViewModel_FactoryWayfinding>();

        Assert.NotSame(first, second);
    }

    [Fact]
    public void AddFactoryWayfinding_PageAndControl_AreTransientRegistrationsOfTheirOwnTypes()
    {
        var services = new ServiceCollection();
        services.AddFactoryWayfinding(options => options.ValidatedMap = DemoMaps.Load());

        RegistrationAssertions.AlwaysRegistered(services);
    }

    private static Type[] Parameters(MethodInfo method) =>
        method.GetParameters().Select(parameter => parameter.ParameterType).ToArray();

    private static string[] DescribeRegistrations(IServiceCollection services) =>
        services
            .Select(descriptor => string.Join(
                "|",
                descriptor.ServiceType.FullName,
                descriptor.Lifetime,
                descriptor.ImplementationType?.FullName
                    ?? descriptor.ImplementationInstance?.GetType().FullName
                    ?? "factory"))
            .OrderBy(text => text, StringComparer.Ordinal)
            .ToArray();

    private static string DescribeLoad(FactoryWayfindingMapLoadResult result) =>
        result.Issues.Count == 0
            ? "no issues"
            : string.Join("; ", result.Issues.Select(issue => $"{issue.Code}: {issue.Message}"));

    private static string CreateMapFolder(FactoryMap map)
    {
        var folder = Path.Combine(
            Path.GetTempPath(),
            "factory-wayfinding-winui-tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "map.json"),
            FactoryMapJson.Serialize(map),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.WriteAllText(
            Path.Combine(folder, "floor.svg"),
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "floor.svg")),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return folder;
    }

    private static void AssertPartialSitePairRejected(
        Action<FactoryWayfindingOptions> configure,
        string missingHalf)
    {
        var services = new ServiceCollection();
        services.AddSingleton("caller-registered");

        var error = Assert.Throws<ArgumentException>(() => services.AddFactoryWayfinding(configure));

        Assert.Contains("SiteRoot", error.Message, StringComparison.Ordinal);
        Assert.Contains("Site", error.Message, StringComparison.Ordinal);
        Assert.Contains(missingHalf, error.Message, StringComparison.Ordinal);
        Assert.Equal("configure", error.ParamName);
        var remaining = Assert.Single(services);
        Assert.Equal(typeof(string), remaining.ServiceType);
    }
}
