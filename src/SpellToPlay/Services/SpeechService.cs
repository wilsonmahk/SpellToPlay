using System.Runtime.InteropServices;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Media.SpeechSynthesis;

namespace SpellToPlay.Services;

/// <summary>
/// Reads words aloud with the voices built into Windows (for example Hazel, George or Susan).
/// Works offline. If Windows has no voices, speech is simply unavailable and the buttons are hidden.
/// </summary>
public sealed class SpeechService : IDisposable
{
    /// <summary>Speaking rate for the Slowly button (1.0 is normal speed).</summary>
    public const double SlowRate = 0.55;

    private readonly SpeechSynthesizer? _synthesizer;
    private readonly MediaPlayer? _player;
    private int _latestRequest;

    /// <param name="voiceName">A voice's display name, such as "Microsoft Hazel". Null or unknown picks a British English voice.</param>
    public SpeechService(string? voiceName)
    {
        try
        {
            var voices = SpeechSynthesizer.AllVoices;
            if (voices.Count == 0)
            {
                return;
            }

            _synthesizer = new SpeechSynthesizer();
            var chosen = voices.FirstOrDefault(v => string.Equals(v.DisplayName, voiceName, StringComparison.OrdinalIgnoreCase))
                ?? (IsBritish(SpeechSynthesizer.DefaultVoice) ? SpeechSynthesizer.DefaultVoice : null)
                ?? voices.FirstOrDefault(IsBritish)
                ?? SpeechSynthesizer.DefaultVoice;
            _synthesizer.Voice = chosen;
            VoiceName = chosen.DisplayName;
            _player = new MediaPlayer();
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or UnauthorizedAccessException)
        {
            _synthesizer = null;
        }
    }

    public bool IsAvailable => _synthesizer is not null && _player is not null;

    /// <summary>The voice actually used, or null when speech is unavailable.</summary>
    public string? VoiceName { get; }

    /// <summary>The Windows voices on this computer, British English first.</summary>
    public static IReadOnlyList<string> InstalledVoiceNames()
    {
        try
        {
            return SpeechSynthesizer.AllVoices
                .OrderBy(v => IsBritish(v) ? 0 : v.Language.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? 1 : 2)
                .ThenBy(v => v.DisplayName)
                .Select(v => v.DisplayName)
                .Distinct()
                .ToList();
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>Says the text. A new request replaces one that is still playing.</summary>
    public async Task SpeakAsync(string text, bool slowly)
    {
        if (_synthesizer is null || _player is null || string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var request = ++_latestRequest;
        try
        {
            _synthesizer.Options.SpeakingRate = slowly ? SlowRate : 1.0;
            var stream = await _synthesizer.SynthesizeTextToStreamAsync(text);
            if (request != _latestRequest)
            {
                stream.Dispose(); // a newer request arrived while this one was being prepared
                return;
            }

            _player.Source = MediaSource.CreateFromStream(stream, stream.ContentType);
            _player.Play();
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or UnauthorizedAccessException or ArgumentException)
        {
            // No sound this time; spelling carries on as normal.
        }
    }

    public void Dispose()
    {
        _player?.Dispose();
        _synthesizer?.Dispose();
    }

    private static bool IsBritish(VoiceInformation? voice) =>
        voice is not null && voice.Language.Equals("en-GB", StringComparison.OrdinalIgnoreCase);
}
