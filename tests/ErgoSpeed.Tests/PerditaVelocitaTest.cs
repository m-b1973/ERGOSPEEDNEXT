using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Tests;

public class PerditaVelocitaTest
{
    private static readonly ImpostazioniPerdita Predefinite = new();

    // v = 1,65 − 0,01·carico tra 40 e 100 kg: a 80 kg prevede 0,85 m/s
    private static ProfiloCaricoVelocita Profilo(MetricaPrincipale metrica = MetricaPrincipale.Mpv) =>
        CalcoloProfili.CaricoVelocita([new(40, 1.25), new(70, 0.95), new(100, 0.65)], 0.30, metrica);

    [Fact]
    public void ConProfiloValido_RiferimentoDalProfilo()
    {
        var esito = PerditaVelocita.Valuta([0.74], Profilo(), 80, MetricaPrincipale.Mpv, Predefinite);

        Assert.Equal(TipoRiferimento.Profilo, esito.Tipo);
        Assert.InRange(esito.RiferimentoMs, 0.8499, 0.8501);
        Assert.InRange(esito.Perdita, 0.129, 0.130);
        Assert.Equal(ColoreZona.Rosso, esito.Colore);
    }

    [Fact]
    public void SenzaProfilo_RiferimentoMiglioreDellaSerie()
    {
        var esito = PerditaVelocita.Valuta([0.80, 0.78, 0.70], null, 80, MetricaPrincipale.Mpv, Predefinite);

        Assert.Equal(TipoRiferimento.Serie, esito.Tipo);
        Assert.Equal(0.80, esito.RiferimentoMs);
        Assert.InRange(esito.Perdita, 0.1249, 0.1251);
        Assert.Equal(ColoreZona.Rosso, esito.Colore);
    }

    [Theory]
    [InlineData(0.75, ColoreZona.Verde)]   // perdita 6,25%
    [InlineData(0.73, ColoreZona.Giallo)]  // perdita 8,75%: entro 3 punti dalla soglia del 10%
    [InlineData(0.70, ColoreZona.Rosso)]   // perdita 12,5%
    public void Colori_SecondoLaSoglia(double ultima, ColoreZona atteso)
    {
        var esito = PerditaVelocita.Valuta([0.80, ultima], null, 80, MetricaPrincipale.Mpv, Predefinite);

        Assert.Equal(atteso, esito.Colore);
    }

    [Fact]
    public void FuoriDallaZonaObiettivo_Giallo()
    {
        var esito = PerditaVelocita.Valuta([0.80, 0.79], null, 80, MetricaPrincipale.Mpv, Predefinite, zonaObiettivo: (0.50, 0.70));

        Assert.Equal(ColoreZona.Giallo, esito.Colore);
    }

    [Fact]
    public void ProfiloInaffidabile_SiUsaLaSerie()
    {
        var inaffidabile = Profilo() with { R2 = 0.85 };

        var esito = PerditaVelocita.Valuta([0.80, 0.78], inaffidabile, 80, MetricaPrincipale.Mpv, Predefinite);

        Assert.Equal(TipoRiferimento.Serie, esito.Tipo);
    }

    [Fact]
    public void CaricoFuoriIntervallo_SiUsaLaSerie()
    {
        var esito = PerditaVelocita.Valuta([0.50], Profilo(), 120, MetricaPrincipale.Mpv, Predefinite);

        Assert.Equal(TipoRiferimento.Serie, esito.Tipo);
    }

    [Fact]
    public void MetricaDiversa_SiUsaLaSerie()
    {
        var esito = PerditaVelocita.Valuta([0.80], Profilo(MetricaPrincipale.VelocitaMedia), 80, MetricaPrincipale.Mpv, Predefinite);

        Assert.Equal(TipoRiferimento.Serie, esito.Tipo);
    }

    [Fact]
    public void PiuVeloceDelProfilo_PerditaNegativaVerde()
    {
        var esito = PerditaVelocita.Valuta([0.90], Profilo(), 80, MetricaPrincipale.Mpv, Predefinite);

        Assert.True(esito.Perdita < 0);
        Assert.Equal(ColoreZona.Verde, esito.Colore);
    }

    [Fact]
    public void SerieVuota_Errore()
    {
        Assert.Throws<ArgumentException>(() => PerditaVelocita.Valuta([], null, 80, MetricaPrincipale.Mpv, Predefinite));
    }
}
