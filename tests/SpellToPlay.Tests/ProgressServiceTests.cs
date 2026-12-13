using SpellToPlay.Models;
using SpellToPlay.Services;

namespace SpellToPlay.Tests;

public class ProgressServiceTests
{
    private static readonly DateTime Now = new(2026, 12, 12, 16, 0, 0, DateTimeKind.Utc);
    private static readonly SpellingWord Vehicle = new() { Id = 2, Word = "vehicle" };

    [Fact]
    public void NewWord_HasNoProgressAndIsNew()
    {
        var progress = new ProgressService();

        Assert.Null(progress.Get(Vehicle.Id));
        Assert.Equal(WordStatus.New, ProgressService.StatusOf(progress.Get(Vehicle.Id)));
    }

    [Fact]
    public void RightFirstTime_RecordsAllFields()
    {
        var progress = new ProgressService();

        progress.Record(Vehicle, wrongTries: 0, Now);

        var p = progress.Get(Vehicle.Id)!;
        Assert.Equal("vehicle", p.Word);
        Assert.Equal(1, p.TimesPractised);
        Assert.Equal(1, p.FirstTryCorrect);
        Assert.Equal(0, p.IncorrectCount);
        Assert.True(p.LastCorrectFirstTry);
        Assert.Equal(Now, p.LastPractisedUtc);
        Assert.Equal(WordStatus.Learning, ProgressService.StatusOf(p));
    }

    [Fact]
    public void WrongTries_MakeWordDifficultAndAddUp()
    {
        var progress = new ProgressService();

        progress.Record(Vehicle, wrongTries: 2, Now);
        progress.Record(Vehicle, wrongTries: 1, Now);

        var p = progress.Get(Vehicle.Id)!;
        Assert.Equal(3, p.IncorrectCount);
        Assert.Equal(0, p.FirstTryCorrect);
        Assert.False(p.LastCorrectFirstTry);
        Assert.Equal(WordStatus.Difficult, ProgressService.StatusOf(p));
    }

    [Fact]
    public void ThreeRightFirstTimeInARow_MakesWordKnown_AndAMistakeResetsIt()
    {
        var progress = new ProgressService();

        for (var i = 0; i < ProgressService.KnownStreak; i++)
        {
            progress.Record(Vehicle, 0, Now);
        }

        Assert.Equal(WordStatus.Known, ProgressService.StatusOf(progress.Get(Vehicle.Id)));

        progress.Record(Vehicle, 1, Now);
        Assert.Equal(WordStatus.Difficult, ProgressService.StatusOf(progress.Get(Vehicle.Id)));
    }

    [Fact]
    public void Weights_PutDifficultFirstAndKnownLast()
    {
        var difficult = new WordProgress { TimesPractised = 1, IncorrectCount = 2 };
        var learning = new WordProgress { TimesPractised = 1, FirstTryCorrect = 1, LastCorrectFirstTry = true, CorrectStreak = 1 };
        var known = new WordProgress { TimesPractised = 3, FirstTryCorrect = 3, LastCorrectFirstTry = true, CorrectStreak = 3 };

        Assert.True(ProgressService.Weight(difficult) > ProgressService.Weight(null));
        Assert.True(ProgressService.Weight(null) > ProgressService.Weight(learning));
        Assert.True(ProgressService.Weight(learning) > ProgressService.Weight(known));
        Assert.True(ProgressService.Weight(known) > 0);
    }

    [Fact]
    public void Reset_ClearsEverything()
    {
        var progress = new ProgressService();
        progress.Record(Vehicle, 1, Now);

        progress.Reset();

        Assert.Empty(progress.All);
    }
}
