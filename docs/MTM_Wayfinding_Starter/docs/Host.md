# Host integration and README fragment

## Repository README additions after verification

Add rows under Projects for MTM_WinUI3_Library.Factory_Wayfinding.Core (map and routing), MTM_WinUI3_Library.Factory_Wayfinding (WinUI adapter), .Cli (map tools) and .Tests (unit tests). State the tested minimum supported host OS separately from Workflow Screenshots. Label incomplete work as preview.

For the staged demo, reference the WinUI project from an x64 .NET 10 host and reference Core if needed. Supply the already validated synthetic file. This snippet uses the current registration extension.

```csharp
using Microsoft.Extensions.DependencyInjection;
using MTM_WinUI3_Library.Factory_Wayfinding.Core;
using MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure;

using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "maps", "demo", "map.json"));
FactoryMap demo = FactoryMap.ReadDemo(stream);
services.AddFactoryWayfinding(demo);
```

Ensure map.json and floor.svg are copied as Content into maps/demo in the host output and packaged image. Use a read-only local distribution path, plus a separate writable, access-controlled draft directory for editor hosts. Do not use the process current directory. File.OpenRead above is a demo startup example. Production loading belongs on a worker with validation before publishing the snapshot.

After implementing the page, register a window-scoped session, provider factory and page factory. Create the page from the host scope after DispatcherQueue and XamlRoot exist. Resolve the selected map revision and enable optional providers on foreground user action. Stop providers before scope disposal. The staged extension registers search and route only. Do not paste references to controls that have yet to be created.

## Packaged host

Merge supported entries into the existing Capabilities element of Package.appxmanifest for the host that actually uses these features. Put DeviceCapability entries after ordinary capabilities. Avoid duplicate declarations. Exclude location if the host does not enable GNSS.

```xml
<DeviceCapability Name="bluetooth" />
<DeviceCapability Name="location" />
```

The library does not grant host permissions. Test packaged and unpackaged separately. Unpackaged location still requires foreground access. No internet or network discovery capability is needed for the design. A camera-based QR reader requires a separate device review. Manual list and typed code must work without camera access.

## Deployment record

Record host version, OS/build, architecture, package graph, packaging mode, minimum tested OS, map revision, device inventory disposition, enabled providers, location policy approval, check-in method, observed offline results, acceptance reviewer and rollback revision. Exclude real employee positions and device identifiers from test evidence.
