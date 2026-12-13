namespace SpellToPlay.Services;

/// <summary>Copies a picture chosen by a parent into a data folder's Images folder.</summary>
public static class ImageImport
{
    public const string ImagesFolder = "Images";

    public static readonly string[] SupportedExtensions = [".png", ".jpg", ".jpeg", ".bmp", ".gif"];

    /// <returns>The picture's path relative to <paramref name="dataFolder"/>, for example "Images/garden-20261212.png".</returns>
    /// <exception cref="ArgumentException">The file is missing or not a supported picture type.</exception>
    public static string Copy(string sourceFile, string word, string dataFolder)
    {
        var extension = Path.GetExtension(sourceFile).ToLowerInvariant();
        if (!SupportedExtensions.Contains(extension))
        {
            throw new ArgumentException("Please choose a .png, .jpg, .bmp or .gif picture.", nameof(sourceFile));
        }

        if (!File.Exists(sourceFile))
        {
            throw new ArgumentException("That picture file could not be found.", nameof(sourceFile));
        }

        var safeName = new string(word.Trim().ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').ToArray());
        var fileName = $"{safeName}-{DateTime.Now:yyyyMMddHHmmss}{extension}";
        var folder = Path.Combine(dataFolder, ImagesFolder);
        Directory.CreateDirectory(folder);
        File.Copy(sourceFile, Path.Combine(folder, fileName), overwrite: true);
        return $"{ImagesFolder}/{fileName}";
    }
}
