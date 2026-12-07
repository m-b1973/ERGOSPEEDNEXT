using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Formati;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public class AnalisiSerieTest
{
    private static readonly ParametriRilevamento Predefiniti = new();

    private static IReadOnlyList<Campione> Registrazione() =>
        FormatoErgoSpeed.LeggiFileGrezzo(Percorsi.Dati("registrazione_2024-11-02.csv"));

    [Fact]
    public void RegistrazioneReale_CinqueRipetizioniCoerentiConIlVecchioProgramma()
    {
        double[] ampiezzeVecchie = [654, 681, 681, 714, 679];
        double[] velocitaVecchie = [1.273, 1.108, 1.368, 1.296, 1.273];

        var ripetizioni = AnalisiSerie.Analizza(Registrazione(), Predefiniti, massaSistemaKg: 10);

        Assert.Equal(5, ripetizioni.Count);
        for (int i = 0; i < 5; i++)
        {
            Assert.Equal(i + 1, ripetizioni[i].Numero);
            Assert.InRange(ripetizioni[i].Concentrica.AmpiezzaMm, ampiezzeVecchie[i] - 20, ampiezzeVecchie[i] + 20);
            Assert.InRange(ripetizioni[i].Concentrica.VelocitaMediaMs, velocitaVecchie[i] * 0.85, velocitaVecchie[i] * 1.15);
            Assert.NotNull(ripetizioni[i].Eccentrica);
        }
    }

    [Fact]
    public void RegistrazioneCheIniziaInMovimento_PrimaEccentricaPartedalPrimoCampione()
    {
        var ripetizioni = AnalisiSerie.Analizza(Registrazione(), Predefiniti, massaSistemaKg: 10);

        Assert.InRange(ripetizioni[0].Eccentrica!.InizioS, 0.0141, 0.02);
        Assert.InRange(ripetizioni[0].Eccentrica!.AmpiezzaMm, 640, 690);
    }

    [Fact]
    public void IniziaConConcentrica_AbbinaLEccentricaSuccessiva()
    {
        var p = Predefiniti with { IniziaConEccentrica = false };

        var ripetizioni = AnalisiSerie.Analizza(Registrazione(), p, massaSistemaKg: 10);

        Assert.Equal(5, ripetizioni.Count);
        Assert.All(ripetizioni, r => Assert.True(r.Eccentrica!.InizioS > r.Concentrica.InizioS));
    }

    [Fact]
    public void DalVivo_LaRipetizioneInCorsoNonVieneContata()
    {
        var campioni = Traiettoria.Squat(3).Campioni().Where(c => c.TempoS < 6.3).ToList();

        var dalVivo = AnalisiSerie.Analizza(campioni, Predefiniti, 10, tempoCorrenteS: 6.3);
        var aPosteriori = AnalisiSerie.Analizza(campioni, Predefiniti, 10);

        Assert.Equal(2, dalVivo.Count);
        Assert.Equal(3, aPosteriori.Count);
    }

    [Fact]
    public void DalVivo_FineSerie_UltimaRipetizioneChiusaDalTempoCorrente()
    {
        var traiettoria = Traiettoria.Squat(3);

        var ripetizioni = AnalisiSerie.Analizza(traiettoria.Campioni(), Predefiniti, 10, tempoCorrenteS: traiettoria.Durata);

        Assert.Equal(3, ripetizioni.Count);
    }

    [Fact]
    public void SoloFermiETremolii_NessunaRipetizione()
    {
        var traiettoria = new Traiettoria(400).Fermo(2).VaiA(405, 0.1).VaiA(400, 0.1).Fermo(2);

        Assert.Empty(AnalisiSerie.Analizza(traiettoria.Campioni(), Predefiniti, 10));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void PochiCampioni_NessunaRipetizioneSenzaEccezioni(int quanti)
    {
        var campioni = Enumerable.Range(0, quanti).Select(i => new Campione(i * 0.001, 100 + i)).ToList();

        Assert.Empty(AnalisiSerie.Analizza(campioni, Predefiniti, 10, tempoCorrenteS: 1.0));
        Assert.Empty(AnalisiSerie.Analizza(campioni, Predefiniti, 10));
    }

    [Fact]
    public void Valore_RestituisceLaMetricaScelta()
    {
        var r = AnalisiSerie.Analizza(Registrazione(), Predefiniti, 10)[0];

        Assert.Equal(r.Propulsiva.MpvMs, r.Valore(MetricaPrincipale.Mpv));
        Assert.Equal(r.Concentrica.VelocitaMediaMs, r.Valore(MetricaPrincipale.VelocitaMedia));
    }
}
