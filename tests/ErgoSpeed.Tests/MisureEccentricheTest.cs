using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Tests;

public class MisureEccentricheTest
{
    private static Ripetizione Rip(double durataConcentrica, double? durataEccentrica, double vEccentrica = 0.5) =>
        new(1,
            new MisureFase(VersoFase.Concentrica, 0, 500, durataConcentrica, 0.8, 1.4, 0.2, 300),
            new MisurePropulsive(0.4, 0.8, 0.85, 1200, 1000, 2000),
            durataEccentrica is { } d ? new MisureFase(VersoFase.Eccentrica, 0, 500, d, vEccentrica, 0.9, 0.5, 250) : null);

    [Fact]
    public void RapportoTempi_EccentricaDivisoConcentrica_NaNSenzaEccentrica()
    {
        Assert.Equal(2.5, MisureEccentriche.RapportoTempi(Rip(0.6, 1.5)), 9);
        Assert.True(double.IsNaN(MisureEccentriche.RapportoTempi(Rip(0.6, null))));
        Assert.True(double.IsNaN(MisureEccentriche.RapportoTempi(Rip(0, 1.5))));
    }

    [Fact]
    public void VelocitaMedia_SoloRipetizioniConEccentrica()
    {
        Assert.Equal(0.5, MisureEccentriche.VelocitaMedia([Rip(0.6, 1.2, 0.4), Rip(0.6, null), Rip(0.6, 1.0, 0.6)]), 9);
        Assert.True(double.IsNaN(MisureEccentriche.VelocitaMedia([Rip(0.6, null)])));
        Assert.True(double.IsNaN(MisureEccentriche.VelocitaMedia([])));
    }
}
