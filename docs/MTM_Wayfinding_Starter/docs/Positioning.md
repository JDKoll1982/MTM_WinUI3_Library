# Location state machine and commissioning

## Enforce the no-wireless-positioning boundary

Only Bluetooth beacon advertisements are allowed for indoor radio location. No network identities, Wi-Fi API references, signal collection from access points, WLAN calls, requests to cloud providers or use of cached system coordinates. Do not request Windows location merely to detect hardware.

Provision a host inventory flag with Absent, VerifiedBuiltIn and Unknown. For MTMFG-161 select Absent from the supplied probe. Skip Geolocator construction, subscriptions and prompts. Show **Disabled (not installed)**. Unknown means **GPS not verified** and stays off pending device inventory. A WiFi fix, missing sensor entry, timeout or denial alone never proves hardware absence.

Windows Location can use network-derived inputs independently of this library. A source comparison constrains what reaches the app. It cannot ensure system-level radio silence or prevent independent Windows telemetry. For a strict deployment, default the Windows provider off until IT verifies the device and OS configuration with no prohibited location inputs. If such isolation cannot be established, leave GPS off and use BLE/manual. A dedicated device interface would require a separate scope decision.

## GPS adapter

| Event | Output and action |
|---|---|
| Verified and policy permits | User enables GPS. Await RequestAccessAsync in foreground on UI thread. Avoid repeated prompts. |
| Denied / Unspecified | Permission denied / Access unavailable. Clear position and offer checkpoint. |
| Allowed | Subscribe once, start timeout, listen for StatusChanged and PositionChanged. |
| Initializing / NoData / NotInitialized | Searching, no fresh position. |
| Disabled / NotAvailable | Location services off / GPS unavailable. Clear active sample, re-evaluate resolver. |
| Ready | Searching until a valid sample arrives. No marker from status alone. |
| Invalid fix, expired fix or access revoked | Drop active GPS sample and accuracy ring immediately. Recompute even if no other event arrives. |
| Stop, suspend, window close | Invalidate generation, detach, stop timer, clear data. Recheck authorization on resume. |

At the native boundary evaluate this **before extracting coordinates**, including any initial or cached result.

```csharp
if (coordinate.PositionSource != Windows.Devices.Geolocation.PositionSource.Satellite ||
    !PositionPolicy.AcceptFix(true, coordinate.Accuracy, options.MaximumAccuracyMetres))
{
    InvalidateGps();
    return;
}
```

Use the actual enum. Reject Cellular, WiFi, IPAddress, Unknown, Default, Obfuscated and future values. Only accept finite in-range lat/lon, finite nonnegative horizontal accuracy ≤50 m by default, valid timestamp no older than 15 s and calibrated same-floor projection within bounds. Do not infer the floor from latitude alone. Draw an uncertainty ring in world metres. The acceptance ceiling is too coarse to identify many adjacent aisles. A valid fix can show a marker while still requiring checkpoint confirmation for directions.

## BLE adapter

1. Start a passive BluetoothLEAdvertisementWatcher only for an active session. Bind Received and Stopped before Start. Validate Bluetooth capability and radio state. Treat unsupported, denied, radio off and aborted as distinct unavailable reasons. Keep manual check-in usable.
2. Parse only expected manufacturer or service frames. Check payload length, declared company/format, exact UUID bytes and major/minor byte order against vendor fixtures. The demo uses UUID/major/minor only. Define a versioned schema extension for other payload filters. Ignore unmapped frames immediately. Never save device addresses, raw frames or unrelated signals.
3. Use the reference replay in tests/beacons.py. Per known identity retain at most seven readings from the last eight seconds. Evaluate once per second. Require three observations and median ≥ −75 dBm. Break entry ties by stable ID. A challenger must lead by at least 6 dB on two consecutive evaluations. Re-select immediately when incumbent expires. A timer must clear stale positions during silence.
4. Publish beacon ID, zone/aisle, estimated approach, median dBm, last observation timestamp and qualitative confidence. These are approximate zone estimates. Never turn signal strength into precise range. Clear samples on map change and ignore late callbacks after Stop. Await Stopped before restart, detach handlers and serialize operations. Use bounded retry only while active.
5. Walk each aisle in both directions carrying the actual device. Include intersections, metal stock, machinery operating, blocked line of sight, crowded shifts and adjacent floors. Log aggregate correct/wrong zone counts, transition delay and silent intervals without identifiers or paths. Tune threshold/window per site. Disable ambiguous bindings until retested.

## Manual and resolver

Resolve a typed code, selected entry or local scanner token by exact match within the active site and floor. The synthetic token mtm:demo:F1:d maps to Receiving dock. Never open a scanned URI. Unknown, expired revision or wrong-floor tokens show a corrective message. Camera support is a host decision. A scanner delivering text can exercise this flow without camera access.

Automatic uses valid satellite, then eligible BLE, then last confirmed manual checkpoint. Pinned source mode suppresses other candidates. When a pin goes stale prompt **Choose a checkpoint** or **Return to automatic**. A manual check-in explicitly pins Manual until changed. Clear manual state on logout, floor change, session end or map revision. Mark the checkpoint as a fixed starting location, never live tracking. Re-evaluate after every event and clock tick. Emit only meaningful changes. Allow diagnostics with provider, transition and reason code only. No coordinates, identifiers, query text or raw errors in logs, analytics, crash attachments or automatic screenshots.
