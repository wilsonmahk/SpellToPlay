using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SpellToPlay.Services;

/// <summary>Loads pictures without locking the file, and never throws for a bad or missing file.</summary>
public static class ImageLoader
{
    public static IReadOnlyList<string> SupportedExtensions => ImageImport.SupportedExtensions;

    /// <param name="decodePixelWidth">Set for thumbnails to save memory; 0 keeps full size.</param>
    public static ImageSource? TryLoad(string? fullPath, int decodePixelWidth = 0)
    {
        if (string.IsNullOrWhiteSpace(fullPath) || !File.Exists(fullPath))
        {
            return null;
        }

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.UriSource = new Uri(fullPath, UriKind.Absolute);
            image.CacheOption = BitmapCacheOption.OnLoad; // do not keep the file locked
            image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            if (decodePixelWidth > 0)
            {
                image.DecodePixelWidth = decodePixelWidth;
            }

            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UriFormatException or FormatException or ArgumentException)
        {
            return null;
        }
    }
}
