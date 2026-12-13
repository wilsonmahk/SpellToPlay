using SpellToPlay.Models;
using SpellToPlay.Services;

namespace SpellToPlay.Tests;

public class TimerServiceTests
{
    // Most tests check the countdown on its own, so they turn the rest off.
    private static readonly AppSettings Settings = new() { ChallengeIntervalMinutes = 60, RewardMinutes = 30, RestMinutes = 0 };
    private static readonly AppSettings WithRest = new() { ChallengeIntervalMinutes = 60, RewardMinutes = 60, RestMinutes = 30 };

    private DateTime _now = new(2026, 12, 12, 9, 0, 0, DateTimeKind.Utc);

    private TimerService NewTimer(TimerState? state = null) => new(state ?? new TimerState(), Settings, () => _now);

    /// <summary>Moves the fake clock forward in normal one-second ticks.</summary>
    private static bool RunFor(TimerService timer, ref DateTime now, TimeSpan duration)
    {
        var becameDue = false;
        for (var i = 0; i < (int)duration.TotalSeconds; i++)
        {
            now = now.AddSeconds(1);
            becameDue |= timer.Tick();
        }

        return becameDue;
    }

    [Fact]
    public void FirstRun_StartsWithFullInterval()
    {
        Assert.Equal(TimeSpan.FromMinutes(60), NewTimer().Remaining);
    }

    [Fact]
    public void Ticks_CountDownTheRemainingTime()
    {
        var timer = NewTimer();

        RunFor(timer, ref _now, TimeSpan.FromMinutes(10));

        Assert.Equal(TimeSpan.FromMinutes(50), timer.Remaining);
        Assert.False(timer.IsChallengeDue);
    }

    [Fact]
    public void ChallengeBecomesDue_ExactlyOnceWhenTimeRunsOut()
    {
        var timer = NewTimer();

        Assert.True(RunFor(timer, ref _now, TimeSpan.FromMinutes(60)));
        Assert.True(timer.IsChallengeDue);
        Assert.Equal(TimeSpan.Zero, timer.Remaining);

        _now = _now.AddSeconds(1);
        Assert.False(timer.Tick());
    }

    [Fact]
    public void SleepGap_IsNotCounted()
    {
        var timer = NewTimer();

        _now = _now.AddHours(8); // computer asleep overnight
        timer.Tick();

        Assert.Equal(TimeSpan.FromMinutes(60), timer.Remaining);
    }

    [Fact]
    public void ClockGoingBackwards_IsIgnored()
    {
        var timer = NewTimer();

        _now = _now.AddMinutes(-5);
        timer.Tick();

        Assert.Equal(TimeSpan.FromMinutes(60), timer.Remaining);
    }

    [Fact]
    public void GrantReward_StartsNewPeriodAndClearsChallenge()
    {
        var timer = NewTimer();
        timer.MakeDueNow();

        timer.GrantReward();

        Assert.False(timer.IsChallengeDue);
        Assert.Equal(TimeSpan.FromMinutes(30), timer.Remaining);
    }

    [Fact]
    public void Restart_KeepsRemainingTime()
    {
        var timer = NewTimer();
        RunFor(timer, ref _now, TimeSpan.FromMinutes(25));

        var restarted = NewTimer(timer.State);

        Assert.Equal(TimeSpan.FromMinutes(35), restarted.Remaining);
    }

    [Fact]
    public void Restart_WhileChallengeDue_KeepsItDue()
    {
        var timer = NewTimer();
        timer.MakeDueNow();

        var restarted = NewTimer(timer.State);

        Assert.True(restarted.IsChallengeDue);
    }

    [Fact]
    public void ShorterIntervalInSettings_ClampsSavedTime()
    {
        var state = new TimerState { RemainingSeconds = 5 * 60 * 60 };

        var timer = NewTimer(state);

        Assert.Equal(TimeSpan.FromMinutes(60), timer.Remaining);
    }

    [Fact]
    public void LoweringOnlyTheInterval_ShortensTheCurrentCountdown()
    {
        var timer = NewTimer(); // 60 minutes left; reward is 30

        timer.UpdateSettings(new AppSettings { ChallengeIntervalMinutes = 10, RewardMinutes = 60 });

        Assert.Equal(TimeSpan.FromMinutes(10), timer.Remaining);
    }

