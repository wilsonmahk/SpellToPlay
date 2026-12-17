using System.Windows.Input;
using System.Windows.Media;
using SpellToPlay.Models;
using SpellToPlay.Services;

namespace SpellToPlay.ViewModels;

public enum FeedbackKind
{
    None,
    Correct,
    TryAgain,
    Info,
}

public sealed record ProgressDot(bool Done);


public enum ChallengeOutcome
{
    /// <summary>Practice stopped early (only possible when not locked).</summary>
    Stopped,
    Completed,
    ParentUnlocked,
}

public sealed class ChallengeViewModel : ViewModelBase
{
    private static readonly string[] Praise =
        ["Brilliant!", "Well done!", "Super spelling!", "Fantastic!", "Amazing!", "Great job!"];

    private readonly ChallengeSession _session;
    private readonly Func<string?, string?> _resolveImagePath;
    private readonly int? _rewardMinutes;
    private readonly Action<ChallengeOutcome>? _onFinished;
    private readonly Action<SpellingWord, int, bool>? _onWordSpelled;
    private readonly Action<string, bool>? _speak;
    private readonly Func<char, string?>? _signPath;
    private bool _usedSigns;
    private ChallengeOutcome? _outcome;
    private bool _finishedReported;
    private string _answer = "";
    private string _feedbackText = "";
    private FeedbackKind _feedbackKind;

    /// <param name="isLocked">Locked challenges cannot be stopped: only completing them or the parent PIN closes them.</param>
    /// <param name="rewardMinutes">Shown on the celebration screen when completing earns time.</param>
    /// <param name="resolveImagePath">Turns a word's image path into a full file path, or null if missing.</param>
    /// <param name="onFinished">Called once, after the window has closed.</param>
    /// <param name="onWordSpelled">
    /// Called each time a word is spelled correctly, with the number of wrong tries and whether the signs were watched.
    /// </param>
    /// <param name="speak">Reads a word aloud (word, slowly). Null hides the Hear it and Slowly buttons.</param>
    /// <param name="signPath">
    /// Finds the parent's BSL fingerspelling picture for a letter, or null. Null hides the Sign it button.
    /// </param>
    /// <param name="mirrorSigns">Flip the sign pictures for a left-handed child.</param>
    public ChallengeViewModel(
        ChallengeSession session,
        Func<string?, string?> resolveImagePath,
        bool isLocked = false,
        int? rewardMinutes = null,
        Action<ChallengeOutcome>? onFinished = null,
        Action<SpellingWord, int, bool>? onWordSpelled = null,
        Action<string, bool>? speak = null,
        Func<char, string?>? signPath = null,
        bool mirrorSigns = false)
    {
        _signPath = signPath;
        MirrorSigns = mirrorSigns;
        _speak = speak;
        _session = session;
        _resolveImagePath = resolveImagePath;
        _rewardMinutes = rewardMinutes;
        _onFinished = onFinished;
        _onWordSpelled = onWordSpelled;
        IsLocked = isLocked;
        ContinueCommand = new RelayCommand(Continue, () => !_session.IsComplete);
        FinishCommand = new RelayCommand(() => RequestClose(ChallengeOutcome.Completed), () => _session.IsComplete);
        StopCommand = new RelayCommand(() => RequestClose(ChallengeOutcome.Stopped), () => !IsLocked);
        ParentCommand = new RelayCommand(() => ParentUnlockRequested?.Invoke(this, EventArgs.Empty), () => IsLocked);
        HearCommand = new RelayCommand(() => Speak(slowly: false), () => _speak is not null && !_session.IsComplete);
        HearSlowlyCommand = new RelayCommand(() => Speak(slowly: true), () => _speak is not null && !_session.IsComplete);
        SignCommand = new RelayCommand(OpenSigns, () => ShowSignButton);
        CloseSignsCommand = new RelayCommand(CloseSigns, () => IsSigning);
        LoadPicture();
    }

    public event EventHandler? CloseRequested;

