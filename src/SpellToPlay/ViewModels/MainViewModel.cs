using System.IO;
using System.Security;
using System.Windows.Input;
using System.Windows.Threading;
using SpellToPlay.Models;
using SpellToPlay.Services;

namespace SpellToPlay.ViewModels;

public sealed record LevelOption(string Name, int? Level);

/// <summary>
/// Runs the countdown, opens challenges, records progress and backs the parent overview.
/// </summary>
public sealed class MainViewModel : ViewModelBase
{
    private const int SaveEveryTicks = 15;

    private readonly TimerService _timer;
    private readonly IDataWriter _writer;
    private readonly Random _random = new();
    private SpeechService? _speech;
    private DispatcherTimer? _ticker;
    private int _ticksSinceSave;
    private bool _challengeOpen;
    private bool _restOpen;
    private bool _shuttingDown;
    private IReadOnlyList<LevelOption> _levels = [];
    private LevelOption? _selectedLevel;

    /// <param name="isProtected">True when installed with the watchdog service.</param>
    public MainViewModel(DataStore store, TimerService timer, ParentSecret parentSecret, IDataWriter writer, bool isProtected)
    {
        Store = store;
        _timer = timer;
        _writer = writer;
        ParentSecret = parentSecret;
        IsProtected = isProtected;
        BuildLevels();

        PractiseCommand = new RelayCommand(
            () => OpenChallenge(locked: false),
            () => Store.Words.Count > 0 && !_challengeOpen && _timer.Phase == TimerPhase.Using);
        ParentCommand = new RelayCommand(() => ParentAccessRequested?.Invoke(this, EventArgs.Empty));

        Store.Changed += (_, _) =>
        {
            _timer.UpdateSettings(Store.Settings);
            ResetSpeech();
            BuildLevels();
            Save();
            RefreshAll();
        };
    }

    /// <summary>Raised when a challenge window should be shown.</summary>
    public event EventHandler<ChallengeViewModel>? ChallengeRequested;

    /// <summary>Raised when the rest screen should be shown. It closes itself when <see cref="IsResting"/> becomes false.</summary>
    public event EventHandler? RestRequested;

    /// <summary>Raised when the parent button is pressed; the view asks for the PIN.</summary>
    public event EventHandler? ParentAccessRequested;

    public DataStore Store { get; }

    public ParentSecret ParentSecret { get; private set; }

    public bool IsProtected { get; }

    /// <summary>When installed, the watchdog starts the app, so the per-user start-up option is not needed.</summary>
    public bool ShowStartWithWindows => !IsProtected;

    public string ProtectionText => IsProtected
        ? "Installed: the Spell to Play watchdog service starts the app at sign-in and restarts it if it is closed. " +
          "Words, settings, the timer and the PIN are kept where only an administrator or the watchdog can change them."
        : "Not installed: running without the watchdog service. Use the installer to protect the app on your child's computer.";

    public string ExitQuestion => IsProtected
        ? "Close Spell to Play until this user next signs in? The watchdog will start it again at the next sign-in."
        : "Close Spell to Play? The timer stops until the app is started again.";

    public IReadOnlyList<LevelOption> Levels => _levels;

    public LevelOption? SelectedLevel
    {
        get => _selectedLevel;
        set => SetField(ref _selectedLevel, value);
    }

    public bool IsResting => _timer.Phase == TimerPhase.Resting;

    public string RestRemainingText => TimerService.Format(_timer.RestRemaining);

    public string RemainingText => _timer.Phase switch
    {
        TimerPhase.ChallengeDue => "Spelling time!",
        TimerPhase.Resting => $"Rest {TimerService.Format(_timer.RestRemaining)}",
        _ => TimerService.Format(_timer.Remaining),
    };

    /// <summary>Only while computer time is counting down: never over the rest screen or a spelling challenge.</summary>
    public bool ShowMiniTimer =>
        Store.Settings.ShowMiniTimer && _timer.Phase == TimerPhase.Using && !_challengeOpen && !_shuttingDown;

    public string MiniTimerText => MiniTimer.TextFor(_timer.Remaining);

