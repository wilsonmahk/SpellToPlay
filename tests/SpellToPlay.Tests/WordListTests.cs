using System.Text.RegularExpressions;
using SpellToPlay.Services;

namespace SpellToPlay.Tests;

/// <summary>Checks the starter vocabulary shipped in Data/words.json.</summary>
public class WordListTests
{
    // The app project copies Data/words.json to its output, which flows into this test project's output too.
    private static readonly string WordsPath = Path.Combine(AppContext.BaseDirectory, "Data", "words.json");

    [Fact]
    public void LoadsWords()
    {
        Assert.NotEmpty(JsonWordRepository.Load(WordsPath));
    }

    [Fact]
    public void IdsAreUnique()
    {
        var words = JsonWordRepository.Load(WordsPath);

        Assert.Equal(words.Count, words.Select(w => w.Id).Distinct().Count());
    }

    [Fact]
    public void EveryWordHasAPictureOrEmoji()
    {
        Assert.All(JsonWordRepository.Load(WordsPath),
            w => Assert.False(string.IsNullOrWhiteSpace(w.Emoji) && string.IsNullOrWhiteSpace(w.ImagePath), w.Word));
    }

    [Fact]
    public void CluesHaveABlankAndNeverGiveAwayTheAnswer()
    {
        foreach (var word in JsonWordRepository.Load(WordsPath).Where(w => w.Clue is not null))
        {
            Assert.Contains("___", word.Clue);
            Assert.DoesNotMatch(new Regex($@"\b{Regex.Escape(word.Word)}\b", RegexOptions.IgnoreCase), word.Clue!);
        }
    }

    [Fact]
    public void MissingFile_GivesClearError()
    {
        Assert.Throws<FileNotFoundException>(() => JsonWordRepository.Load(Path.Combine(AppContext.BaseDirectory, "nope.json")));
    }
}
