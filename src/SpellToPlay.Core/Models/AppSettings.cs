namespace SpellToPlay.Models;

/// <summary>
/// App settings (settings.json). Parents change these in Parent options > Settings.
/// </summary>
public sealed class AppSettings
{
    public int ChallengeIntervalMinutes { get; init; } = 30;

    public int QuestionsPerChallenge { get; init; } = 5;

    public int RewardMinutes { get; init; } = 30;

    /// <summary>A screen break between the computer time running out and the spelling test. 0 means no break.</summary>
    public int RestMinutes { get; init; } = 30;

    public bool EnableVisualHints { get; init; } = true;

    /// <summary>Show the Hear it and Slowly buttons, which read the word aloud with a Windows voice.</summary>
    public bool EnableSpeech { get; init; } = true;

    /// <summary>The Windows voice to use, for example "Microsoft Hazel". Null picks a British English voice.</summary>
    public string? SpeechVoice { get; init; }

    /// <summary>Show the Sign it button, which fingerspells the word in BSL (British Sign Language).</summary>
    public bool EnableSigns { get; init; } = true;

    /// <summary>Mirror the sign pictures for a left-handed child.</summary>
    public bool LeftHandedSigns { get; init; }

    /// <summary>Show the small time-left label at the top of the screen, over games and other programs.</summary>
    public bool ShowMiniTimer { get; init; } = true;

    /// <summary>Which level the timed challenge uses. 0 means all levels.</summary>
    public int ChallengeLevel { get; init; }

    /// <summary>Returns a copy with any out-of-range values pulled back to something sensible.</summary>
    public AppSettings Normalised() => new()
    {
        ChallengeIntervalMinutes = Math.Clamp(ChallengeIntervalMinutes, 1, 24 * 60),
        QuestionsPerChallenge = Math.Clamp(QuestionsPerChallenge, 1, 50),
        RewardMinutes = Math.Clamp(RewardMinutes, 1, 24 * 60),
        RestMinutes = Math.Clamp(RestMinutes, 0, 24 * 60),
        EnableVisualHints = EnableVisualHints,
        ChallengeLevel = Math.Max(0, ChallengeLevel),
        EnableSpeech = EnableSpeech,
        SpeechVoice = string.IsNullOrWhiteSpace(SpeechVoice) ? null : SpeechVoice.Trim(),
        EnableSigns = EnableSigns,
        LeftHandedSigns = LeftHandedSigns,
        ShowMiniTimer = ShowMiniTimer,
    };
}
