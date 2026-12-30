# Factory Wayfinding Spec

A WinUI 3 library for mapping the factory floor and helping employees find racks, presses, and
equipment, using built-in GPS when available and Bluetooth LE beacons for indoor positioning. No
Wi-Fi positioning is used.

## Purpose

Provide a reusable library project in `MTM_WinUI3_Library` that lets a host application:

- Show an interactive factory floor map with racks, presses, zones, and equipment.
- Search for an asset and display its location the way a store app shows a product location
  (for example, "Rack A-12 · Aisle 14 · Bay 3 · Floor 1").
- Show the employee's current position as a "You are here" marker and guide them to the asset.
- Use the device's built-in GPS when a GNSS receiver is present, and disable GPS cleanly when it is
  not.
- Use Bluetooth LE beacons for indoor zone/aisle positioning.
- Fall back to manual check-in for devices with neither GPS nor a nearby beacon.
- Work completely offline with no Wi-Fi scanning, Wi-Fi positioning, or cloud map service.

## Environment Constraints

The development PC (`MTMFG-161`) has been probed and established the baseline:

- Windows 11 Business 26200, x64, Lenovo 12YH0028US.
- No GPS/GNSS receiver. No sensor devices are present. Windows geolocation returns
  `PositionSource = WiFi` with roughly 97 m accuracy; this value must be rejected because Wi-Fi
  positioning is out of scope.
- Bluetooth radio is present and `BluetoothLEAdvertisementWatcher` starts successfully.
- Wi-Fi hardware exists but must not be used for positioning, scanning, or network discovery.
- .NET SDK 10 is installed, Windows App SDK 2.7.0 is in use, and NuGet is reachable.

## Confirmed Requirements

### No Wi-Fi Usage

The following are prohibited:

- `Windows.Devices.WiFi` (`WiFiAdapter`, `WiFiAdapter.ScanAsync`, network reports, BSSID/SSID reads).
- Native WLAN APIs (`WlanGetAvailableNetworkList`, `WlanScan`, `WlanQueryInterface`, and similar).
- Any Wi-Fi, cellular, or IP-derived Windows location. Only `PositionSource.Satellite` fixes may be
  accepted from `Windows.Devices.Geolocation`.
- Wi-Fi fingerprinting, RSSI collection, or SSID/BSSID storage of any kind.
- Azure Maps, Bing Maps, or any other cloud map/tile service. No `AZURE_MAPS_KEY` is required.

The library must remain fully functional without a Wi-Fi adapter. Network access is not required for
map display, search, positioning, or routing.

### Positioning Sources

1. **Built-in GPS (satellite only)**
    - Use `Windows.Devices.Geolocation.Geolocator`.
    - Call `Geolocator.RequestAccessAsync()` on the UI thread before accessing location.
    - Treat `Allowed`, `Denied`, `Unspecified`, and `StatusChanged` (`Ready`, `Disabled`, `NoData`,
      `NotAvailable`, `Initializing`) as explicit states.
    - Accept a fix only when `Geocoordinate.PositionSource` is `Satellite` and its `Accuracy` is
      within the configured maximum (default 50 m).
    - Reject `WiFi`, `Cellular`, `IPAddress`, and `Obfuscated` fixes and never display them.
    - On a device with no GNSS receiver, GPS status is **Disabled (not installed)**. The app must
      not crash, must not show an error dialog, and must continue with Bluetooth or manual
      positioning.
    - On a device with a GNSS receiver that has no fix yet, status is **Searching**; on permission
      denial, **Permission denied**; on location services off, **Location services off**.
    - Expose `IsGpsAvailable`, `GpsStatus`, `LastPosition`, and `PositionChanged`.

2. **Bluetooth LE beacons**
    - Use `BluetoothLEAdvertisementWatcher` with the `bluetooth` capability in packaged manifests.
    - A map defines beacons by advertisement identity (UUID/company ID, major/minor, or payload
      filter) and attaches each beacon to a floor coordinate or zone.
    - The provider smoothly resolves the nearest beacon or zone from RSSI over a short sampling
      window (for example, last 5–10 advertisements) and only reports a position when at least one
      beacon passes the configured RSSI threshold.
    - Positioning granularity is zone or aisle level, not centimetre-level trilateration.
    - Expose beacon ID, zone/aisle, estimated floor coordinate, RSSI, and last-seen timestamp.

