namespace MTM_WinUI3_Library.Factory_Wayfinding.Core;

public enum Source { Manual, Beacon, Satellite }
public enum Availability { Unknown, NotInstalled, Denied, ServicesOff, Searching, Ready, Unavailable }
public sealed record PositionSample(Source Source, string FloorId, double X, double Y,
    DateTimeOffset Timestamp, double? Accuracy = null, string? Zone = null, string? CheckpointId = null,
    double? Latitude = null, double? Longitude = null, string? BeaconId = null, double? Rssi = null);
public interface IPositionProvider : IAsyncDisposable
{
    Availability Availability { get; }
    PositionSample? Current { get; }
    event EventHandler<PositionSample?>? PositionChanged;
    Task StartAsync(CancellationToken token);
    Task StopAsync(CancellationToken token);
}
public static class PositionPolicy
{
    // Windows adapters must compare the actual enum before reading coordinate values.
    public static bool AcceptFix(bool isSatellite, double accuracy, double maximum = 50) =>
        isSatellite && double.IsFinite(accuracy) && double.IsFinite(maximum)
        && maximum > 0 && accuracy >= 0 && accuracy <= maximum;

    /// <summary>
    /// Returns the maximum age a reading of the source may have and still be usable, or
    /// <see langword="null"/> when the source has no age limit.
    /// </summary>
    public static TimeSpan? MaximumAge(Source source) => source switch
    {
        Source.Satellite => TimeSpan.FromSeconds(15),
        Source.Beacon => TimeSpan.FromSeconds(8),
        _ => null,
    };

    // Input is already authenticated against the active map, allowed sources and provider state.
    public static PositionSample? Resolve(IEnumerable<PositionSample> candidates, DateTimeOffset now,
        Source? pinned = null, double maximum = 50) =>
        candidates.Where(s => (pinned is null || pinned == s.Source) && s.Timestamp <= now
            && double.IsFinite(s.X) && double.IsFinite(s.Y) && !string.IsNullOrWhiteSpace(s.FloorId))
        .Where(s => s.Source switch
        {
            Source.Satellite => s.Accuracy is double a && AcceptFix(true, a, maximum)
                && MaximumAge(Source.Satellite) is TimeSpan satelliteAge && now - s.Timestamp <= satelliteAge,
            Source.Beacon => !string.IsNullOrEmpty(s.BeaconId)
                && MaximumAge(Source.Beacon) is TimeSpan beaconAge && now - s.Timestamp <= beaconAge,
            Source.Manual => !string.IsNullOrEmpty(s.CheckpointId),
            _ => false
        })
        .OrderByDescending(s => s.Source).ThenByDescending(s => s.Timestamp).FirstOrDefault();
}
