using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Segnale;

namespace ErgoSpeed.Tests;

public class IntervalloRipetizioneTest
{
    private static Ripetizione Rip(int n, double inizioConc, double durataConc, double? inizioEcc = null, double durataEcc = 0) =>
        new(n, new MisureFase(VersoFase.Concentrica, inizioConc, 500, durataConc, 0.8, 1.2, 0.2, 200),
            new MisurePropulsive(durataConc, 1, 0.8, 1000, 800, 1500),
            inizioEcc is { } e ? new MisureFase(VersoFase.Eccentrica, e, 500, durataEcc, 0.6, 0.9, 0.3, 200) : null);

    [Fact]
    public void Intervallo_DallaDiscesaAllaFineDellaSalita()
    {
        var (inizio, fine) = IntervalloRipetizione.Di(Rip(1, inizioConc: 2.0, durataConc: 0.5, inizioEcc: 1.0, durataEcc: 0.8));

        Assert.Equal(1.0, inizio, 9);
        Assert.Equal(2.5, fine, 9);
    }

    [Fact]
    public void Intervallo_SalitaPoiDiscesa_EsenzaDiscesa()
    {
        Assert.Equal((1.0, 3.0), IntervalloRipetizione.Di(Rip(1, 1.0, 0.6, inizioEcc: 2.2, durataEcc: 0.8)));
        Assert.Equal((4.0, 4.5), IntervalloRipetizione.Di(Rip(2, 4.0, 0.5)));
    }

    [Fact]
    public void AlTempo_IndiceDellaRipetizioneCheContieneLIstanteOPiuVicina()
    {
        Ripetizione[] elenco = [Rip(1, 1.0, 0.5), Rip(2, 3.0, 0.5), Rip(3, 5.0, 0.5)];

        Assert.Equal(1, IntervalloRipetizione.AlTempo(elenco, 3.2));
        Assert.Equal(0, IntervalloRipetizione.AlTempo(elenco, 0.2));
        Assert.Equal(2, IntervalloRipetizione.AlTempo(elenco, 4.9));
        Assert.Equal(1, IntervalloRipetizione.AlTempo(elenco, 3.9));
        Assert.Null(IntervalloRipetizione.AlTempo([], 1.0));
        Assert.Null(IntervalloRipetizione.AlTempo(elenco, double.NaN));
    }
}
