using SpellToPlay.Models;
using SpellToPlay.Services;

namespace SpellToPlay.Tests;

public class SpellingServiceTests
{
    [Theory]
    [InlineData("apple")]
    [InlineData("Apple")]
    [InlineData("APPLE")]
    [InlineData("  apple ")]
    public void IsCorrect_IgnoresCaseAndSurroundingSpaces(string answer) =>
        Assert.True(SpellingService.IsCorrect("apple", answer));

    [Theory]
    [InlineData("aple")]
    [InlineData("apples")]
    [InlineData("ap ple")]
    [InlineData("")]
    [InlineData(null)]
    public void IsCorrect_RejectsWrongSpellings(string? answer) =>
        Assert.False(SpellingService.IsCorrect("apple", answer));

    [Fact]
    public void PickWords_ReturnsRequestedNumberOfDifferentWords()
    {
        var picked = SpellingService.PickWords(MakeWords(20), 5, null, new Random(1));

        Assert.Equal(5, picked.Count);
        Assert.Equal(5, picked.Select(w => w.Id).Distinct().Count());
    }

    [Fact]
    public void PickWords_OnlyUsesChosenLevel()
    {
        var picked = SpellingService.PickWords(MakeWords(20), 5, 2, new Random(1));

        Assert.NotEmpty(picked);
        Assert.All(picked, w => Assert.Equal(2, w.Level));
    }

    [Fact]
    public void PickWords_ReturnsAllAvailableWhenNotEnough()
    {
        var picked = SpellingService.PickWords(MakeWords(3), 5, null, new Random(1));

        Assert.Equal(3, picked.Count);
    }

    [Fact]
    public void PickWords_ShufflesOrder()
    {
        var words = MakeWords(30);
        var orders = Enumerable.Range(0, 5)
            .Select(seed => string.Join(",", SpellingService.PickWords(words, 10, null, new Random(seed)).Select(w => w.Id)))
            .Distinct();

        Assert.True(orders.Count() > 1);
    }

    [Fact]
    public void PickWords_WithWeights_PrefersDifficultWordsAndRarelyPicksKnownOnes()
    {
        var words = MakeWords(10);
        var difficult = words[0];
        var known = words[1];
        double Weight(SpellingWord w) => w == difficult ? 5.0 : w == known ? 0.3 : 2.0;

        var random = new Random(42);
        int difficultCount = 0, knownCount = 0;
        for (var i = 0; i < 2000; i++)
        {
            var picked = SpellingService.PickWords(words, 3, null, random, Weight);
            Assert.Equal(3, picked.Distinct().Count());
            difficultCount += picked.Contains(difficult) ? 1 : 0;
            knownCount += picked.Contains(known) ? 1 : 0;
        }

        // With no weights each word would appear in about 600 of 2000 picks (3 of 10).
        Assert.True(difficultCount > 1000, $"difficult word picked {difficultCount} times");
        Assert.True(knownCount < 200, $"known word picked {knownCount} times");
    }

    [Fact]
    public void PickWords_WithWeights_StillIncludesEveryWordWhenThereAreFewWords()
    {
        var words = MakeWords(4);

        var picked = SpellingService.PickWords(words, 5, null, new Random(1), _ => 0.3);

        Assert.Equal(4, picked.Count);
    }

    [Fact]
    public void RevealLetters_FirstMistake_ShowsOnlyLettersInTheRightPlace()
    {
        var revealed = new HashSet<int>();

        SpellingService.RevealLetters("because", "becos", 1, revealed);

        // b-e-c match; "o" is not "a", "s" is not "u".
        Assert.Equal([0, 1, 2], revealed.Order());
    }

    [Fact]
    public void RevealLetters_SecondMistake_AlwaysShowsFirstLetter()
    {
        var revealed = new HashSet<int>();

        SpellingService.RevealLetters("school", "x", 2, revealed);

        Assert.Contains(0, revealed);
    }

    [Fact]
    public void RevealLetters_ThirdMistake_ShowsEveryOtherLetter()
    {
        var revealed = new HashSet<int>();

        SpellingService.RevealLetters("friend", "x", 3, revealed);

        Assert.Equal([0, 2, 4], revealed.Order());
    }

    [Fact]
    public void RevealLetters_FourthMistake_ShowsWholeWord()
    {
        var revealed = new HashSet<int>();

        SpellingService.RevealLetters("people", "x", SpellingService.FullRevealAttempts, revealed);

        Assert.Equal(6, revealed.Count);
    }

    [Fact]
    public void BuildTiles_HidesUnrevealedLettersAndHighlightsDoubleLetters()
    {
        var revealed = new HashSet<int>();
        SpellingService.RevealAll("accommodation", revealed);

        var tiles = SpellingService.BuildTiles("accommodation", revealed);

        var highlighted = tiles.Select((t, i) => (t, i)).Where(x => x.t.Highlight).Select(x => x.i);
        Assert.Equal([1, 2, 4, 5], highlighted);

        var hidden = SpellingService.BuildTiles("little", new HashSet<int>());
        Assert.All(hidden, t => Assert.Equal("", t.Letter));
        Assert.All(hidden, t => Assert.False(t.Highlight));
    }

    private static List<SpellingWord> MakeWords(int count) =>
        Enumerable.Range(1, count)
            .Select(i => new SpellingWord { Id = i, Word = $"word{i}", Level = i % 2 + 1 })
            .ToList();
}
