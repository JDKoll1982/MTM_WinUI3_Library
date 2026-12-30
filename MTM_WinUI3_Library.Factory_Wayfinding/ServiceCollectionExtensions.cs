using Microsoft.Extensions.DependencyInjection;
using MTM_WinUI3_Library.Factory_Wayfinding.Controls;
using MTM_WinUI3_Library.Factory_Wayfinding.Core;
using MTM_WinUI3_Library.Factory_Wayfinding.Services;
using MTM_WinUI3_Library.Factory_Wayfinding.ViewModels;
using MTM_WinUI3_Library.Factory_Wayfinding.Views;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the read-only wayfinding page and control around an already validated map.
    /// Kept for demos and existing hosts; plan files are resolved from maps/&lt;site&gt; or the
    /// configured PlanDirectory.
    /// </summary>
    public static IServiceCollection AddFactoryWayfinding(this IServiceCollection services, FactoryMap validatedMap)
    {
        ArgumentNullException.ThrowIfNull(validatedMap);
        return services.AddFactoryWayfinding(options => options.ValidatedMap = validatedMap);
    }

    /// <summary>
    /// Registers the map provider, per-window view model, page and control. Configure exactly
    /// one local map source: a validated snapshot, a map file path, or a site root and site.
    /// </summary>
    public static IServiceCollection AddFactoryWayfinding(
        this IServiceCollection services,
        Action<FactoryWayfindingOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var options = new FactoryWayfindingOptions();
        configure(options);

        var hasMapFile = !string.IsNullOrWhiteSpace(options.MapFilePath);
        var hasSite = !string.IsNullOrWhiteSpace(options.SiteRoot) && !string.IsNullOrWhiteSpace(options.Site);
        if (options.ValidatedMap is null && !hasMapFile && !hasSite)
        {
            throw new ArgumentException(
                "Factory Wayfinding requires ValidatedMap, MapFilePath, or both SiteRoot and Site.",
                nameof(configure));
        }

        if (options.SearchLimit <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(configure), "SearchLimit must be greater than zero.");
        }

        if (options.SearchDebounce < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(configure), "SearchDebounce cannot be negative.");
        }

        if (!double.IsFinite(options.MaximumGpsAccuracyMetres) || options.MaximumGpsAccuracyMetres <= 0d)
        {
            throw new ArgumentOutOfRangeException(
                nameof(configure),
                "MaximumGpsAccuracyMetres must be a finite positive number.");
        }

        services.AddSingleton(options);
        services.AddSingleton<IService_FactoryWayfindingMapProvider, Service_FactoryWayfindingMapProvider>();
        services.AddTransient<ViewModel_FactoryWayfinding>();
        services.AddTransient<FactoryWayfindingPage>();
        services.AddTransient<FactoryMapControl>();

        if (options.ValidatedMap is not null)
        {
            // Preserve the original demo registrations for hosts that resolve Core services directly.
            services.AddSingleton(options.ValidatedMap);
            services.AddSingleton<IAssetSearchService, Service_AssetSearch>();
            services.AddSingleton<IRouteService, Service_Route>();
        }

        return services;
    }
}