    public MiniTimerLevel MiniTimerLevel => MiniTimer.LevelFor(_timer.Remaining);

    public string StatusText => _timer.Phase switch
    {
        TimerPhase.ChallengeDue => "Finish the spelling challenge to earn more time.",
        TimerPhase.Resting => "Rest time. The spelling challenge starts when the rest is over.",
        _ => Store.Settings.RestMinutes > 0
            ? "Computer time left before a rest and the next spelling challenge"
            : "Computer time left before the next spelling challenge",
    };

    public string Summary => Store.Words.Count == 0
        ? "There are no words yet. A parent can add some in Parent options."
        : (Store.Settings.RestMinutes > 0 ? $"When computer time runs out, there is a {Store.Settings.RestMinutes}-minute rest. " : "") +
          $"Then a challenge of {Math.Min(Store.Settings.QuestionsPerChallenge, Store.Words.Count)} words " +
          $"earns {Store.Settings.RewardMinutes} more minutes.";

    public string AddTimeText => $"Give {Store.Settings.RewardMinutes} more minutes now" + (IsResting ? " (skip the rest and spelling)" : "");

    public string TriggerNowText => IsResting ? "End the rest and start the spelling now" : "Start a spelling challenge now";

    public string UnexpectedExitText
    {
        get
        {
            var state = _timer.State;
            if (state.UnexpectedExitCount == 0)
            {
                return "Spell to Play has not been closed unexpectedly.";
            }

            var times = state.UnexpectedExitCount == 1 ? "once" : $"{state.UnexpectedExitCount} times";
            var last = state.LastUnexpectedExitUtc?.ToLocalTime().ToString("d MMM yyyy 'at' HH:mm") ?? "unknown";
            return $"Spell to Play was closed without the PIN (or the computer lost power) {times}. Last time: {last}.";
        }
    }

    public bool StartWithWindows
    {
        get => StartupService.IsEnabled();
        set
        {
            try
            {
                StartupService.SetEnabled(value);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
            {
                // Leave the setting as it was; the checkbox re-reads the real value below.
            }

            OnPropertyChanged();
        }
    }

    public ICommand PractiseCommand { get; }
    public ICommand ParentCommand { get; }

    /// <summary>Starts the once-a-second countdown. A challenge that was due before a restart reopens on the first tick.</summary>
    public void Start()
    {
        _ticker = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _ticker.Tick += (_, _) => OnTick();
        _ticker.Start();
    }

    /// <exception cref="IOException">The new PIN could not be saved; the old PIN still works.</exception>
    public void ChangePin(string currentPin, ParentSecret newSecret)
    {
        _writer.SetPin(currentPin, newSecret);
        ParentSecret = newSecret;
    }

    /// <exception cref="IOException">The watchdog could not be told; it will restart the app.</exception>
    public void PauseWatchdog(string pin) => _writer.PauseWatchdog(pin);

    public void AddRewardTime()
    {
        _timer.AddMinutes(Store.Settings.RewardMinutes);
        Save();
        RefreshAll();
    }

    public void TriggerChallengeNow()
    {
        _timer.MakeDueNow();
        Save();
        RefreshAll();
    }

    /// <summary>Windows is shutting down or the parent is exiting: stop opening windows and save.</summary>
    public void PrepareForExit()
    {
        _shuttingDown = true;
        Save();
    }

    /// <summary>Clean exit: mark the app as closed properly so it is not counted as unexpected.</summary>
    public void SaveOnExit()
    {
        _shuttingDown = true;
        _ticker?.Stop();
        _timer.State.IsRunning = false;
        Save(waitForCompletion: true);
    }

    public void Save(bool waitForCompletion = false)
    {
        _ticksSinceSave = 0;
        _timer.State.LastSavedUtc = DateTime.UtcNow;
        try
        {
            _writer.SaveTimer(_timer.State, waitForCompletion);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Try again on the next save; never crash the timer over a busy file.
        }
    }

    private void BuildLevels()
    {
        var keep = _selectedLevel?.Level;
        _levels =
        [
            new LevelOption($"All levels ({Store.Words.Count} words)", null),
            .. Store.Words
                .GroupBy(w => w.Level)
                .OrderBy(g => g.Key)
                .Select(g => new LevelOption($"Level {g.Key} ({g.Count()} words)", g.Key)),
        ];
        _selectedLevel = _levels.FirstOrDefault(l => l.Level == keep) ?? _levels[0];
    }

    private void OnTick()
    {
        if (_shuttingDown)
        {
            return;
        }

        var phaseChanged = _timer.Tick();
        if (phaseChanged || ++_ticksSinceSave >= SaveEveryTicks)
        {
            Save();
        }

        if (phaseChanged)
        {
            RefreshAll(); // the rest screen closes itself when IsResting becomes false
            CommandManager.InvalidateRequerySuggested();
        }

        if (_timer.Phase == TimerPhase.Resting && !_restOpen)
        {
            _restOpen = true;
            RestRequested?.Invoke(this, EventArgs.Empty);
        }

        if (_timer.IsChallengeDue && !_challengeOpen)
        {
            OpenChallenge(locked: true);
        }

        OnPropertyChanged(nameof(RemainingText));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(RestRemainingText));
        OnPropertyChanged(nameof(MiniTimerText));
        OnPropertyChanged(nameof(MiniTimerLevel));
        OnPropertyChanged(nameof(ShowMiniTimer));
    }

