using System.IO;
using SpellToPlay.Models;

namespace SpellToPlay.Services;

/// <summary>
/// Owns the parent-editable data: settings, vocabulary and pictures, plus spelling progress.
/// Changes are saved through an <see cref="IDataWriter"/> (straight to files, or via the watchdog service).
/// When not installed, the defaults shipped in the app's Data folder are copied in on first run,
/// and words added to the app later are added to the saved list at start-up.
/// </summary>
public sealed class DataStore
{
    public const string WordsFile = "words.json";
    public const string SettingsFile = "settings.json";
    public const string ProgressFile = "progress.json";

    private readonly string _appBaseDirectory;
    private readonly string _progressFolder;
    private readonly IDataWriter _writer;
    private List<SpellingWord> _words;

    private DataStore(
        string dataFolder, string progressFolder, string appBaseDirectory, IDataWriter writer,
        AppSettings settings, List<SpellingWord> words, ProgressService progress)
    {
        DataFolder = dataFolder;
        _progressFolder = progressFolder;
        _appBaseDirectory = appBaseDirectory;
        _writer = writer;
        Settings = settings;
        _words = words;
        Progress = progress;
    }

    /// <summary>Raised after settings or words are saved, so the rest of the app can refresh.</summary>
    public event EventHandler? Changed;

    public string DataFolder { get; }

    public AppSettings Settings { get; private set; }

    public IReadOnlyList<SpellingWord> Words => _words;

    public ProgressService Progress { get; }

    /// <param name="seedDefaults">Copy the app's default words and settings if missing (not installed only).</param>
    /// <exception cref="FileNotFoundException">There is no word list.</exception>
    /// <exception cref="System.Text.Json.JsonException">The word list is not valid JSON.</exception>
    public static DataStore Open(string dataFolder, string progressFolder, string appBaseDirectory, IDataWriter writer, bool seedDefaults)
    {
        if (seedDefaults)
        {
            Directory.CreateDirectory(dataFolder);
            foreach (var file in new[] { WordsFile, SettingsFile })
            {
                var target = Path.Combine(dataFolder, file);
                var defaults = Path.Combine(appBaseDirectory, "Data", file);
                if (!File.Exists(target) && File.Exists(defaults))
                {
                    File.Copy(defaults, target);
                }
            }

            AddNewDefaultWords(dataFolder, appBaseDirectory);
        }

        var settings = JsonStorage.LoadOrDefault<AppSettings>(Path.Combine(dataFolder, SettingsFile)).Normalised();
        var words = JsonWordRepository.Load(Path.Combine(dataFolder, WordsFile)).ToList();
        var progress = new ProgressService(JsonStorage.LoadOrDefault<List<WordProgress>>(Path.Combine(progressFolder, ProgressFile)));
        return new DataStore(dataFolder, progressFolder, appBaseDirectory, writer, settings, words, progress);
    }

    /// <summary>When installed, the watchdog service does this instead, as the app cannot change protected files.</summary>
    private static void AddNewDefaultWords(string dataFolder, string appBaseDirectory)
    {
        try
        {
            DefaultWordUpdater.AddNewWords(
                Path.Combine(appBaseDirectory, "Data", WordsFile), Path.Combine(dataFolder, WordsFile));
        }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            // Carry on with the saved words. If those cannot be read either, Open reports it.
            System.Diagnostics.Debug.WriteLine($"Could not add new words: {ex.Message}");
        }
    }

    /// <param name="pin">The parent PIN, checked again by the watchdog service when installed.</param>
    public void SaveSettings(AppSettings settings, string pin)
    {
        var normalised = settings.Normalised();
        _writer.SaveSettings(normalised, pin);
        Settings = normalised;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SaveWords(IEnumerable<SpellingWord> words, string pin)
    {
        var list = words.ToList();
        _writer.SaveWords(list, pin);
        _words = list;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Progress is always saved in the user's own folder; it does not need protecting.</summary>
    public void SaveProgress() =>
        JsonStorage.Save(Path.Combine(_progressFolder, ProgressFile), Progress.All.OrderBy(p => p.WordId).ToList());

    /// <summary>Copies a picture chosen by the parent into the data folder and returns its relative path.</summary>
    public string ImportImage(string sourceFile, string word, string pin) => _writer.ImportImage(sourceFile, word, pin);

    /// <summary>
    /// Finds a word's picture: first among pictures the parent added, then among those shipped with the app.
    /// </summary>
    public string? ResolveImagePath(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return null;
        }

        if (Path.IsPathRooted(relativePath))
        {
            return File.Exists(relativePath) ? relativePath : null;
        }

        return new[] { DataFolder, _appBaseDirectory }
            .Select(folder => Path.GetFullPath(Path.Combine(folder, relativePath)))
            .FirstOrDefault(File.Exists);
    }
}
