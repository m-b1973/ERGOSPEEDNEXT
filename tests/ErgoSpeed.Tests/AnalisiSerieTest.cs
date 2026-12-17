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
    public void DalVivo_ReportDaOttoCampioniConFinaleLento_LaRipetizioneNonVieneRitirata()
    {
        // spinta veloce da 100 a ~740 mm, poi ~100 mm a 0,07 m/s costanti (un gruppo da 8 mm ogni ~114 ms),
        // infine frenata a zero in 0,2 s
        static double Posizione(double t)
        {
            const double v = 0.07;
            if (t < 0.5) return 100;
            if (t < 1.0)
            {
                double u = (t - 0.5) / 0.5;
                return 100 + 1000 * (v * (t - 0.5) + 1.9 * 0.5 / Math.PI * (1 - Math.Cos(Math.PI * u)));
            }
            double p1 = 100 + 1000 * (v * 0.5 + 1.9 / Math.PI);
            if (t < 2.4) return p1 + 1000 * v * (t - 1.0);
            double p2 = p1 + 1000 * v * 1.4;
            double w = Math.Min((t - 2.4) / 0.2, 1);
            return p2 + 1000 * v * (0.1 * w + 0.2 / (2 * Math.PI) * Math.Sin(Math.PI * w));
        }
        var campioni = SegnaliSintetici.DaFunzione(Posizione, 3.5);
        var conteggi = new List<(double Adesso, int Ripetizioni)>();

        for (int k = 1; k <= 175; k++)
        {
            double adesso = k * 0.02;
            // il sensore consegna i campioni a gruppi di 8: un gruppo arriva con il suo ultimo campione
            int arrivati = 0;
            while (arrivati + 8 <= campioni.Count && campioni[arrivati + 7].TempoS <= adesso) arrivati += 8;
            var disponibili = campioni.Take(arrivati).ToList();
            conteggi.Add((adesso, AnalisiSerie.Analizza(disponibili, Predefiniti with { IniziaConEccentrica = false }, 10, tempoCorrenteS: adesso).Count));
        }

        for (int i = 1; i < conteggi.Count; i++)
            Assert.True(conteggi[i].Ripetizioni >= conteggi[i - 1].Ripetizioni,
                $"ripetizione ritirata a t = {conteggi[i].Adesso:F2} s");
        Assert.Equal(1, conteggi[^1].Ripetizioni);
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
