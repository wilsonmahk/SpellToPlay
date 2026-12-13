using SpellToPlay.Services;

namespace SpellToPlay.Tests;

public class PinServiceTests
{
    [Fact]
    public void CorrectPin_Verifies()
    {
        var secret = PinService.Create("2468");

        Assert.True(PinService.Verify("2468", secret));
    }

    [Theory]
    [InlineData("2469")]
    [InlineData("")]
    [InlineData(null)]
    public void WrongPin_IsRejected(string? pin)
    {
        var secret = PinService.Create("2468");

        Assert.False(PinService.Verify(pin, secret));
    }

    [Fact]
    public void PinIsNotStoredInPlainText_AndEachHashIsSalted()
    {
        var first = PinService.Create("2468");
        var second = PinService.Create("2468");

        Assert.DoesNotContain("2468", first.Hash + first.Salt);
        Assert.NotEqual(first.Hash, second.Hash);
    }

    [Theory]
    [InlineData("1234", true)]
    [InlineData("12345678", true)]
    [InlineData("123", false)]
    [InlineData("123456789", false)]
    [InlineData("12a4", false)]
    [InlineData(null, false)]
    public void PinFormat_IsFourToEightDigits(string? pin, bool valid)
    {
        Assert.Equal(valid, PinService.IsValidFormat(pin));
    }
}
