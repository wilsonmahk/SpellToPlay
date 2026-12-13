using SpellToPlay.Models;
using SpellToPlay.Services;

namespace SpellToPlay.Tests;

public class WordRulesTests
{
    private static readonly SpellingWord[] Existing =
    [
        new() { Id = 1, Word = "shoulder" },
        new() { Id = 2, Word = "vehicle" },
    ];

    [Theory]
    [InlineData("neighbour")]
    [InlineData("  neighbour  ")]
    [InlineData("ice cream")]
    [InlineData("don't")]
    [InlineData("well-known")]
    public void GoodWords_AreAccepted(string word) =>
        Assert.Null(WordRules.ValidateWord(word, Existing, editingId: null));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc1")]
    [InlineData("-start")]
    [InlineData("toolongtoolongtoolongtoolongtoolong")]
    public void BadWords_AreRejected(string word) =>
        Assert.NotNull(WordRules.ValidateWord(word, Existing, editingId: null));

    [Fact]
    public void DuplicateWord_IsRejected_IgnoringCase()
    {
        Assert.NotNull(WordRules.ValidateWord("Vehicle", Existing, editingId: null));
    }

    [Fact]
    public void EditingAWord_DoesNotClashWithItself()
    {
        Assert.Null(WordRules.ValidateWord("Vehicle", Existing, editingId: 2));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("I wave to my ___ next door.")]
    public void GoodClues_AreAccepted(string? clue) =>
        Assert.Null(WordRules.ValidateClue(clue, "neighbour"));

    [Theory]
    [InlineData("I wave next door.")]
    [InlineData("My neighbour is ___.")]
    public void BadClues_AreRejected(string clue) =>
        Assert.NotNull(WordRules.ValidateClue(clue, "neighbour"));
}
