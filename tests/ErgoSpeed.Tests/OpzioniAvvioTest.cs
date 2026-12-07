using ErgoSpeed.Live;

namespace ErgoSpeed.Tests;

public class OpzioniAvvioTest
{
    [Fact]
    public void NessunArgomento_SensoreUsb()
    {
        Assert.Equal(new OpzioniAvvio(null, 1), OpzioniAvvio.Leggi([]));
    }

    [Fact]
    public void SimulatoreConVelocita()
    {
        Assert.Equal(new OpzioniAvvio("C:\\prove\\serie.csv", 2.5),
            OpzioniAvvio.Leggi(["--simulatore", "C:\\prove\\serie.csv", "--velocita", "2,5"]));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("veloce")]
    public void VelocitaNonValida_Ignorata(string velocita)
    {
        Assert.Equal(new OpzioniAvvio("a.csv", 1), OpzioniAvvio.Leggi(["--simulatore", "a.csv", "--velocita", velocita]));
    }

    [Fact]
    public void SimulatoreSenzaFile_Ignorato()
    {
        Assert.Equal(new OpzioniAvvio(null, 1), OpzioniAvvio.Leggi(["--simulatore"]));
    }
}