    /// <summary>Created when first needed, and again if the parent changes the voice.</summary>
    private Action<string, bool>? SpeakOrNull()
    {
        if (!Store.Settings.EnableSpeech)
        {
            return null;
        }

        _speech ??= new SpeechService(Store.Settings.SpeechVoice);
        var speech = _speech;
        return speech.IsAvailable ? (text, slowly) => _ = speech.SpeakAsync(text, slowly) : null;
    }

    private void ResetSpeech()
    {
        _speech?.Dispose();
        _speech = null;
    }

    /// <summary>The rest screen has closed.</summary>
    public void NotifyRestClosed() => _restOpen = false;

    private IReadOnlyList<SpellingWord> PickWords(int? level) =>
        SpellingService.PickWords(Store.Words, Store.Settings.QuestionsPerChallenge, level, _random, Store.Progress.WeightFor);

    private void OpenChallenge(bool locked)
    {
        // The timed challenge uses the parent's chosen level; practice uses the child's choice.
        int? level = locked
            ? (Store.Settings.ChallengeLevel > 0 ? Store.Settings.ChallengeLevel : null)
            : SelectedLevel?.Level;

        var picked = PickWords(level);
        if (picked.Count == 0)
        {
            picked = PickWords(null);
        }

        if (picked.Count == 0)
        {
            // No words at all: never lock the child out over an empty word list.
            if (locked)
            {
                _timer.GrantReward();
                Save();
            }

            return;
        }

        _challengeOpen = true;
        OnPropertyChanged(nameof(ShowMiniTimer));
        var challenge = new ChallengeViewModel(
            new ChallengeSession(picked, Store.Settings.EnableVisualHints),
            Store.ResolveImagePath,
            isLocked: locked,
            rewardMinutes: locked ? Store.Settings.RewardMinutes : null,
            onFinished: outcome => OnChallengeFinished(locked, outcome),
            onWordSpelled: RecordProgress,
            speak: SpeakOrNull(),
            signPath: Store.Settings.EnableSigns ? SignLibrary.Default.PathFor : null,
            mirrorSigns: Store.Settings.LeftHandedSigns);

        ChallengeRequested?.Invoke(this, challenge);
        CommandManager.InvalidateRequerySuggested();
    }

    private void RecordProgress(SpellingWord word, int wrongTries, bool helped)
    {
        Store.Progress.Record(word, wrongTries, DateTime.UtcNow, helped);
        try
        {
            Store.SaveProgress();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Saved again with the next word.
        }
    }

    private void OnChallengeFinished(bool locked, ChallengeOutcome outcome)
    {
        _challengeOpen = false;
        if (locked && outcome is ChallengeOutcome.Completed or ChallengeOutcome.ParentUnlocked)
        {
            _timer.GrantReward();
            Save();
        }

        RefreshAll();
        CommandManager.InvalidateRequerySuggested();
    }
}
