using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Input;
using System.Windows.Media;
using SpellToPlay.Models;
using SpellToPlay.Services;

namespace SpellToPlay.ViewModels;

public sealed record LevelChoice(int Value, string Name);

public sealed record ProgressRow(
    string Word, int Level, string Status, int Practised, string RightFirstTime, int WrongTries, string LastPractised);

public sealed class WordListItem(SpellingWord word, ImageSource? thumbnail)
{
    public SpellingWord Word { get; } = word;
    public ImageSource? Thumbnail { get; } = thumbnail;
    public string Title => Word.Word;
    public string Subtitle => string.IsNullOrWhiteSpace(Word.Category) ? $"Level {Word.Level}" : $"Level {Word.Level} · {Word.Category}";
}

/// <summary>
/// Backs Parent options: settings, vocabulary and progress. <see cref="Main"/> backs the overview tab.
/// </summary>
public sealed class SettingsViewModel : ViewModelBase
{
    public const int LevelCount = 10;

    private readonly DataStore _store;

    // Settings tab
    private string _intervalText = "";
    private string _questionsText = "";
    private string _rewardText = "";
    private string _restText = "";
    private bool _enableHints;
    private bool _showMiniTimer;
    private LevelChoice _challengeLevel;
    private string _settingsMessage = "";
    private bool _settingsMessageIsError;

    // Words tab
    private WordListItem? _selectedWordItem;
    private int? _editingId;
    private string _editWord = "";
    private int _editLevel = 1;
    private string _editCategory = "";
    private string _editClue = "";
    private string? _editImagePath;
    private string? _pendingImageFile;
    private ImageSource? _editImagePreview;
    private string _wordMessage = "";
    private bool _wordMessageIsError;

    // Progress tab
    private IReadOnlyList<ProgressRow> _progressRows = [];
    private string _progressSummary = "";

    /// <param name="parentPin">The PIN the parent just entered; needed to save changes when installed.</param>
    public SettingsViewModel(DataStore store, MainViewModel main, string parentPin)
    {
        _store = store;
        Main = main;
        ParentPin = parentPin;

        ChallengeLevelChoices =
        [
            new LevelChoice(0, "All levels"),
            .. Enumerable.Range(1, LevelCount).Select(n => new LevelChoice(n, $"Level {n}")),
        ];
        _challengeLevel = ChallengeLevelChoices[0];
        LoadSettingsFields();

        SaveSettingsCommand = new RelayCommand(SaveSettings);
        TryVoiceCommand = new RelayCommand(TryVoice, () => VoiceChoices.Count > 1);
        OpenSignsFolderCommand = new RelayCommand(OpenSignsFolder);
        NewWordCommand = new RelayCommand(StartNewWord);
        SaveWordCommand = new RelayCommand(SaveWord);
        RemoveImageCommand = new RelayCommand(RemoveImage, () => _editImagePath is not null || _pendingImageFile is not null);

        RefreshWords();
        RefreshProgress();
        StartNewWord();
    }

    public MainViewModel Main { get; }

    /// <summary>Kept only while Parent options is open. Updated if the parent changes the PIN.</summary>
    public string ParentPin { get; set; }

    // ---------- Settings ----------

    public string IntervalText { get => _intervalText; set => SetField(ref _intervalText, value); }
    public string QuestionsText { get => _questionsText; set => SetField(ref _questionsText, value); }
    public string RewardText { get => _rewardText; set => SetField(ref _rewardText, value); }

    public string RestText { get => _restText; set => SetField(ref _restText, value); }
    public bool ShowMiniTimer { get => _showMiniTimer; set => SetField(ref _showMiniTimer, value); }
    public bool EnableHints { get => _enableHints; set => SetField(ref _enableHints, value); }
    public IReadOnlyList<LevelChoice> ChallengeLevelChoices { get; }
    public LevelChoice ChallengeLevel { get => _challengeLevel; set => SetField(ref _challengeLevel, value); }
    public string SettingsMessage => _settingsMessage;
    public bool SettingsMessageIsError => _settingsMessageIsError;
    public ICommand SaveSettingsCommand { get; }
    public ICommand TryVoiceCommand { get; }

    public ICommand OpenSignsFolderCommand { get; }

    /// <summary>Where the parent puts the sign pictures, a.png to z.png.</summary>
    public string SignsFolder => Signs.Folder;

    /// <summary>Lets tests use a throwaway folder.</summary>
    internal SignLibrary Signs { get; set; } = SignLibrary.Default;

