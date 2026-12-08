using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Tests;

public class CalcoloProfiliTest
{
    // v = 1,5 − 0,01·carico; a 40 kg c'è anche una ripetizione più lenta, da ignorare
    private static readonly PuntoCaricoVelocita[] PuntiCV =
    [
        new(20, 1.3), new(40, 1.1), new(40, 0.95), new(60, 0.9), new(80, 0.7),
    ];

    [Fact]
    public void CaricoVelocita_RicostruisceRettaE1RM()
    {
        var profilo = CalcoloProfili.CaricoVelocita(PuntiCV, mvtMs: 0.30, MetricaPrincipale.Mpv);

        Assert.InRange(profilo.A, 1.499, 1.501);
        Assert.InRange(profilo.B, -0.01001, -0.00999);
        Assert.InRange(profilo.R2, 0.9999, 1.0);
        Assert.InRange(profilo.UnoRmKg, 119.9, 120.1);
        Assert.Equal(20, profilo.CaricoMinKg);
        Assert.Equal(80, profilo.CaricoMaxKg);
        Assert.Equal(4, profilo.Punti.Count);
        Assert.Equal(MetricaPrincipale.Mpv, profilo.Metrica);
    }

    [Fact]
    public void CaricoVelocita_TabellaZoneDa40a100()
    {
        var zone = CalcoloProfili.CaricoVelocita(PuntiCV, 0.30, MetricaPrincipale.Mpv).TabellaZone();

        Assert.Equal(13, zone.Count);
        Assert.Equal(40, zone[0].Percentuale);
        Assert.InRange(zone[0].CaricoKg, 47.9, 48.1);
        Assert.InRange(zone[0].VelocitaMs, 1.019, 1.021);
        Assert.Equal(100, zone[^1].Percentuale);
        Assert.InRange(zone[^1].VelocitaMs, 0.299, 0.301);
    }

    [Fact]
    public void CaricoVelocita_MenoDiTreCarichiDiversi_ErroreChiaro()
    {
        PuntoCaricoVelocita[] stessoCarico = [new(60, 0.9), new(60, 0.85), new(60, 0.8)];

        var errore = Assert.Throws<ArgumentException>(() => CalcoloProfili.CaricoVelocita(stessoCarico, 0.3, MetricaPrincipale.Mpv));
        Assert.Contains("almeno 3 carichi", errore.Message);
    }

    [Fact]
    public void CaricoVelocita_VelocitaCheNonScende_ErroreChiaro()
    {
        PuntoCaricoVelocita[] crescente = [new(20, 0.8), new(40, 0.9), new(60, 1.0)];

        var errore = Assert.Throws<ArgumentException>(() => CalcoloProfili.CaricoVelocita(crescente, 0.3, MetricaPrincipale.Mpv));
        Assert.Contains("non diminuisce", errore.Message);
    }

    [Fact]
    public void CaricoVelocita_VelocitaTutteSottoLaMvt_ErroreSu1RM()
    {
        // con MVT 1,2 m/s la retta incontra la MVT a -40 kg
        PuntoCaricoVelocita[] punti = [new(100, 0.50), new(110, 0.45), new(120, 0.40)];

        var errore = Assert.Throws<ArgumentException>(() => CalcoloProfili.CaricoVelocita(punti, 1.2, MetricaPrincipale.Mpv));
        Assert.Contains("1RM", errore.Message);
    }

    [Fact]
    public void CaricoVelocita_ValoreNonFinito_ErroreChiaro()
    {
        PuntoCaricoVelocita[] punti = [new(20, 1.3), new(40, double.NaN), new(60, 0.9), new(80, 0.7)];

        Assert.Throws<ArgumentException>(() => CalcoloProfili.CaricoVelocita(punti, 0.3, MetricaPrincipale.Mpv));
    }

    [Fact]
    public void ForzaVelocita_ValoreNonFinito_ErroreChiaro()
    {
        PuntoForzaVelocita[] punti = [new(20, 400, 1.6), new(60, double.NaN, 1.2), new(100, 1200, 0.8), new(80, 1000, 1.0)];

        Assert.Throws<ArgumentException>(() => CalcoloProfili.ForzaVelocita(punti, 80));
    }

    [Fact]
    public void ForzaVelocita_RicostruisceF0V0Pmax()
    {
        // F = 2000 − 1000·v ; v = 1,8 − 0,01·carico ; massa corporea 80 kg
        PuntoForzaVelocita[] punti = [new(20, 400, 1.6), new(60, 800, 1.2), new(100, 1200, 0.8), new(100, 1100, 0.7)];

        var profilo = CalcoloProfili.ForzaVelocita(punti, massaCorporeaKg: 80);

        Assert.InRange(profilo.F0N, 1999, 2001);
        Assert.InRange(profilo.V0Ms, 1.999, 2.001);
        Assert.InRange(profilo.PmaxW, 999, 1001);
        Assert.InRange(profilo.Sfv, -1000.1, -999.9);
        Assert.InRange(profilo.R2, 0.9999, 1.0);
        Assert.InRange(profilo.CaricoOttimaleKg, 79.9, 80.1);
        Assert.InRange(profilo.F0NKg, 24.99, 25.01);
        Assert.InRange(profilo.PmaxWKg, 12.49, 12.51);
        Assert.Equal(3, profilo.Punti.Count);
    }

    [Fact]
    public void ForzaVelocita_MassaCorporeaNonValida_Errore()
    {
        PuntoForzaVelocita[] punti = [new(20, 400, 1.6), new(60, 800, 1.2), new(100, 1200, 0.8)];

        Assert.Throws<ArgumentOutOfRangeException>(() => CalcoloProfili.ForzaVelocita(punti, 0));
    }

    [Fact]
    public void ForzaVelocita_ForzaCheCresceConLaVelocita_ErroreChiaro()
    {
        PuntoForzaVelocita[] punti = [new(20, 1200, 1.6), new(60, 800, 1.2), new(100, 400, 0.8)];

        Assert.Throws<ArgumentException>(() => CalcoloProfili.ForzaVelocita(punti, 80));
    }

    [Fact]
    public void Regressione_XTuttiUguali_Errore()
    {
        Assert.Throws<ArgumentException>(() => Regressione.Lineare([1, 1, 1], [1, 2, 3]));
    }

    [Fact]
    public void IntervalloVelocita_DallaPercentualePiuAltaAllaPiuBassa()
    {
        // v = 1,5 − 0,01·carico; MVT 0,30 → 1RM 120 kg; 70–80% = 84–96 kg → 0,54–0,66 m/s
        var profilo = new ProfiloCaricoVelocita(MetricaPrincipale.Mpv, 1.5, -0.01, 1, 0.30, 120, 60, 100, []);

        var (min, max) = profilo.IntervalloVelocita(70, 80);

        Assert.Equal(0.54, min, 9);
        Assert.Equal(0.66, max, 9);
    }
}
