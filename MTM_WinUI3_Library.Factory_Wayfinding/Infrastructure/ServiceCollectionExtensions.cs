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
    /// Registers the read-only wayfinding page and control around an already validated map, the
    /// highest-precedence map source: it wins over a map file path and over a complete
    /// <c>SiteRoot</c> plus <c>Site</c> pair, and those losing settings are ignored. Its plan
    /// images come from <c>PlanDirectory</c> when set, otherwise from maps/&lt;site&gt;. This
    /// overload also registers <c>FactoryMap</c>, <c>IAssetSearchService</c> and
    /// <c>IRouteService</c> as singletons for demos and existing hosts.
    /// </summary>
    public static IServiceCollection AddFactoryWayfinding(this IServiceCollection services, FactoryMap validatedMap)
    {
        ArgumentNullException.ThrowIfNull(validatedMap);
        return services.AddFactoryWayfinding(options => options.ValidatedMap = validatedMap);
    }

    /// <summary>
    /// Registers the map provider, per-window view model, page and control. The map source
    /// follows one precedence, enforced here and applied at every load: <c>ValidatedMap</c>, then
    /// <c>MapFilePath</c>, then a complete <c>SiteRoot</c> plus <c>Site</c> pair. A source that
    /// loses is never read, opened
    /// or validated and never chooses the plan image folder, which is <c>PlanDirectory</c> or
    /// maps/&lt;site&gt; for a validated map, the map file's own folder for <c>MapFilePath</c>,
    /// and &lt;SiteRoot&gt;/&lt;Site&gt; for a site pair. A lone <c>SiteRoot</c> or <c>Site</c> is
    /// rejected with an <see cref="ArgumentException"/>, as is a configuration naming no source.
    /// Only a validated map additionally registers <c>FactoryMap</c>, <c>IAssetSearchService</c>
    /// and <c>IRouteService</c>.
    /// </summary>
    public static IServiceCollection AddFactoryWayfinding(
        this IServiceCollection services,
        Action<FactoryWayfindingOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var options = new FactoryWayfindingOptions();
        configure(options);

        var hasSiteRoot = !string.IsNullOrWhiteSpace(options.SiteRoot);
        var hasSiteName = !string.IsNullOrWhiteSpace(options.Site);
        if (hasSiteRoot && !hasSiteName)
        {
            throw new ArgumentException(
                "Factory Wayfinding requires both SiteRoot and Site. Site is missing.",
                nameof(configure));
        }

        if (!hasSiteRoot && hasSiteName)
        {
            throw new ArgumentException(
                "Factory Wayfinding requires both SiteRoot and Site. SiteRoot is missing.",
                nameof(configure));
        }

        // Every check runs before the first AddSingleton, so a rejected configuration leaves the
        // caller's service collection unchanged.
        var hasMapFile = !string.IsNullOrWhiteSpace(options.MapFilePath);
        var hasSite = hasSiteRoot && hasSiteName;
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