    public string SignsStatusText
    {
        get
        {
            var missing = Signs.MissingLetters();
            return missing.Count switch
            {
                0 => "All 26 letters have a sign picture.",
                26 => "No sign pictures yet. The Sign it button appears once every letter of a word has one.",
                _ => $"{26 - missing.Count} of 26 letters have a picture. Still needed: {string.Join(" ", missing)}",
            };
        }
    }

    private void OpenSignsFolder()
    {
        Signs.TryCreateFolder();
        if (Directory.Exists(Signs.Folder))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Signs.Folder}\"") { UseShellExecute = true });
        }

        OnPropertyChanged(nameof(SignsStatusText));
    }

    // ---------- Speech ----------

    public const string AutomaticVoice = "Automatic (British English)";

    private bool _enableSpeech;
    private bool _enableSigns;
    private bool _leftHandedSigns;
    private string _selectedVoice = AutomaticVoice;
    private SpeechService? _trialSpeech;

    public bool EnableSpeech { get => _enableSpeech; set => SetField(ref _enableSpeech, value); }

    public bool EnableSigns { get => _enableSigns; set => SetField(ref _enableSigns, value); }

    public bool LeftHandedSigns { get => _leftHandedSigns; set => SetField(ref _leftHandedSigns, value); }

    /// <summary>"Automatic" first, then the Windows voices on this computer.</summary>
    public IReadOnlyList<string> VoiceChoices { get; } = [AutomaticVoice, .. SpeechService.InstalledVoiceNames()];

    public string SelectedVoice { get => _selectedVoice; set => SetField(ref _selectedVoice, value); }

    public string SpeechHint => VoiceChoices.Count > 1
        ? "Adds Hear it and Slowly buttons to the spelling screen. Voices are built into Windows and work offline."
        : "No Windows voices were found. Add one in Windows Settings > Time & language > Speech > Manage voices.";

    private string? ChosenVoiceOrNull => SelectedVoice == AutomaticVoice ? null : SelectedVoice;

    private void TryVoice()
    {
        _trialSpeech?.Dispose();
        _trialSpeech = new SpeechService(ChosenVoiceOrNull);
        var sample = _store.Words.FirstOrDefault()?.Word ?? "vegetable";
        _ = _trialSpeech.SpeakAsync(sample, slowly: false);
    }

    // ---------- Words ----------

    public ObservableCollection<WordListItem> Words { get; } = [];
    public IReadOnlyList<int> LevelNumbers { get; } = Enumerable.Range(1, LevelCount).ToList();

    public WordListItem? SelectedWordItem
    {
        get => _selectedWordItem;
        set
        {
            if (SetField(ref _selectedWordItem, value) && value is not null)
            {
                LoadEditor(value.Word);
            }
        }
    }

    public string EditorTitle => _editingId is null ? "Add a new word" : "Edit word";
    public string EditWord { get => _editWord; set => SetField(ref _editWord, value); }
    public int EditLevel { get => _editLevel; set => SetField(ref _editLevel, value); }
    public string EditCategory { get => _editCategory; set => SetField(ref _editCategory, value); }
    public string EditClue { get => _editClue; set => SetField(ref _editClue, value); }
    public ImageSource? EditImagePreview => _editImagePreview;
    public bool ShowNoImage => _editImagePreview is null;

    public string ImageStatusText => _pendingImageFile is not null
        ? $"New picture: {Path.GetFileName(_pendingImageFile)} (saved when you press Save word)"
        : _editImagePath is not null && _editImagePreview is null
            ? $"Picture not found: {_editImagePath}"
            : "";

    public bool CanDeleteWord => _editingId is not null;
    public string WordMessage => _wordMessage;
    public bool WordMessageIsError => _wordMessageIsError;
    public ICommand NewWordCommand { get; }
    public ICommand SaveWordCommand { get; }
    public ICommand RemoveImageCommand { get; }

    // ---------- Progress ----------

    public IReadOnlyList<ProgressRow> ProgressRows => _progressRows;
    public string ProgressSummary => _progressSummary;

    // ---------- Settings actions ----------

    private void LoadSettingsFields()
    {
        var s = _store.Settings;
        _intervalText = s.ChallengeIntervalMinutes.ToString();
        _questionsText = s.QuestionsPerChallenge.ToString();
        _rewardText = s.RewardMinutes.ToString();
        _restText = s.RestMinutes.ToString();
        _enableHints = s.EnableVisualHints;
        _showMiniTimer = s.ShowMiniTimer;
        _enableSpeech = s.EnableSpeech;
        _enableSigns = s.EnableSigns;
        _leftHandedSigns = s.LeftHandedSigns;
        _selectedVoice = s.SpeechVoice is { } voice && VoiceChoices.Contains(voice) ? voice : AutomaticVoice;
        _challengeLevel = ChallengeLevelChoices.FirstOrDefault(c => c.Value == s.ChallengeLevel) ?? ChallengeLevelChoices[0];
    }

    private void SaveSettings()
    {
        if (!TryParseRange(IntervalText, 1, 480, out var interval))
        {
            SetSettingsMessage("Time before a challenge must be a whole number of minutes, from 1 to 480.", isError: true);
            return;
        }

        if (!TryParseRange(QuestionsText, 1, 20, out var questions))
        {
            SetSettingsMessage("Words per challenge must be a whole number from 1 to 20.", isError: true);
            return;
        }

        if (!TryParseRange(RewardText, 1, 480, out var reward))
        {
            SetSettingsMessage("Time earned must be a whole number of minutes, from 1 to 480.", isError: true);
            return;
        }

        if (!TryParseRange(RestText, 0, 480, out var rest))
        {
            SetSettingsMessage("Rest time must be a whole number of minutes, from 0 (no rest) to 480.", isError: true);
            return;
        }

        try
        {
            _store.SaveSettings(new AppSettings
            {
                ChallengeIntervalMinutes = interval,
                QuestionsPerChallenge = questions,
                RewardMinutes = reward,
                RestMinutes = rest,
                EnableVisualHints = EnableHints,
                ShowMiniTimer = ShowMiniTimer,
                EnableSpeech = EnableSpeech,
                EnableSigns = EnableSigns,
                LeftHandedSigns = LeftHandedSigns,
                SpeechVoice = ChosenVoiceOrNull,
                ChallengeLevel = ChallengeLevel.Value,
            }, ParentPin);
            SetSettingsMessage("Saved. The new settings are used straight away.", isError: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetSettingsMessage($"The settings could not be saved: {ex.Message}", isError: true);
        }
    }

    private void SetSettingsMessage(string message, bool isError)
    {
        _settingsMessage = message;
        _settingsMessageIsError = isError;
        OnPropertyChanged(nameof(SettingsMessage));
        OnPropertyChanged(nameof(SettingsMessageIsError));
    }

    private static bool TryParseRange(string text, int min, int max, out int value) =>
        int.TryParse(text.Trim(), out value) && value >= min && value <= max;

    // ---------- Word actions ----------

    /// <summary>The parent picked a picture file; it is copied in when the word is saved.</summary>
    public void SetPendingImage(string filePath)
    {
        _pendingImageFile = filePath;
        UpdatePreview();
        RefreshEditor();
    }

    public void DeleteSelectedWord()
    {
        if (_editingId is not int id)
        {
            return;
        }

        var word = _store.Words.FirstOrDefault(w => w.Id == id)?.Word ?? "";
        try
        {
            _store.SaveWords(_store.Words.Where(w => w.Id != id), ParentPin);
            _store.Progress.Remove(id);
            _store.SaveProgress();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetWordMessage($"The word could not be deleted: {ex.Message}", isError: true);
            return;
        }

        RefreshWords();
        RefreshProgress();
        StartNewWord();
        SetWordMessage($"\"{word}\" was deleted.", isError: false);
    }

    private void StartNewWord()
    {
        _selectedWordItem = null;
        _editingId = null;
        _editWord = "";
        _editCategory = "";
        _editClue = "";
        _editImagePath = null;
        _pendingImageFile = null;
        _wordMessage = "";
        UpdatePreview();
        RefreshEditor();
        OnPropertyChanged(nameof(SelectedWordItem));
    }

    private void LoadEditor(SpellingWord word)
    {
        _editingId = word.Id;
        _editWord = word.Word;
        _editLevel = Math.Clamp(word.Level, 1, LevelCount);
        _editCategory = word.Category;
        _editClue = word.Clue ?? "";
        _editImagePath = word.ImagePath;
        _pendingImageFile = null;
        _wordMessage = "";
        UpdatePreview();
        RefreshEditor();
    }

    private void RemoveImage()
    {
        _editImagePath = null;
        _pendingImageFile = null;
        UpdatePreview();
        RefreshEditor();
    }

    private void SaveWord()
    {
        var error = WordRules.ValidateWord(EditWord, _store.Words, _editingId) ?? WordRules.ValidateClue(EditClue, EditWord);
        if (error is not null)
        {
            SetWordMessage(error, isError: true);
            return;
        }

        var spelling = EditWord.Trim();
        var imagePath = _editImagePath;
        if (_pendingImageFile is not null)
        {
            try
            {
                imagePath = _store.ImportImage(_pendingImageFile, spelling, ParentPin);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                SetWordMessage($"The picture could not be added: {ex.Message}", isError: true);
                return;
            }
        }

        var existing = _editingId is int id ? _store.Words.FirstOrDefault(w => w.Id == id) : null;
        var saved = new SpellingWord
        {
            Id = existing?.Id ?? (_store.Words.Count == 0 ? 1 : _store.Words.Max(w => w.Id) + 1),
            Word = spelling,
            Level = EditLevel,
            Category = EditCategory.Trim(),
            Clue = string.IsNullOrWhiteSpace(EditClue) ? null : EditClue.Trim(),
            ImagePath = imagePath,
            Emoji = existing?.Emoji,
        };

        try
        {
            _store.SaveWords(_store.Words
                .Where(w => w.Id != saved.Id)
                .Append(saved)
                .OrderBy(w => w.Level)
                .ThenBy(w => w.Word, StringComparer.OrdinalIgnoreCase), ParentPin);

            // A changed spelling is effectively a new word to learn.
            if (existing is not null && !string.Equals(existing.Word, spelling, StringComparison.OrdinalIgnoreCase))
            {
                _store.Progress.Remove(saved.Id);
                _store.SaveProgress();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetWordMessage($"The word could not be saved: {ex.Message}", isError: true);
            return;
        }

        RefreshWords();
        RefreshProgress();
        SelectedWordItem = Words.FirstOrDefault(w => w.Word.Id == saved.Id);
        SetWordMessage($"\"{spelling}\" was saved.", isError: false);
    }

    private void UpdatePreview()
    {
        var path = _pendingImageFile ?? _store.ResolveImagePath(_editImagePath);
        _editImagePreview = ImageLoader.TryLoad(path, decodePixelWidth: 400);
    }

    private void RefreshEditor()
    {
        foreach (var name in new[]
                 {
                     nameof(EditorTitle), nameof(EditWord), nameof(EditLevel), nameof(EditCategory), nameof(EditClue),
                     nameof(EditImagePreview), nameof(ShowNoImage), nameof(ImageStatusText), nameof(CanDeleteWord),
                     nameof(WordMessage), nameof(WordMessageIsError),
                 })
        {
            OnPropertyChanged(name);
        }

        CommandManager.InvalidateRequerySuggested();
    }

    private void SetWordMessage(string message, bool isError)
    {
        _wordMessage = message;
        _wordMessageIsError = isError;
        OnPropertyChanged(nameof(WordMessage));
        OnPropertyChanged(nameof(WordMessageIsError));
    }

    private void RefreshWords()
    {
        Words.Clear();
        foreach (var word in _store.Words)
        {
            Words.Add(new WordListItem(word, ImageLoader.TryLoad(_store.ResolveImagePath(word.ImagePath), decodePixelWidth: 120)));
        }
    }

    // ---------- Progress actions ----------

    public void ResetProgress()
    {
        _store.Progress.Reset();
        try
        {
            _store.SaveProgress();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The in-memory reset still applies; it is saved again after the next practice.
        }

        RefreshProgress();
    }

    private void RefreshProgress()
    {
        var rows = _store.Words
            .Select(word =>
            {
                var progress = _store.Progress.Get(word.Id);
                var status = ProgressService.StatusOf(progress);
                return (Status: status, Row: new ProgressRow(
                    word.Word,
                    word.Level,
                    status switch
                    {
                        WordStatus.Difficult => "Difficult",
                        WordStatus.Learning => "Learning",
                        WordStatus.Known => "Known ✓",
                        _ => "New",
                    },
                    progress?.TimesPractised ?? 0,
                    progress is null ? "–" : $"{progress.FirstTryCorrect} of {progress.TimesPractised}",
                    progress?.IncorrectCount ?? 0,
                    progress?.LastPractisedUtc?.ToLocalTime().ToString("d MMM, HH:mm") ?? "–"));
            })
            .ToList();

        _progressRows = rows
            .OrderBy(r => r.Status switch { WordStatus.Difficult => 0, WordStatus.Learning => 1, WordStatus.New => 2, _ => 3 })
            .ThenByDescending(r => r.Row.WrongTries)
            .ThenBy(r => r.Row.Word, StringComparer.OrdinalIgnoreCase)
            .Select(r => r.Row)
            .ToList();

        int Count(WordStatus s) => rows.Count(r => r.Status == s);
        _progressSummary = rows.Count == 0
            ? "No words yet."
            : $"{rows.Count} words: {Count(WordStatus.Difficult)} difficult, {Count(WordStatus.Learning)} learning, " +
              $"{Count(WordStatus.New)} new, {Count(WordStatus.Known)} known. " +
              $"Difficult words come up more often; known words (right first time {ProgressService.KnownStreak} times in a row) come up less.";

        OnPropertyChanged(nameof(ProgressRows));
        OnPropertyChanged(nameof(ProgressSummary));
    }
}
