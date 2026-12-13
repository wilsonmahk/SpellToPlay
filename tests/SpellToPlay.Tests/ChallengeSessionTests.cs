using SpellToPlay.Models;
using SpellToPlay.Services;

namespace SpellToPlay.Tests;

public class ChallengeSessionTests
{
    private static readonly SpellingWord[] FiveWords =
        new[] { "be", "she", "school", "friend", "again" }.Select((w, i) => new SpellingWord { Id = i + 1, Word = w }).ToArray();

    [Fact]
    public void ChildCanCompleteFiveWords_EvenWithMistakes()
    {
        var session = new ChallengeSession(FiveWords, hintsEnabled: true);

        for (var i = 0; i < FiveWords.Length; i++)
        {
            Assert.Equal(AnswerResult.Incorrect, session.Submit("zzz"));
            Assert.Equal(AnswerResult.Incorrect, session.Submit("zzz"));

            var result = session.Submit(session.CurrentWord.Word.ToUpperInvariant());

            if (i < FiveWords.Length - 1)
            {
                Assert.Equal(AnswerResult.Correct, result);
                session.MoveNext();
            }
            else
            {
                Assert.Equal(AnswerResult.Completed, result);
            }
        }

        Assert.True(session.IsComplete);
        Assert.Equal(5, session.CorrectCount);
    }

    [Fact]
    public void WrongAnswer_KeepsSameWordAndAllowsAnotherTry()
    {
        var session = new ChallengeSession(FiveWords, hintsEnabled: true);

        session.Submit("bee");

        Assert.Equal(0, session.CurrentIndex);
        Assert.Equal(1, session.FailedAttempts);
        Assert.False(session.IsCurrentAnswered);
        Assert.Equal(AnswerResult.Correct, session.Submit("be"));
    }

    [Fact]
    public void BlankAnswer_IsNotCountedAsATry()
    {
        var session = new ChallengeSession(FiveWords, hintsEnabled: true);

        Assert.Equal(AnswerResult.Blank, session.Submit("   "));
        Assert.Equal(0, session.FailedAttempts);
    }

    [Fact]
    public void CannotSkipAWordWithoutSpellingIt()
    {
        var session = new ChallengeSession(FiveWords, hintsEnabled: true);

        Assert.Throws<InvalidOperationException>(session.MoveNext);
    }

    [Fact]
    public void MovingOn_ResetsHints()
    {
        var session = new ChallengeSession(FiveWords, hintsEnabled: true);
        session.Submit("b");
        session.Submit("be");

        session.MoveNext();

        Assert.Equal(0, session.FailedAttempts);
        Assert.All(session.Tiles, t => Assert.Equal("", t.Letter));
    }

    [Fact]
    public void HintsOn_ShowsEmptyLetterBoxesFromTheStart()
    {
        var session = new ChallengeSession(FiveWords, hintsEnabled: true);

        Assert.True(session.ShowTiles);
        Assert.Equal(2, session.Tiles.Count); // "be"
        Assert.All(session.Tiles, t => Assert.Equal("", t.Letter));
    }

    [Fact]
    public void HintsOff_StillRevealsWordAfterEnoughTries_SoChildIsNeverStuck()
    {
        var session = new ChallengeSession(FiveWords, hintsEnabled: false);

        session.Submit("x");
        Assert.False(session.ShowTiles);

        for (var i = 1; i < SpellingService.FullRevealAttempts; i++)
        {
            session.Submit("x");
        }

        Assert.True(session.ShowTiles);
        Assert.Equal("be", string.Concat(session.Tiles.Select(t => t.Letter)));
    }
}
