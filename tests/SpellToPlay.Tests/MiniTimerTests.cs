using SpellToPlay.Models;
using SpellToPlay.Services;
using SpellToPlay.ViewModels;

namespace SpellToPlay.Tests;

public sealed class MiniTimerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "SpellToPlayTests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // Temp files are cleaned up by Windows eventually.
        }
    }

    [Theory]
    [InlineData(7500, "2 h 5 min")]
    [InlineData(3600, "1 h")]
    [InlineData(2521, "43 min")]
    [InlineData(2520, "42 min")]
    [InlineData(1, "1 min")]
    public void Text_IsWholeMinutesRoundedUp(int seconds, string expected) =>
        Assert.Equal(expected, MiniTimer.TextFor(TimeSpan.FromSeconds(seconds)));

    [Theory]
    [InlineData(601, MiniTimerLevel.Plenty)]
    [InlineData(600, MiniTimerLevel.Soon)]
    [InlineData(301, MiniTimerLevel.Soon)]
    [InlineData(300, MiniTimerLevel.AlmostOver)]
    [InlineData(0, MiniTimerLevel.AlmostOver)]
    public void Level_ChangesAtTenAndFiveMinutes(int seconds, MiniTimerLevel expected) =>
        Assert.Equal(expected, MiniTimer.LevelFor(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void Setting_IsOnByDefault_AndIsKeptWhenSaved()
    {
        Assert.True(new AppSettings().Normalised().ShowMiniTimer);
        Assert.False(new AppSettings { ShowMiniTimer = false }.Normalised().ShowMiniTimer);
    }

    [Fact]
    public void Shows_OnlyDuringComputerTime_AndWhenSwitchedOn()
    {
        var timer = new TimerState();
        var main = Main(timer);
        Assert.True(main.ShowMiniTimer);

        timer.RestEndsUtc = DateTime.UtcNow.AddMinutes(5);
        Assert.False(main.ShowMiniTimer);

        timer.RestEndsUtc = null;
        timer.ChallengePending = true;
        Assert.False(main.ShowMiniTimer);

        timer.ChallengePending = false;
        main.Store.SaveSettings(new AppSettings { ShowMiniTimer = false }, pin: "");
        Assert.False(main.ShowMiniTimer);
    }

    [Fact]
    public void Hides_DuringPractice()
    {
        var main = Main(new TimerState());

        main.PractiseCommand.Execute(null);

        Assert.False(main.ShowMiniTimer);
    }

    private MainViewModel Main(TimerState state)
    {
        JsonStorage.Save(Path.Combine(_root, "words.json"), new[] { new SpellingWord { Id = 1, Word = "queue" } });
        var writer = new LocalDataWriter(_root, Path.Combine(_root, "timer.json"), Path.Combine(_root, "parent.json"));
        var store = DataStore.Open(_root, _root, _root, writer, seedDefaults: false);
        return new MainViewModel(store, new TimerService(state, store.Settings), new ParentSecret(), writer, isProtected: false);
    }
}
