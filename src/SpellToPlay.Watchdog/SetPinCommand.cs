using SpellToPlay.Services;

namespace SpellToPlay.Watchdog;

/// <summary>Saves the parent PIN (as a salted hash) into the protected folder. Run by the installer.</summary>
internal static class SetPinCommand
{
    public static int Run(string root, TextReader input, TextWriter output)
    {
        var pin = input.ReadLine()?.Trim();
        if (!PinService.IsValidFormat(pin))
        {
            output.WriteLine($"The PIN must be {PinService.MinLength} to {PinService.MaxLength} digits.");
            return 1;
        }

        try
        {
            JsonStorage.Save(ProtectedPaths.ParentSecretPath(root), PinService.Create(pin!));
            output.WriteLine("Parent PIN saved.");
            return 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            output.WriteLine($"The PIN could not be saved: {ex.Message}");
            return 1;
        }
    }
}
