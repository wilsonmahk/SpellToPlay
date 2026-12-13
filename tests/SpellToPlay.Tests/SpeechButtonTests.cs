using SpellToPlay.Models;
using SpellToPlay.Services;
using SpellToPlay.ViewModels;

namespace SpellToPlay.Tests;

public class SpeechButtonTests
{
    private static ChallengeViewModel NewChallenge(Action<string, bool>? speak) =>
        new(new ChallengeSession([new SpellingWord { Id = 1, Word = "vegetable" }], hintsEnabled: true),
            _ => null, speak: speak);

    [Fact]
    public void HearIt_SaysTheCurrentWord_AtNormalSpeed()
    {
        var said = new List<(string Text, bool Slowly)>();
        var challenge = NewChallenge((text, slowly) => said.Add((text, slowly)));

        challenge.HearCommand.Execute(null);

        Assert.True(challenge.ShowSpeechButtons);
        Assert.Equal([("vegetable", false)], said);
    }

    [Fact]
    public void Slowly_SaysTheCurrentWord_Slowly()
    {
        var said = new List<(string Text, bool Slowly)>();
        var challenge = NewChallenge((text, slowly) => said.Add((text, slowly)));

        challenge.HearSlowlyCommand.Execute(null);

        Assert.Equal([("vegetable", true)], said);
    }

    [Fact]
    public void WithoutSpeech_TheButtonsAreHidden()
    {
        var challenge = NewChallenge(speak: null);

        Assert.False(challenge.ShowSpeechButtons);
        Assert.False(challenge.HearCommand.CanExecute(null));
    }

    [Fact]
    public void SpeechSettings_SurviveNormalising()
    {
        var settings = new AppSettings { EnableSpeech = false, SpeechVoice = "  Microsoft George " }.Normalised();

        Assert.False(settings.EnableSpeech);
        Assert.Equal("Microsoft George", settings.SpeechVoice);
        Assert.True(new AppSettings().EnableSpeech);
        Assert.Null(new AppSettings { SpeechVoice = " " }.Normalised().SpeechVoice);
    }
}