    /// <summary>Raised after a wrong answer so the view can select the text for an easy retry.</summary>
    public event EventHandler? AnswerRejected;

    /// <summary>Raised when the parent button is pressed; the view asks for the PIN.</summary>
    public event EventHandler? ParentUnlockRequested;

    public ICommand ContinueCommand { get; }
    public ICommand FinishCommand { get; }
    public ICommand StopCommand { get; }
    public ICommand ParentCommand { get; }
    public ICommand HearCommand { get; }
    public ICommand HearSlowlyCommand { get; }

    public bool ShowSpeechButtons => _speak is not null;

    // ----- BSL fingerspelling -----

    public ICommand SignCommand { get; }
    public ICommand CloseSignsCommand { get; }

    /// <summary>Only offered when every letter of the current word has a sign picture.</summary>
    public bool ShowSignButton => _signPath is not null && !_session.IsComplete && SignLettersOf(_session.CurrentWord.Word)
        is { Length: > 0 } letters && letters.All(c => _signPath(c) is not null);

    /// <summary>The whole word's signs are showing in a row over the picture.</summary>
    public bool IsSigning { get; private set; }

    /// <summary>Flip the pictures for a left-handed child.</summary>
    public bool MirrorSigns { get; }

    public IReadOnlyList<ImageSource> SignPictures { get; private set; } = [];

    // Letters only: spaces, hyphens and apostrophes have no fingerspelling.
    private static string SignLettersOf(string word) =>
        new(word.Trim().Where(char.IsLetter).Select(char.ToLowerInvariant).ToArray());

    private void OpenSigns()
    {
        if (!ShowSignButton)
        {
            return;
        }

        var pictures = SignLettersOf(_session.CurrentWord.Word)
            .Select(c => ImageLoader.TryLoad(_signPath!(c)))
            .ToList();
        if (pictures.Any(p => p is null))
        {
            return; // a picture could not be read; never show half a word
        }

        if (!_session.IsCurrentAnswered)
        {
            _usedSigns = true;
        }

        SignPictures = pictures!;
        IsSigning = true;
        RefreshSigns();
    }

    private void CloseSigns()
    {
        IsSigning = false;
        SignPictures = [];
        RefreshSigns();
    }

    private void RefreshSigns()
    {
        OnPropertyChanged(nameof(IsSigning));
        OnPropertyChanged(nameof(SignPictures));
        CommandManager.InvalidateRequerySuggested();
    }

    public bool IsLocked { get; }
    public bool ShowStopButton => !IsLocked;

    /// <summary>A locked challenge may only close once it is completed or a parent has unlocked it.</summary>
    public bool CanClose => !IsLocked || _outcome is not null;

    public string RewardText => _rewardMinutes is int minutes ? $"You earned {minutes} more minutes!" : "";
    public bool HasRewardText => _rewardMinutes is not null;

    private void Speak(bool slowly)
    {
        if (!_session.IsComplete)
        {
            _speak?.Invoke(_session.CurrentWord.Word, slowly);
        }
    }

    /// <summary>Called by the view after the parent PIN was entered correctly.</summary>
    public void UnlockByParent() => RequestClose(ChallengeOutcome.ParentUnlocked);

    /// <summary>Called by the view once the window has closed.</summary>
    public void NotifyClosed()
    {
        if (_finishedReported)
        {
            return;
        }

        _finishedReported = true;
        _onFinished?.Invoke(_outcome ?? ChallengeOutcome.Stopped);
    }

    public string Answer
    {
        get => _answer;
        set
        {
            if (SetField(ref _answer, value))
            {
                OnPropertyChanged(nameof(LetterCountText));
                OnPropertyChanged(nameof(HasAllLetters));
            }
        }
    }

    private int WordLength => _session.CurrentWord.Word.Length;

    /// <summary>The letter count is a hint, so it follows the visual hints setting.</summary>
    public bool ShowLetterCount => _session.HintsEnabled;

