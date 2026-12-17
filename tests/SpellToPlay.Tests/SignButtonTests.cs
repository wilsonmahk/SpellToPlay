using System.IO;
using SpellToPlay.Models;
using SpellToPlay.Services;
using SpellToPlay.ViewModels;

namespace SpellToPlay.Tests;

/// <summary>The Sign it button, using a throwaway folder of real (tiny) PNG pictures.</summary>
public sealed class SignButtonTests : IDisposable
{
    // A valid 1 x 1 PNG, so the pictures really load.
    private static readonly byte[] TinyPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=");

    private static readonly SpellingWord Decide = new() { Id = 7, Word = "decide" };
    private static readonly SpellingWord Shoulder = new() { Id = 1, Word = "shoulder" };

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "SpellToPlayTests", Guid.NewGuid().ToString("N"));
    private readonly SignLibrary _signs;

    public SignButtonTests()
    {
        Directory.CreateDirectory(_folder);
        _signs = new SignLibrary(_folder);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private void AddSigns(string letters, string extension = ".png")
    {
        foreach (var c in letters)
        {
            File.WriteAllBytes(Path.Combine(_folder, c + extension), TinyPng);
        }
    }

    private ChallengeViewModel NewChallenge(Action<SpellingWord, int, bool>? onWordSpelled = null, params SpellingWord[] words) =>
        new(new ChallengeSession(words.Length > 0 ? words : [Decide], hintsEnabled: true),
            _ => null, onWordSpelled: onWordSpelled, signPath: _signs.PathFor);

    [Fact]
    public void WithSignsTurnedOff_TheButtonIsHidden()
    {
        AddSigns("abcdefghijklmnopqrstuvwxyz");
        var challenge = new ChallengeViewModel(
            new ChallengeSession([Decide], hintsEnabled: true), _ => null, signPath: null);

        Assert.False(challenge.ShowSignButton);
        Assert.False(challenge.SignCommand.CanExecute(null));
    }

    [Fact]
    public void ALetterWithoutAPicture_HidesTheButton_ForThatWord()
    {
        AddSigns("dec"); // no "i"
        var challenge = NewChallenge();

        Assert.False(challenge.ShowSignButton);
        challenge.SignCommand.Execute(null);
        Assert.False(challenge.IsSigning);
    }

    [Fact]
    public void SignIt_ShowsTheWholeWord_InOrder()
    {
        AddSigns("deci");
        var challenge = NewChallenge();

        Assert.True(challenge.ShowSignButton);
        challenge.SignCommand.Execute(null);

        Assert.True(challenge.IsSigning);
        Assert.Equal(6, challenge.SignPictures.Count); // d e c i d e
    }

    [Fact]
    public void Close_HidesTheSigns()
    {
        AddSigns("deci");
        var challenge = NewChallenge();
        challenge.SignCommand.Execute(null);

        challenge.CloseSignsCommand.Execute(null);

        Assert.False(challenge.IsSigning);
        Assert.Empty(challenge.SignPictures);
    }

    [Fact]
    public void LookingAtTheSigns_IsRecordedAsHelped_ForThatWordOnly()
    {
        AddSigns("abcdefghijklmnopqrstuvwxyz");
        var spelled = new List<(string Word, int WrongTries, bool Helped)>();
        var challenge = NewChallenge((w, wrong, helped) => spelled.Add((w.Word, wrong, helped)), Decide, Shoulder);

        challenge.SignCommand.Execute(null);
        challenge.Answer = "decide";
        challenge.ContinueCommand.Execute(null); // Check
        challenge.ContinueCommand.Execute(null); // Next
        Assert.False(challenge.IsSigning);

        challenge.Answer = "shoulder";
        challenge.ContinueCommand.Execute(null);

        Assert.Equal([("decide", 0, true), ("shoulder", 0, false)], spelled);
    }

    [Fact]
    public void HelpedWords_AreNotRightFirstTime()
    {
        var progress = new ProgressService([]);

        progress.Record(Decide, wrongTries: 0, DateTime.UtcNow, helped: true);

        var entry = progress.Get(Decide.Id);
        Assert.NotNull(entry);
        Assert.Equal(1, entry.TimesPractised);
        Assert.Equal(0, entry.FirstTryCorrect);
        Assert.Equal(0, entry.IncorrectCount);
        Assert.False(entry.LastCorrectFirstTry);
    }

    [Fact]
    public void SignLibrary_FindsLettersOnly_AnyCase_AndAcceptsJpg()
    {
        AddSigns("a");
        AddSigns("b", ".jpg");

        Assert.Equal(Path.Combine(_folder, "a.png"), _signs.PathFor('A'));
        Assert.Equal(Path.Combine(_folder, "b.jpg"), _signs.PathFor('b'));
        Assert.Null(_signs.PathFor('c'));
        Assert.Null(_signs.PathFor('-'));
        Assert.Equal(['a', 'b'], _signs.AvailableLetters());
        Assert.Equal(24, _signs.MissingLetters().Count);
    }

    [Fact]
    public void SignLibrary_UsesThisComputersPicture_BeforeTheBuiltInOne()
    {
        var builtIn = Path.Combine(_folder, "built-in");
        var local = Path.Combine(_folder, "local");
        Directory.CreateDirectory(builtIn);
        Directory.CreateDirectory(local);
        File.WriteAllBytes(Path.Combine(builtIn, "a.png"), TinyPng);
        File.WriteAllBytes(Path.Combine(builtIn, "b.png"), TinyPng);
        File.WriteAllBytes(Path.Combine(local, "a.jpg"), TinyPng);
        var signs = new SignLibrary(local, builtIn);

        Assert.Equal(Path.Combine(local, "a.jpg"), signs.PathFor('a'));
        Assert.Equal(Path.Combine(builtIn, "b.png"), signs.PathFor('b'));
        Assert.Equal(local, signs.Folder);
    }

    [Fact]
    public void TheAppComesWithAPictureForEveryLetter()
    {
        var builtIn = new SignLibrary(Path.Combine(AppContext.BaseDirectory, "Signs"));

        Assert.Empty(builtIn.MissingLetters());
    }

    [Fact]
    public void SignLibrary_WithNoFolder_HasNoLetters()
    {
        var missing = new SignLibrary(Path.Combine(_folder, "not-there"));

        Assert.Null(missing.PathFor('a'));
        Assert.Equal(26, missing.MissingLetters().Count);
    }

    [Fact]
    public void SignSettings_DefaultOn_AndSurviveNormalising()
    {
        Assert.True(new AppSettings().EnableSigns);

        var settings = new AppSettings { EnableSigns = false, LeftHandedSigns = true }.Normalised();

        Assert.False(settings.EnableSigns);
        Assert.True(settings.LeftHandedSigns);
    }
}
