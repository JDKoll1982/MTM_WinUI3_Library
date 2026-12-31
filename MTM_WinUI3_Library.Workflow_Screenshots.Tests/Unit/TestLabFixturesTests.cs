using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class TestLabFixturesTests
{
    [Fact]
    public void Clock_advances_deterministically_and_keeps_the_starting_instant_utc()
    {
        var clock = new TestTimeProvider();
        var start = clock.GetUtcNow();

        clock.Advance(TimeSpan.FromMilliseconds(750));

        clock.GetUtcNow().Should().Be(start.AddMilliseconds(750));
        clock.GetUtcNow().Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void Frame_source_returns_scripted_frames_in_order_and_rejects_exhaustion()
    {
        var first = new byte[] { 1, 2 };
        var second = new byte[] { 3, 4 };
        var source = new TestFrameSource(first, second);

        source.NextFrame().Should().Equal(first);
        source.NextFrame().Should().Equal(second);
        source.ReadCount.Should().Be(2);
        source.Remaining.Should().Be(0);
        source.Invoking(item => item.NextFrame()).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Media_sink_records_frames_completes_and_can_simulate_an_encoder_failure()
    {
        var sink = new TestMediaSink();
        var frame = new byte[] { 9 };

        sink.WriteFrame(frame);
        sink.FailOnFrameIndex = 1;
        sink.Invoking(item => item.WriteFrame(new byte[] { 10 }))
            .Should().Throw<IOException>()
            .WithMessage("*Simulated encoder failure*");
        sink.Frames.Should().ContainSingle().Which.Should().Equal(frame);
        sink.Completed.Should().BeFalse();

        sink.FailOnFrameIndex = null;
        sink.WriteFrame(new byte[] { 10 });
        sink.Complete();
        sink.Frames.Should().HaveCount(2);
        sink.Completed.Should().BeTrue();
    }

    [Fact]
    public void Temporary_filesystem_fixture_isolates_writes_and_removes_them_on_dispose()
    {
        var directory = new TempDirectory();
        var path = directory.Combine("captures", "A-12.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{}");

        Path.GetFullPath(path).Should().StartWith(Path.GetFullPath(directory.Path));
        directory.Dispose();
        Directory.Exists(directory.Path).Should().BeFalse();
    }
}