    public string LetterCountText => $"{_answer.Trim().Length} of {WordLength} letters";

    public bool HasAllLetters => _answer.Trim().Length == WordLength;

    /// <summary>With hints on, the box will not accept more letters than the word has.</summary>
    public int MaxAnswerLength => _session.HintsEnabled ? WordLength : 40;

    public string FeedbackText => _feedbackText;
    public FeedbackKind FeedbackKind => _feedbackKind;

    public string ProgressText =>
        $"Word {Math.Min(_session.CurrentIndex + 1, _session.Words.Count)} of {_session.Words.Count}";

    public IReadOnlyList<ProgressDot> ProgressDots =>
        Enumerable.Range(0, _session.Words.Count).Select(i => new ProgressDot(i < _session.CorrectCount)).ToList();

    public ImageSource? Picture { get; private set; }
    public bool HasImage => Picture is not null;
    public bool ShowEmoji => !HasImage;
    public string Emoji => string.IsNullOrWhiteSpace(_session.CurrentWord.Emoji) ? "❓" : _session.CurrentWord.Emoji;

    public string Clue => _session.CurrentWord.Clue ?? "";
    public bool HasClue => !string.IsNullOrWhiteSpace(Clue);

    public IReadOnlyList<LetterTile> Tiles => _session.Tiles;
    public bool ShowTiles => _session.ShowTiles;
    public bool ShowPatternLegend => ShowTiles && Tiles.Any(t => t.Highlight);

    public bool IsAnswerLocked => _session.IsCurrentAnswered;
    public string PrimaryButtonText => _session.IsCurrentAnswered ? "Next ➜" : "Check ✓";

    public bool IsComplete => _session.IsComplete;
    public bool IsInProgress => !_session.IsComplete;
    public string CompletionText => _session.Words.Count == 1
        ? "You spelled 1 word correctly."
        : $"You spelled {_session.Words.Count} words correctly.";

    private void Continue()
    {
        if (_session.IsCurrentAnswered)
        {
            _session.MoveNext();
            _usedSigns = false;
            if (IsSigning)
            {
                CloseSigns();
            }

            Answer = "";
            SetFeedback(FeedbackKind.None, "");
            LoadPicture();
            RefreshAll();
            return;
        }

        switch (_session.Submit(Answer))
        {
            case AnswerResult.Blank:
                SetFeedback(FeedbackKind.Info, "Type the word in the box, then press Check.");
                break;
            case AnswerResult.Correct:
            case AnswerResult.Completed:
                _onWordSpelled?.Invoke(_session.CurrentWord, _session.FailedAttempts, _usedSigns);
                SetFeedback(FeedbackKind.Correct, $"{Praise[(_session.CorrectCount - 1) % Praise.Length]} That's right!");
                break;
            case AnswerResult.Incorrect:
                SetFeedback(FeedbackKind.TryAgain, TryAgainMessage());
                AnswerRejected?.Invoke(this, EventArgs.Empty);
                break;
        }

        RefreshAll();
    }

    private string TryAgainMessage()
    {
        if (_session.FailedAttempts >= SpellingService.FullRevealAttempts)
        {
            return "Here is the word. Copy it carefully into the box.";
        }

        if (!_session.ShowTiles)
        {
            return "Not quite. Have another go!";
        }

        return _session.FailedAttempts switch
        {
            1 => "Nearly! Letters in the right place are now in the boxes.",
            2 => "Good try! The first letter is there to help you.",
            _ => "Keep going! More letters are showing now.",
        };
    }

    private void SetFeedback(FeedbackKind kind, string text)
    {
        _feedbackKind = kind;
        _feedbackText = text;
    }

    // Falls back to the emoji (or ❓) when the picture is missing or unreadable.
    private void LoadPicture() =>
        Picture = ImageLoader.TryLoad(_resolveImagePath(_session.CurrentWord.ImagePath));

    private void RequestClose(ChallengeOutcome outcome)
    {
        _outcome = outcome;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }
}