3. **Manual check-in**
    - Map checkpoints (docks, kiosks, aisle markers, entrances, QR codes) are first-class map
      assets.
    - An employee can choose a checkpoint from a list or scan its QR code to set "You are here".
    - Manual check-in is always available, including on the current no-GPS desktop PC.

4. **Position resolver**
    - Priority: valid satellite GPS > valid Bluetooth beacon > manual check-in.
    - The employee can override the active source explicitly.
    - A position includes: source, floor ID, local floor coordinates, optional latitude/longitude,
      accuracy or zone confidence, zone/aisle, checkpoint ID (when applicable), and timestamp.
    - If no position is available, search and map display still work; routing asks "Where are you?"
      and offers manual check-in.

### Factory Floor Map

- Map hierarchy: **Site → Building → Floor → Zone → Aisle → Asset**.
- Supported asset types: **Rack**, **Press**, **Equipment**, **Checkpoint**, **Beacon**, and
  **Zone**.
- Asset fields: ID, type, display name, code (for example, `Rack A-12`), location text
  (aisle/bay/floor), floor ID, local `(x, y)` coordinates in metres, optional polygon footprint,
  search keywords, optional ERP/asset ID, optional notes.
- Floor plans are local raster images or SVG files stored with the map data. No remote tiles.
- Coordinates are local floor metres with an explicit origin and rotation. A georeference
  calibration (at least two control points per building or site) converts between local floor
  coordinates and latitude/longitude for GPS.
- Map data is human-readable, versioned JSON stored under `maps/<site>/` and validated on load.
  Schema version is required; invalid maps produce clear validation errors.
- Rendering uses `Mapsui.WinUI` with SkiaSharp: floor plan layer, asset pins with type-specific
  icons/colors, selected-asset highlight, route polyline, "You are here" marker, and accuracy ring
  when GPS is active.
- Multiple floors are supported in the data model. Routing in v1 is within a single floor;
  floor connectors are reserved for a later version.

### Search and Locate (Walmart-Style Experience)

- A search box finds assets by display name, code, type, location text, keywords, or ERP ID.
- Search is local, case-insensitive, supports partial matches, and ranks exact/prefix matches above
  substring matches.
- Each result shows name, type, location text, floor, and distance when a current position exists.
- Selecting a result centers the map on the asset, highlights its pin, and opens a details card
  containing the location text (for example, "Rack A-12 · Aisle 14 · Bay 3 · Floor 1"), asset
  type, and actions: **Show on map** and **Take me there**.
- If the employee is at a known position, the details card also shows straight-line distance.
- If no position is known, the card still shows the location text and map pin; routing prompts for
  a starting checkpoint.

### Routing and Directions

- Route over an aisle/waypoint graph defined in the map (nodes and walkable edges with lengths in
  metres).
- Use A* (or an equivalent shortest-path algorithm) with .NET's built-in `PriorityQueue`; keep the
  routing engine platform-neutral in the Core project.
- Return a route polyline and step-by-step text directions (distance and turn instructions, for
  example "Head north 20 m", "Turn right at Aisle 4").
- Route from the current position (or selected checkpoint) to the target asset.
- Routing must work fully offline and must not depend on any network service.

### Map Authoring

- Provide an editor workflow in the WinUI library (or a companion editor page) that can:
    - Import a floor plan image or SVG.
    - Set floor metadata and scale using two known reference points or real dimensions.
    - Drag and place racks, presses, equipment, and checkpoints.
    - Draw and connect aisle graph nodes and edges.
    - Assign beacons to floor coordinates or zones.
    - Run validation and save the map JSON files.
- Provide a CLI validator/import entry point if authoring is also needed for bulk asset lists.

### Library Structure

Follow the repository conventions (Core + WinUI library + tests, added to `slnx` and `README.md`):

- `MTM_WinUI3_Library.Factory_Wayfinding.Core` — `net10.0`; map models, JSON serialization,
  validation, search index, coordinate transforms/georeferencing, routing graph and A*,
  positioning contracts (`IPositionProvider`, `PositionSample`, availability states). No WinUI
  dependencies.
- `MTM_WinUI3_Library.Factory_Wayfinding` — `net10.0-windows10.0.22621.0`, WinUI 3 and
  Windows App SDK 2.7.0; GPS provider, Bluetooth beacon provider, composite position resolver,
  Mapsui-based factory map control, search/locate UI, route panel, map editor. DI registration via
  `services.AddFactoryWayfinding(...)`.
