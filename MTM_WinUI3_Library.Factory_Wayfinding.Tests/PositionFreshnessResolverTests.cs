using MTM_WinUI3_Library.Factory_Wayfinding.Core;
using Xunit;

namespace MTM_WinUI3_Library.Factory_Wayfinding.Tests;

public sealed class PositionFreshnessResolverTests
{
    private static readonly DateTimeOffset Origin = new(2027, 1, 2, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Current_ReadsTheInjectedClock_SoASatelliteReadingIsCurrentAtTheLimitAndGoneASecondLater()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var resolver = new PositionFreshnessResolver(clock);
        var reading = Satellite(Origin);

        Assert.Equal(reading, resolver.Offer(reading));
        Assert.Equal(reading, resolver.Current);

        clock.Advance(TimeSpan.FromSeconds(15));
        Assert.Equal(reading, resolver.Current);

        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Null(resolver.Current);
    }

    [Fact]
    public void Current_UsesTheBeaconLimit_SoABeaconReadingIsCurrentAtEightSecondsAndGoneAtNine()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var resolver = new PositionFreshnessResolver(clock);
        var reading = Beacon(Origin);

        Assert.Equal(reading, resolver.Offer(reading));

        clock.Advance(TimeSpan.FromSeconds(8));
        Assert.Equal(reading, resolver.Current);

        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Null(resolver.Current);
    }

    [Fact]
    public void Offer_AFutureReadingIsNeverCurrentUntilTheClockReachesItsTimestamp()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var resolver = new PositionFreshnessResolver(clock);
        var future = Satellite(Origin.AddSeconds(2));

        Assert.Null(resolver.Offer(future));
        Assert.Null(resolver.Current);

        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Null(resolver.Current);

        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(future, resolver.Current);
    }

    [Fact]
    public void Current_PrefersSatelliteThenBeaconThenManualAndKeepsTheLastOfferedReadingPerSource()
    {
        using var clock = new FakeTimeProvider(Origin.AddSeconds(10));
        using var resolver = new PositionFreshnessResolver(clock);
        var olderSatellite = Satellite(Origin.AddSeconds(1));
        var newerSatellite = Satellite(Origin.AddSeconds(4));
        var beacon = Beacon(Origin.AddSeconds(5));
        var manual = Manual(Origin);

        Assert.Equal(manual, resolver.Offer(manual));
        Assert.Equal(beacon, resolver.Offer(beacon));
        Assert.Equal(olderSatellite, resolver.Offer(olderSatellite));
        Assert.Equal(newerSatellite, resolver.Offer(newerSatellite));
    }

    [Fact]
    public void Offer_AManualCheckInNeverAgesOut()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var resolver = new PositionFreshnessResolver(clock);
        var manual = Manual(Origin);

        Assert.Equal(manual, resolver.Offer(manual));

        clock.Advance(TimeSpan.FromDays(1));

        Assert.Equal(manual, resolver.Current);
    }

    [Fact]
    public void Pin_SuppressesEveryOtherSource_AndLeavesCurrentNullWhenThePinnedSourceHasNoFreshReading()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var resolver = new PositionFreshnessResolver(clock);
        var satellite = Satellite(Origin);
        var beacon = Beacon(Origin);
        var manual = Manual(Origin);

        resolver.Offer(satellite);
        resolver.Offer(manual);

        Assert.Null(resolver.Pin(Source.Beacon));
        Assert.Equal(Source.Beacon, resolver.PinnedSource);
        Assert.Null(resolver.Current);

        Assert.Equal(beacon, resolver.Offer(beacon));
        Assert.Equal(manual, resolver.Pin(Source.Manual));
        Assert.Equal(manual, resolver.Current);

        Assert.Equal(satellite, resolver.Pin(null));
        Assert.Null(resolver.PinnedSource);
    }

    [Fact]
    public void TwoResolversOnSeparateClocks_KeepIndependentCurrentReadings()
    {
        using var firstClock = new FakeTimeProvider(Origin);
        using var secondClock = new FakeTimeProvider(Origin);
        using var first = new PositionFreshnessResolver(firstClock);
        using var second = new PositionFreshnessResolver(secondClock);
        var firstReading = Satellite(Origin);
        var secondReading = Satellite(Origin);

        first.Offer(firstReading);
        second.Offer(secondReading);

        firstClock.Advance(TimeSpan.FromSeconds(16));

        Assert.Null(first.Current);
        Assert.Equal(secondReading, second.Current);
    }

    [Fact]
    public void Changed_IsRaisedOnceWhenTheSatelliteLimitPasses_AndNotWhileTheOutcomeStaysTheSame()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var resolver = new PositionFreshnessResolver(clock);
        var raised = 0;
        resolver.Changed += (_, _) => raised++;
        var reading = Satellite(Origin);

        resolver.Offer(reading);

        clock.Advance(TimeSpan.FromSeconds(15));
        Assert.Equal(0, raised);
        Assert.Equal(reading, resolver.Current);

        clock.Advance(TimeSpan.FromTicks(1));
        Assert.Equal(1, raised);
        Assert.Null(resolver.Current);

        clock.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(1, raised);
        Assert.Null(resolver.Current);
    }

    [Fact]
    public void Changed_IsRaisedOnceWhenTheBeaconLimitPasses_AtTheLimitStillFresh()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var resolver = new PositionFreshnessResolver(clock);
        var raised = 0;
        resolver.Changed += (_, _) => raised++;
        var reading = Beacon(Origin);

        resolver.Offer(reading);

        clock.Advance(TimeSpan.FromSeconds(8));
        Assert.Equal(0, raised);
        Assert.Equal(reading, resolver.Current);

        clock.Advance(TimeSpan.FromTicks(1));
        Assert.Equal(1, raised);
        Assert.Null(resolver.Current);

        clock.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(1, raised);
    }

    [Fact]
    public void WhenTheHigherPriorityReadingExpires_TheStillFreshLowerReadingTakesOverInTheSameEvaluation()
    {
        using var clock = new FakeTimeProvider(Origin.AddSeconds(9));
        using var resolver = new PositionFreshnessResolver(clock);
        var changes = new List<PositionSample?>();
        resolver.Changed += (_, _) => changes.Add(resolver.Current);
        var satellite = Satellite(Origin);
        var beacon = Beacon(Origin.AddSeconds(9));

        resolver.Offer(satellite);
        resolver.Offer(beacon);
        Assert.Equal(satellite, resolver.Current);

        clock.Advance(TimeSpan.FromSeconds(7));
        Assert.Equal(beacon, resolver.Current);
        Assert.Equal(new PositionSample?[] { beacon }, changes);

        clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Null(resolver.Current);
        Assert.Equal(new PositionSample?[] { null }, changes.Skip(1));
    }

    [Fact]
    public void NoCallbackFiresAfterReset_HoweverFarTheClockAdvances()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var resolver = new PositionFreshnessResolver(clock);
        var raised = 0;
        resolver.Changed += (_, _) => raised++;
        resolver.Offer(Satellite(Origin));

        resolver.Reset();
        clock.Advance(TimeSpan.FromHours(1));

        Assert.Equal(0, raised);
        Assert.Null(resolver.Current);
    }

    [Fact]
    public void NoCallbackFiresAfterDispose_HoweverFarTheClockAdvances()
    {
        using var clock = new FakeTimeProvider(Origin);
        var resolver = new PositionFreshnessResolver(clock);
        var raised = 0;
        resolver.Changed += (_, _) => raised++;
        resolver.Offer(Satellite(Origin));

        resolver.Dispose();
        clock.Advance(TimeSpan.FromHours(1));

        Assert.Equal(0, raised);
        Assert.Null(resolver.Current);
        Assert.Null(resolver.Offer(Satellite(clock.GetUtcNow())));
    }

    [Fact]
    public void AfterAReadingIsDropped_NoExpiryCallbackForItFiresOnTheClock()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var resolver = new PositionFreshnessResolver(clock);
        var raised = 0;
        resolver.Changed += (_, _) => raised++;
        resolver.Offer(Satellite(Origin));

        resolver.ReportLoss(Source.Satellite);
        clock.Advance(TimeSpan.FromHours(1));

        Assert.Equal(0, raised);
        Assert.Null(resolver.Current);
    }

    [Fact]
    public void PinnedSource_SuppressesOtherSourcesAndRaisesNothingWhileThePinnedSourceIsAbsent()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var resolver = new PositionFreshnessResolver(clock);
        var raised = 0;
        resolver.Changed += (_, _) => raised++;
        Assert.Null(resolver.Pin(Source.Beacon));

        Assert.Null(resolver.Offer(Satellite(Origin)));
        Assert.Null(resolver.Offer(Manual(Origin)));
        Assert.Null(resolver.Offer(Beacon(Origin.AddSeconds(-9))));

        clock.Advance(TimeSpan.FromSeconds(16));

        Assert.Null(resolver.Current);
        Assert.Equal(0, raised);
        Assert.Equal(Source.Beacon, resolver.PinnedSource);
    }

    [Fact]
    public void ReportLoss_DropsTheReadingBeforeItsLimit_AndReleasesThePinItHeld()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var resolver = new PositionFreshnessResolver(clock);
        var satellite = Satellite(Origin);
        var beacon = Beacon(Origin);

        resolver.Offer(satellite);
        resolver.Offer(beacon);
        Assert.Equal(satellite, resolver.Pin(Source.Satellite));

        Assert.Equal(beacon, resolver.ReportLoss(Source.Satellite));
        Assert.Null(resolver.PinnedSource);
        Assert.Equal(beacon, resolver.Current);

        Assert.Null(resolver.ReportLoss(Source.Beacon));
        clock.Advance(TimeSpan.FromSeconds(16));
        Assert.Null(resolver.Current);
    }

    [Fact]
    public void PinAndLossOnOneResolver_LeaveAnotherResolverAndItsTimerUntouched()
    {
        using var firstClock = new FakeTimeProvider(Origin);
        using var secondClock = new FakeTimeProvider(Origin);
        using var first = new PositionFreshnessResolver(firstClock);
        using var second = new PositionFreshnessResolver(secondClock);
        var firstChanges = 0;
        var secondChanges = 0;
        first.Changed += (_, _) => firstChanges++;
        second.Changed += (_, _) => secondChanges++;
        var reading = Satellite(Origin);

        first.Offer(reading);
        second.Offer(reading);
        first.Pin(Source.Satellite);
        first.ReportLoss(Source.Satellite);

        Assert.Null(first.Current);
        Assert.Null(first.PinnedSource);
        Assert.Equal(reading, second.Current);
        Assert.Null(second.PinnedSource);

        secondClock.Advance(TimeSpan.FromSeconds(16));

        Assert.Equal(0, firstChanges);
        Assert.Equal(1, secondChanges);
        Assert.Null(second.Current);
    }

    [Fact]
    public void ClockMovingBackwards_RejectsAPreviouslyFreshReadingUntilTheClockReachesItAgain()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var resolver = new PositionFreshnessResolver(clock);
        var reading = Satellite(Origin);

        resolver.Offer(reading);
        Assert.Equal(reading, resolver.Current);

        clock.SetUtcNow(Origin.AddSeconds(-1));
        Assert.Null(resolver.Current);

        clock.SetUtcNow(Origin);
        Assert.Equal(reading, resolver.Current);
    }

    [Fact]
    public void Offer_AFarFutureReading_NeitherThrowsNorBlocksAnotherSource_AndBecomesCurrentWhenTheClockReachesIt()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var resolver = new PositionFreshnessResolver(clock);
        var farFuture = Origin.AddDays(60);
        var reading = Satellite(farFuture);
        var beacon = Beacon(Origin);

        Assert.Null(resolver.Offer(reading));
        Assert.Null(resolver.Current);
        Assert.Equal(beacon, resolver.Offer(beacon));
        Assert.Equal(beacon, resolver.Current);

        clock.SetUtcNow(farFuture);

        Assert.Equal(reading, resolver.Current);
    }

    [Fact]
    public void Offer_AReadingStampedAtTheMaximumInstant_NeitherThrowsNorBlocksAnotherSource()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var resolver = new PositionFreshnessResolver(clock);
        var reading = Satellite(DateTimeOffset.MaxValue);
        var beacon = Beacon(Origin);

        Assert.Null(resolver.Offer(reading));
        Assert.Null(resolver.Current);
        Assert.Equal(beacon, resolver.Offer(beacon));
        Assert.Equal(beacon, resolver.Current);
    }

    [Fact]
    public void Advance_ReachesAFarFutureReadingThroughTheClampedTimer_AndItExpiresAfterItsLimit()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var resolver = new PositionFreshnessResolver(clock);
        var farFuture = Origin.AddDays(60);
        var reading = Satellite(farFuture);
        var changes = 0;
        resolver.Changed += (_, _) => changes++;

        Assert.Null(resolver.Offer(reading));
        Assert.Equal(0, changes);

        clock.Advance(TimeSpan.FromDays(60));

        Assert.Equal(reading, resolver.Current);
        Assert.Equal(1, changes);

        clock.Advance(TimeSpan.FromSeconds(15));
        Assert.Equal(reading, resolver.Current);

        clock.Advance(TimeSpan.FromTicks(1));

        Assert.Null(resolver.Current);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void Offer_AReadingTenSecondsBeforeTheMaximumInstant_WhenTheClockIsAtThatInstant_StaysCurrentWithoutOverflow()
    {
        using var clock = new FakeTimeProvider(DateTimeOffset.MaxValue);
        using var resolver = new PositionFreshnessResolver(clock);
        var reading = Satellite(DateTimeOffset.MaxValue.AddSeconds(-10));

        Assert.Equal(reading, resolver.Offer(reading));
        Assert.Equal(reading, resolver.Current);
    }

    [Fact]
    public void Pin_AnUndefinedSource_IsRejected()
    {
        using var clock = new FakeTimeProvider(Origin);
        using var resolver = new PositionFreshnessResolver(clock);

        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Pin((Source)42));
        Assert.Null(resolver.PinnedSource);
    }

    private static PositionSample Satellite(DateTimeOffset takenAt) =>
        new(Source.Satellite, "F1", 10d, 50d, takenAt, Accuracy: 5d);

    private static PositionSample Beacon(DateTimeOffset takenAt) =>
        new(Source.Beacon, "F1", 74d, 30d, takenAt, Zone: "E", BeaconId: "b", Rssi: -62d);

    private static PositionSample Manual(DateTimeOffset takenAt) =>
        new(Source.Manual, "F1", 10d, 50d, takenAt, CheckpointId: "d");
}
