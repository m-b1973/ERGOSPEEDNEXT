using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class MisureRipetizioneTest
{
    private static MisureFase Fase(VersoFase verso, double inizio, double durata) =>
        new(verso, inizio, 500, durata, 0.5, 1, durata / 2, 250);

    private static readonly MisurePropulsive Prop = new(0.4, 0.8, 0.6, 1000, 500, 900);

    [Fact]
    public void DiscesaPoiSalita_PausaETempoSottoTensione()
    {
        var r = new Ripetizione(1, Fase(VersoFase.Concentrica, 2.0, 0.6), Prop, Fase(VersoFase.Eccentrica, 0.9, 0.8));

        Assert.Equal(0.3, MisureRipetizione.Pausa(r), 9);
        Assert.Equal(1.7, MisureRipetizione.TempoSottoTensione(r), 9);
    }

    [Fact]
    public void SenzaDiscesaOSalitaPrima_PausaAssenteETempoSenzaPausa()
    {
        var senza = new Ripetizione(1, Fase(VersoFase.Concentrica, 2.0, 0.6), Prop, null);
        var salitaPrima = new Ripetizione(1, Fase(VersoFase.Concentrica, 1.0, 0.6), Prop, Fase(VersoFase.Eccentrica, 2.0, 0.8));

        Assert.True(double.IsNaN(MisureRipetizione.Pausa(senza)));
        Assert.Equal(0.6, MisureRipetizione.TempoSottoTensione(senza), 9);
        Assert.True(double.IsNaN(MisureRipetizione.Pausa(salitaPrima)));
        Assert.Equal(1.4, MisureRipetizione.TempoSottoTensione(salitaPrima), 9);
    }

    [Fact]
    public void SquatSintetico_PausaVicinaATreDecimi()
    {
        var r = AnalisiSerie.Analizza(Traiettoria.Squat(1).Campioni(), new ParametriRilevamento(), 100).Single();

        Assert.InRange(MisureRipetizione.Pausa(r), 0.22, 0.38);
        Assert.InRange(MisureRipetizione.TempoSottoTensione(r), 1.55, 1.75);
    }

    [Fact]
    public void ImportataDaRiepilogo_SenzaTempiDellaDiscesa_TempoSottoTensioneAssente()
    {
        var r = new Ripetizione(1, Fase(VersoFase.Concentrica, double.NaN, 0.6), Prop, Fase(VersoFase.Eccentrica, double.NaN, 0.8));

        Assert.True(double.IsNaN(MisureRipetizione.TempoSottoTensione(r)));
    }
}
