using ErgoSpeed.Device.Diagnostica;

namespace ErgoSpeed.Tests;

public class EsadecimaleTest
{
    [Fact]
    public void Formatta_ByteSeparatiDaSpazi()
    {
        Assert.Equal("00 0A FF", Esadecimale.Formatta([0x00, 0x0A, 0xFF]));
        Assert.Equal("", Esadecimale.Formatta([]));
    }

    [Theory]
    [InlineData("00 0a ff")]
    [InlineData("00-0A-FF")]
    [InlineData("00:0A:FF")]
    [InlineData("000AFF")]
    public void Analizza_AccettaSeparatoriComuni(string testo)
    {
        Assert.Equal(new byte[] { 0x00, 0x0A, 0xFF }, Esadecimale.Analizza(testo));
    }

    [Theory]
    [InlineData("0A F")]
    [InlineData("ZZ")]
    public void Analizza_TestoNonValido_Errore(string testo)
    {
        Assert.Throws<FormatException>(() => Esadecimale.Analizza(testo));
    }
}
