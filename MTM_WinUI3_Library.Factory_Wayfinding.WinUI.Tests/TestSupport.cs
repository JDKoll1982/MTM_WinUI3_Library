using Microsoft.Extensions.DependencyInjection;
using MTM_WinUI3_Library.Factory_Wayfinding.Controls;
using MTM_WinUI3_Library.Factory_Wayfinding.Core;
using MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure;
using MTM_WinUI3_Library.Factory_Wayfinding.Services;
using MTM_WinUI3_Library.Factory_Wayfinding.ViewModels;
using MTM_WinUI3_Library.Factory_Wayfinding.Views;
using Xunit;

namespace MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests;

/// <summary>The linked synthetic demo map, optionally under a unique site name.</summary>
internal static class DemoMaps
{
    public static FactoryMap Load(string? site = null)
    {
        using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "demo.json"));
        var map = FactoryMap.ReadDemo(stream);
        return site is null ? map : map with { Site = site };
    }
}

/// <summary>Descriptor assertions for the registrations every configuration gets.</summary>
internal static class RegistrationAssertions
{
    public static void AlwaysRegistered(IServiceCollection services)
    {
        Assert.Equal(
            ServiceLifetime.Singleton,
            Assert.Single(services, descriptor => descriptor.ServiceType == typeof(FactoryWayfindingOptions)).Lifetime);
        var providerDescriptor = Assert.Single(
            services,
            descriptor => descriptor.ServiceType == typeof(IService_FactoryWayfindingMapProvider));
        Assert.Equal(ServiceLifetime.Singleton, providerDescriptor.Lifetime);
        Assert.Equal(typeof(Service_FactoryWayfindingMapProvider), providerDescriptor.ImplementationType);
        Transient<ViewModel_FactoryWayfinding>(services);
        Transient<FactoryWayfindingPage>(services);
        Transient<FactoryMapControl>(services);
    }

    public static void Transient<T>(IServiceCollection services)
    {
        var descriptor = Assert.Single(services, candidate => candidate.ServiceType == typeof(T));

        Assert.Equal(ServiceLifetime.Transient, descriptor.Lifetime);
        Assert.Equal(typeof(T), descriptor.ImplementationType);
    }
}
