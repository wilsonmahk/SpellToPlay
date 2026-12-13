using SpellToPlay.Models;
using SpellToPlay.Services;
using SpellToPlay.Watchdog;

namespace SpellToPlay.Tests;

/// <summary>The watchdog's protected-data rules, using a throwaway folder.</summary>
public sealed class ProtectedDataServiceTests : IDisposable
{
    private const string Pin = "2468";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "SpellToPlayTests", Guid.NewGuid().ToString("N"));
    private DateTime _now = new(2026, 12, 13, 9, 0, 0, DateTimeKind.Utc);
    private readonly ProtectedDataService _service;

    public ProtectedDataServiceTests()
    {
        Directory.CreateDirectory(_root);
        JsonStorage.Save(ProtectedPaths.ParentSecretPath(_root), PinService.Create(Pin));
        JsonStorage.Save(ProtectedPaths.SettingsPath(_root), new AppSettings { ChallengeIntervalMinutes = 60, RewardMinutes = 30 });
        _service = new ProtectedDataService(_root, () => _now);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void ParentChanges_NeedTheRightPin()
    {
        var settings = new AppSettings { ChallengeIntervalMinutes = 45 };

        Assert.False(_service.SaveSettings("0000", settings).Ok);
        Assert.False(_service.SaveSettings(null, settings).Ok);
        Assert.Equal(60, JsonStorage.LoadOrDefault<AppSettings>(ProtectedPaths.SettingsPath(_root)).ChallengeIntervalMinutes);

        Assert.True(_service.SaveSettings(Pin, settings).Ok);
        Assert.Equal(45, JsonStorage.LoadOrDefault<AppSettings>(ProtectedPaths.SettingsPath(_root)).ChallengeIntervalMinutes);
    }

    [Fact]
    public void FiveWrongPins_PauseEvenTheRightPinForAMinute()
    {
        for (var i = 0; i < 5; i++)
        {
            _service.CheckPin("0000", out _);
        }

        Assert.False(_service.CheckPin(Pin, out var error));
        Assert.Contains("wait", error);

        _now = _now.AddMinutes(1).AddSeconds(1);
        Assert.True(_service.CheckPin(Pin, out _));
    }

    [Fact]
    public void SaveTimer_NeverAllowsMoreTimeThanTheSettings()
    {
        var response = _service.SaveTimer("Sam", new TimerState { RemainingSeconds = 99_999 });

        Assert.True(response.Ok);
        var saved = JsonStorage.LoadOrDefault<TimerState>(ProtectedPaths.TimerPathFor(_root, "Sam"));
        Assert.Equal(60 * 60, saved.RemainingSeconds);
    }

    [Fact]
    public void SaveTimer_NeverAllowsALongerRestThanTheSettings()
    {
        _service.SaveTimer("Sam", new TimerState { RemainingSeconds = 0, RestEndsUtc = _now.AddDays(1) });

        var saved = JsonStorage.LoadOrDefault<TimerState>(ProtectedPaths.TimerPathFor(_root, "Sam"));
        Assert.Equal(_now.AddMinutes(new AppSettings().RestMinutes), saved.RestEndsUtc);
    }

    [Fact]
    public void SaveWords_RejectsBrokenLists()
    {
        Assert.False(_service.SaveWords(Pin, [new SpellingWord { Id = 1, Word = " " }]).Ok);
        Assert.False(_service.SaveWords(Pin, [new SpellingWord { Id = 1, Word = "a" }, new SpellingWord { Id = 1, Word = "b" }]).Ok);
        Assert.True(_service.SaveWords(Pin, [new SpellingWord { Id = 1, Word = "garden" }]).Ok);
    }

    [Fact]
    public void SetPin_ReplacesThePin()
    {
        Assert.True(_service.SetPin(Pin, PinService.Create("1357")).Ok);

        Assert.False(_service.CheckPin(Pin, out _));
        Assert.True(_service.CheckPin("1357", out _));
    }

    [Fact]
    public void ImportImage_CopiesIntoProtectedFolder()
    {
        var source = Path.Combine(_root, "photo.png");
        File.WriteAllText(source, "picture");

        var response = _service.ImportImage(Pin, new ImageImportRequest { SourcePath = source, Word = "garden" });

        Assert.True(response.Ok);
        Assert.True(File.Exists(Path.Combine(_root, response.Result!)));
    }

    [Fact]
    public void SetPinCommand_SavesAHashFromStandardInput()
    {
        var root = Path.Combine(_root, "fresh");
        var output = new StringWriter();

        var exitCode = SetPinCommand.Run(root, new StringReader("9753\n"), output);

        Assert.Equal(0, exitCode);
        var secret = PinService.Load(ProtectedPaths.ParentSecretPath(root))!;
        Assert.True(PinService.Verify("9753", secret));
        Assert.DoesNotContain("9753", File.ReadAllText(ProtectedPaths.ParentSecretPath(root)));
    }

    [Fact]
    public void SetPinCommand_RejectsBadPins()
    {
        Assert.Equal(1, SetPinCommand.Run(Path.Combine(_root, "x"), new StringReader("12\n"), new StringWriter()));
    }

    [Fact]
    public void PauseState_EndsWhenTheSessionOrUserChanges()
    {
        var pause = new PauseState();
        pause.Pause(2, "Sam");
        Assert.True(pause.IsPaused(2, "sam"));

        pause.KeepOnly(new Dictionary<uint, string> { [2] = "Sam" });
        Assert.True(pause.IsPaused(2, "Sam"));

        pause.KeepOnly(new Dictionary<uint, string> { [3] = "Sam" }); // signed out and back in
        Assert.False(pause.IsPaused(3, "Sam"));
        Assert.False(pause.IsPaused(2, "Sam"));

        pause.Pause(4, "Sam");
        pause.KeepOnly(new Dictionary<uint, string> { [4] = "Parent" }); // someone else in that session
        Assert.False(pause.IsPaused(4, "Sam"));
    }
}
