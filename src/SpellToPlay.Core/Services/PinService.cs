using System.Security.Cryptography;
using SpellToPlay.Models;

namespace SpellToPlay.Services;

/// <summary>
/// Parent PIN handling. The PIN is never stored: only a salted PBKDF2-SHA256 hash.
/// </summary>
public static class PinService
{
    public const int MinLength = 4;
    public const int MaxLength = 8;
    private const int Iterations = 200_000;
    private const int HashBytes = 32;

    public static bool IsValidFormat(string? pin) =>
        pin is { Length: >= MinLength and <= MaxLength } && pin.All(char.IsAsciiDigit);

    public static ParentSecret Create(string pin)
    {
        if (!IsValidFormat(pin))
        {
            throw new ArgumentException($"The PIN must be {MinLength} to {MaxLength} digits.", nameof(pin));
        }

        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(pin, salt, Iterations, HashAlgorithmName.SHA256, HashBytes);
        return new ParentSecret
        {
            Salt = Convert.ToBase64String(salt),
            Hash = Convert.ToBase64String(hash),
            Iterations = Iterations,
        };
    }

    public static bool Verify(string? pin, ParentSecret secret)
    {
        if (string.IsNullOrEmpty(pin) || string.IsNullOrEmpty(secret.Hash) || secret.Iterations <= 0)
        {
            return false;
        }

        try
        {
            var salt = Convert.FromBase64String(secret.Salt);
            var expected = Convert.FromBase64String(secret.Hash);
            var actual = Rfc2898DeriveBytes.Pbkdf2(pin, salt, secret.Iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>Returns the saved PIN hash, or null if no PIN has been set up yet.</summary>
    public static ParentSecret? Load(string path)
    {
        var secret = JsonStorage.LoadOrDefault<ParentSecret>(path);
        return string.IsNullOrEmpty(secret.Hash) ? null : secret;
    }
}
