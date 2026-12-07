using ErgoSpeed.Live;

namespace ErgoSpeed.Tests;

public class NumeriTest
{
    [Theory]
    [InlineData("82,5", 82.5)]
    [InlineData("82.5", 82.5)]
    [InlineData(" 100 ", 100)]
    [InlineData("0", 0)]
    [InlineData("-5", -5)]
    public void NumeriValidi(string testo, double atteso)
    {
        Assert.True(Numeri.ProvaLeggi(testo, out double valore));
        Assert.Equal(atteso, valore);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1.000,5")]
    [InlineData("NaN")]
    [InlineData("12kg")]
    public void TestiNonValidi(string? testo)
    {
        Assert.False(Numeri.ProvaLeggi(testo, out _));
    }
}