- `MTM_WinUI3_Library.Factory_Wayfinding.Cli` — optional map validation, import, and route inspection
  tool.
- `MTM_WinUI3_Library.Factory_Wayfinding.Tests` — xUnit + FluentAssertions tests for Core logic and
  provider state machines.

### Public API Surface (Minimum)

- `FactoryMap`, `Floor`, `Asset`, `Checkpoint`, `Beacon`, `AisleNode`, `AisleEdge`, `LocationText`.
- `IFactoryMapStore` — load, validate, save maps.
- `IAssetSearchService` — `Search(query, options)`.
- `IRouteService` — `FindRoute(from, to)`, returning polyline and steps.
- `IPositionProvider` — `Availability`, `Current`, `PositionChanged`, `StartAsync`, `StopAsync`.
- `GpsPositionProvider`, `BleBeaconPositionProvider`, `ManualPositionProvider`,
  `CompositePositionProvider` (or `PositionResolver`).
- `FactoryMapControl` and `FactoryWayfindingPage` (or composable controls) for the host app.

## UX Requirements

- The map fills the available area; search is always accessible; the details card is a bottom or
  side panel.
- A status chip always shows the active positioning source or a clear disabled state, such as
  "GPS disabled — no GNSS", "Bluetooth beacon", or "Manual checkpoint".
- Back, clear, and change-location actions are always available; no dead-end states.
- Follow the repository WinUI 3 scaling rules: no fixed pixel sizes for text containers, 4-epx
  spacing grid, theme resources for colors, and DPI-independent layout.
- The initial release is keyboard-accessible and uses readable UI Automation names.

## Non-Functional Requirements

- **Offline-first:** map, search, positioning, and routing work with no network.
- **No Wi-Fi:** no code path references Wi-Fi APIs; enforced by code review and a test that scans
  the library for prohibited API usage or verifies the positioning abstraction exposes only GPS,
  Bluetooth, and manual providers.
- **Privacy:** location is used only on-device and is never stored or transmitted unless the host
  app explicitly does so; no SSID/BSSID or Wi-Fi data is collected.
- **Performance:** map load under 1 second for a typical floor; asset search under 100 ms for up to
  10,000 assets; route calculation under 50 ms for a graph with 1,000 nodes.
- **Testability:** Core positioning/routing/search logic has no static Windows dependencies and is
  tested with fake providers and sample maps.
- **Diagnostics:** GPS/Bluetooth state changes are observable through logging hooks without
  blocking the UI.

## Acceptance Criteria

- On the current PC with no GNSS, GPS status is **Disabled (not installed)**; the app does not crash
  and never displays a Wi-Fi-derived position.
- With a real GNSS device, a `Satellite` fix produces a "You are here" marker and accuracy ring.
- Non-satellite `PositionSource` values are rejected by unit tests.
- With BLE beacons present and mapped, the provider reports the correct zone/aisle.
- With neither GPS nor beacons, manual checkpoint check-in sets the start position and routing works.
- Searching a rack, press, or equipment record returns the expected result, highlights its pin,
  centers the map, and shows the Walmart-style location text.
- "Take me there" draws an aisle route and lists step-by-step directions.
- The map renders forever without a network connection and without an Azure Maps key.
- The library contains no references to `Windows.Devices.WiFi` or `Wlan*` APIs.
- Core tests cover map validation, georeferencing, search ranking, A* routing, and provider state
  transitions.

## Out of Scope

- Wi-Fi positioning, Wi-Fi RTLS/fingerprinting, and Wi-Fi scanning.
- Cloud map providers, Azure Maps, Bing Maps, and online geocoding/routing.
- Ultra-wideband (UWB) and RFID tracking.
- AR camera overlays and light-up shelf labels.
- Multi-floor routing (data model prepared; routing implementation deferred).
- Time-and-attendance, work-order, ERP synchronization, and asset-maintenance features.

## See Also

- [Get the user's location — Windows apps](https://learn.microsoft.com/en-us/windows/apps/develop/maps-and-location/get-location)
- [Bluetooth LE Advertisements — Windows apps](https://learn.microsoft.com/en-us/windows/apps/develop/devices-sensors/ble-beacon)
- [Mapsui.WinUI on NuGet](https://www.nuget.org/packages/Mapsui.WinUI/)
- [OGC Indoor Mapping Data Format (IMDF)](https://www.ogc.org/standards/indoor-mapping-data-format/)
