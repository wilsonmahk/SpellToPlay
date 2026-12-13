using SpellToPlay.Models;
using SpellToPlay.Services;

namespace SpellToPlay.Tests;

/// <summary>Uses throwaway folders so tests never touch real data.</summary>
public sealed class DataStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "SpellToPlayTests", Guid.NewGuid().ToString("N"));
    private readonly string _appFolder;
    private readonly string _dataFolder;

    public DataStoreTests()
    {
        _appFolder = Path.Combine(_root, "app");
        _dataFolder = Path.Combine(_root, "data");
        Directory.CreateDirectory(Path.Combine(_appFolder, "Data"));
        Directory.CreateDirectory(Path.Combine(_appFolder, "Images"));
        File.WriteAllText(Path.Combine(_appFolder, "Data", "words.json"),
            """[ { "id": 1, "word": "shoulder", "level": 1, "imagePath": "Images/shoulder.png" } ]""");
        File.WriteAllText(Path.Combine(_appFolder, "Data", "settings.json"),
            """{ "challengeIntervalMinutes": 60, "questionsPerChallenge": 5, "rewardMinutes": 60 }""");
        File.WriteAllText(Path.Combine(_appFolder, "Images", "shoulder.png"), "fake");
    }

    private DataStore OpenStore() => DataStore.Open(_dataFolder, _dataFolder, _appFolder,
        new LocalDataWriter(_dataFolder, Path.Combine(_dataFolder, "timer.json"), Path.Combine(_dataFolder, "parent.json")),
        seedDefaults: true);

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

    [Fact]
    public void FirstOpen_CopiesDefaultsIntoDataFolder()
    {
        var store = OpenStore();

        Assert.True(File.Exists(Path.Combine(_dataFolder, "words.json")));
        Assert.Equal("shoulder", Assert.Single(store.Words).Word);
        Assert.Equal(60, store.Settings.ChallengeIntervalMinutes);
    }

    [Fact]
    public void SavedWordsAndSettings_SurviveReopening_AndDefaultsAreNotCopiedAgain()
    {
        var store = OpenStore();
        var changed = 0;
        store.Changed += (_, _) => changed++;

        store.SaveWords([.. store.Words, new SpellingWord { Id = 2, Word = "neighbour", Level = 2 }], pin: "");
        store.SaveSettings(new AppSettings { ChallengeIntervalMinutes = 45, QuestionsPerChallenge = 3, RewardMinutes = 20, ChallengeLevel = 2 }, pin: "");

        var reopened = OpenStore();
        Assert.Equal(2, changed);
        Assert.Equal(["shoulder", "neighbour"], reopened.Words.Select(w => w.Word));
        Assert.Equal(45, reopened.Settings.ChallengeIntervalMinutes);
        Assert.Equal(2, reopened.Settings.ChallengeLevel);
    }

    [Fact]
    public void Progress_SurvivesReopening()
    {
        var store = OpenStore();
        store.Progress.Record(store.Words[0], 2, DateTime.UtcNow);
        store.SaveProgress();

        var reopened = OpenStore();

        Assert.Equal(2, reopened.Progress.Get(1)!.IncorrectCount);
    }

    [Fact]
    public void Images_ResolveFromDataFolderFirst_ThenAppFolder()
    {
        var store = OpenStore();
        Assert.Equal(Path.Combine(_appFolder, "Images", "shoulder.png"), store.ResolveImagePath("Images/shoulder.png"));

        Directory.CreateDirectory(Path.Combine(_dataFolder, "Images"));
        File.WriteAllText(Path.Combine(_dataFolder, "Images", "shoulder.png"), "parent's own");
        Assert.Equal(Path.Combine(_dataFolder, "Images", "shoulder.png"), store.ResolveImagePath("Images/shoulder.png"));

        Assert.Null(store.ResolveImagePath("Images/missing.png"));
        Assert.Null(store.ResolveImagePath(null));
    }

    [Fact]
    public void ImportImage_CopiesPictureIntoDataFolder()
    {
        var store = OpenStore();
        var source = Path.Combine(_root, "My Photo.JPG");
        File.WriteAllText(source, "picture");

        var relative = store.ImportImage(source, "ice cream", pin: "");

        Assert.StartsWith("Images/ice-cream-", relative);
        Assert.EndsWith(".jpg", relative);
        Assert.Equal("picture", File.ReadAllText(store.ResolveImagePath(relative)!));
    }

    [Fact]
    public void ImportImage_RejectsNonPictures()
    {
        var store = OpenStore();
        var source = Path.Combine(_root, "notes.txt");
        File.WriteAllText(source, "text");

        Assert.Throws<ArgumentException>(() => store.ImportImage(source, "notes", pin: ""));
    }
}