    [Fact]
    public void RaisingTheTimes_DoesNotChangeTheCurrentCountdown()
    {
        var timer = NewTimer();
        RunFor(timer, ref _now, TimeSpan.FromMinutes(5));

        timer.UpdateSettings(new AppSettings { ChallengeIntervalMinutes = 90, RewardMinutes = 45 });

        Assert.Equal(TimeSpan.FromMinutes(55), timer.Remaining);
    }

    [Fact]
    public void UpdateSettings_UsesNewRewardAndClampsRemainingTime()
    {
        var timer = NewTimer();

        timer.UpdateSettings(new AppSettings { ChallengeIntervalMinutes = 20, RewardMinutes = 10 });
        Assert.Equal(TimeSpan.FromMinutes(20), timer.Remaining);

        timer.GrantReward();
        Assert.Equal(TimeSpan.FromMinutes(10), timer.Remaining);
    }

    [Fact]
    public void ParentAddMinutes_AddsTimeAndCancelsChallenge()
    {
        var timer = NewTimer();
        timer.MakeDueNow();

        timer.AddMinutes(15);

        Assert.False(timer.IsChallengeDue);
        Assert.Equal(TimeSpan.FromMinutes(15), timer.Remaining);
    }

    [Theory]
    [InlineData(59 * 60 + 5, "59:05")]
    [InlineData(3600, "1:00:00")]
    [InlineData(0, "00:00")]
    public void Format_ShowsMinutesAndSeconds(int seconds, string expected)
    {
        Assert.Equal(expected, TimerService.Format(TimeSpan.FromSeconds(seconds)));
    }

    [Fact]
    public void TimeRunningOut_StartsARest_ThenTheChallenge_ThenNewTime()
    {
        var timer = new TimerService(new TimerState(), WithRest, () => _now);

        Assert.True(RunFor(timer, ref _now, TimeSpan.FromMinutes(60)));
        Assert.Equal(TimerPhase.Resting, timer.Phase);
        Assert.False(timer.IsChallengeDue);
        Assert.Equal(TimeSpan.FromMinutes(30), timer.RestRemaining);

        RunFor(timer, ref _now, TimeSpan.FromMinutes(29));
        Assert.Equal(TimerPhase.Resting, timer.Phase);

        Assert.True(RunFor(timer, ref _now, TimeSpan.FromMinutes(1)));
        Assert.Equal(TimerPhase.ChallengeDue, timer.Phase);

        timer.GrantReward();
        Assert.Equal(TimerPhase.Using, timer.Phase);
        Assert.Equal(TimeSpan.FromMinutes(60), timer.Remaining);
    }

    [Fact]
    public void RestKeepsGoing_WhileTheComputerIsOff()
    {
        var state = new TimerState { RemainingSeconds = 0, RestEndsUtc = _now.AddMinutes(30) };
        _now = _now.AddMinutes(45); // switched off, then back on

        var timer = new TimerService(state, WithRest, () => _now);
        timer.Tick();

        Assert.Equal(TimerPhase.ChallengeDue, timer.Phase);
    }

    [Fact]
    public void RestIsNeverLongerThanTheSetting()
    {
        var state = new TimerState { RemainingSeconds = 0, RestEndsUtc = _now.AddHours(5) };

        var timer = new TimerService(state, WithRest, () => _now);

        Assert.Equal(TimeSpan.FromMinutes(30), timer.RestRemaining);
    }

    [Fact]
    public void ParentCanEndTheRest()
    {
        var timer = new TimerService(new TimerState { RemainingSeconds = 0, RestEndsUtc = _now.AddMinutes(20) }, WithRest, () => _now);
        timer.MakeDueNow();
        Assert.Equal(TimerPhase.ChallengeDue, timer.Phase);

        var timer2 = new TimerService(new TimerState { RemainingSeconds = 0, RestEndsUtc = _now.AddMinutes(20) }, WithRest, () => _now);
        timer2.AddMinutes(60);
        Assert.Equal(TimerPhase.Using, timer2.Phase);
        Assert.Equal(TimeSpan.FromMinutes(60), timer2.Remaining);
    }

    [Fact]
    public void TurningRestOff_GoesStraightToTheSpelling()
    {
        var timer = new TimerService(new TimerState { RemainingSeconds = 0, RestEndsUtc = _now.AddMinutes(20) }, WithRest, () => _now);

        timer.UpdateSettings(new AppSettings { ChallengeIntervalMinutes = 60, RewardMinutes = 60, RestMinutes = 0 });

        Assert.Equal(TimerPhase.ChallengeDue, timer.Phase);
    }
}
