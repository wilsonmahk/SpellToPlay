using System.Text.Json;
using SpellToPlay.Models;
using SpellToPlay.Services;

namespace SpellToPlay.Tests;

/// <summary>Uses throwaway folders so tests never touch real data.</summary>
public sealed class DefaultWordUpdaterTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "SpellToPlayTests", Guid.NewGuid().ToString("N"));
    private readonly string _defaults;
    private readonly string _saved;

    public DefaultWordUpdaterTests()
    {
        _defaults = Path.Combine(_root, "app", "Data", "words.json");
        _saved = Path.Combine(_root, "data", "words.json");
    }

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

    private static SpellingWord W(int id, string word, string? clue = null) => new() { Id = id, Word = word, Clue = clue };

    private static void Write(string path, params SpellingWord[] words) => JsonStorage.Save(path, words);

    private IReadOnlyList<string> Update() => DefaultWordUpdater.AddNewWords(_defaults, _saved);

    [Fact]
    public void AddsNewWords_AndKeepsTheParentsVersion()
    {
        Write(_defaults, W(6, "calendar"), W(9, "library"));
        Write(_saved, W(6, "calendar", "My ___"));

        Assert.Equal(["library"], Update());

        var words = JsonWordRepository.Load(_saved);
        Assert.Equal(["calendar", "library"], words.Select(w => w.Word));
        Assert.Equal("My ___", words[0].Clue);
        Assert.Empty(Update());
    }

    [Fact]
    public void DeletedWords_DoNotComeBack_ButLaterWordsAreAdded()
    {
        Write(_defaults, W(9, "library"));
        Write(_saved, W(1, "shoulder"));
        Update();
        Write(_saved, W(1, "shoulder"));
        Write(_defaults, W(9, "library"), W(10, "explain"));

        Assert.Equal(["explain"], Update());
    }

    [Fact]
    public void WordsShippedBeforeTracking_AreNotAddedAgain()
    {
        Write(_defaults, W(1, "shoulder"), W(9, "library"));
        Write(_saved, W(2, "vehicle"));

        Assert.Equal(["library"], Update());
    }

    [Fact]
    public void IdAlreadyUsedByTheParent_GetsANewId()
    {
        Write(_defaults, W(9, "library"), W(10, "explain"));
        Write(_saved, W(9, "castle"));

        Update();

        var words = JsonWordRepository.Load(_saved);
        Assert.Equal(3, words.Select(w => w.Id).Distinct().Count());
        Assert.Equal(9, words.Single(w => w.Word == "castle").Id);
    }

    [Fact]
    public void WordTheParentAlreadyAdded_IsNotDuplicated()
    {
        Write(_defaults, W(9, "library"));
        Write(_saved, W(20, "Library"));

        Assert.Empty(Update());
        Assert.Equal(20, Assert.Single(JsonWordRepository.Load(_saved)).Id);
    }

    [Fact]
    public void UnreadableSavedList_IsLeftAlone()
    {
        Write(_defaults, W(9, "library"));
        Directory.CreateDirectory(Path.GetDirectoryName(_saved)!);
        File.WriteAllText(_saved, "not json");

        Assert.Throws<JsonException>(() => { Update(); });
        Assert.Equal("not json", File.ReadAllText(_saved));
    }

    [Fact]
    public void OpeningTheApp_AddsNewWords()
    {
        Write(_defaults, W(9, "library"));
        Write(_saved, W(1, "shoulder"));
        var data = Path.GetDirectoryName(_saved)!;

        var store = DataStore.Open(data, data, Path.Combine(_root, "app"),
            new LocalDataWriter(data, Path.Combine(data, "timer.json"), Path.Combine(data, "parent.json")), seedDefaults: true);

        Assert.Equal(["shoulder", "library"], store.Words.Select(w => w.Word));
    }
}
