using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class ConfrontoFiltriTest
{
    private static List<Campione> Squat() =>
        new Traiettoria(700).Fermo(0.5).VaiA(200, 0.8).Fermo(0.3).VaiA(700, 0.6).Fermo(0.8).VaiA(200, 0.8).Fermo(0.3).VaiA(700, 0.5).Fermo(0.5).Campioni();

    [Fact]
    public void VelocitaCostante_UgualeConTuttiIFiltri()
    {
        var campioni = Enumerable.Range(0, 1001).Select(i => new Campione(i / 1000.0, i * 0.8)).ToList();
        foreach (var f in Enum.GetValues<TipoFiltro>())
        {
            var c = ConfrontoFiltri.Velocita(campioni, f);
            Assert.All(c.VelocitaMs, v => Assert.Equal(0.8, v, 0.002));
        }
    }

    [Fact]
    public void Media5mm_SpazioDiCinqueCampioniDivisoIlLoroTempo_AMetaIntervallo()
    {
        double[] t = [0, 0.010, 0.018, 0.024, 0.030, 0.040, 0.050];
        var campioni = t.Select((x, i) => new Campione(x, i)).ToList();
        var c = ConfrontoFiltri.Velocita(campioni, TipoFiltro.Media5mm);
        Assert.Equal(2, c.TempiS.Length);
        Assert.Equal(0.020, c.TempiS[0], 9);
        Assert.Equal(0.005 / 0.040, c.VelocitaMs[0], 9);
        Assert.Equal(0.001 / 0.010, ConfrontoFiltri.Velocita(campioni, TipoFiltro.Grezzo).VelocitaMs[0], 9);
    }

    [Fact]
    public void Picchi_A10Hz_UgualiAlleMisureSalvate()
    {
        var campioni = Squat();
        var ripetizioni = AnalisiSerie.Analizza(campioni, new ParametriRilevamento(), 100);
        Assert.Equal(2, ripetizioni.Count);
        var picchi = ConfrontoFiltri.Picchi(ConfrontoFiltri.Velocita(campioni, TipoFiltro.Hz10), ripetizioni);
        for (int i = 0; i < picchi.Count; i++)
        {
            Assert.Equal(ripetizioni[i].Concentrica.VelocitaPiccoMs, picchi[i].VelocitaMs, 9);
            Assert.Equal(ripetizioni[i].TempoAlPiccoS, picchi[i].TempoS, 6);
        }
    }

    [Fact]
    public void Picchi_SalitaColFiloCheRientra_VelocitaPositiva()
    {
        // stessa serie vista da un sensore in alto: la posizione cala mentre il carico sale
        var campioni = Squat().Select(c => new Campione(c.TempoS, 1000 - c.PosizioneMm)).ToList();
        var ripetizioni = AnalisiSerie.Analizza(campioni, new ParametriRilevamento { ConcentricaVersoAlto = false }, 100);
        Assert.Equal(2, ripetizioni.Count);
        foreach (var f in Enum.GetValues<TipoFiltro>())
            Assert.All(ConfrontoFiltri.Picchi(ConfrontoFiltri.Velocita(campioni, f), ripetizioni).Zip(ripetizioni),
                p => Assert.InRange(p.First.VelocitaMs / p.Second.Concentrica.VelocitaPiccoMs, 0.95, 1.10));
    }

    [Fact]
    public void Picchi_SenzaCampioni_Mancanti()
    {
        var r = AnalisiSerie.Analizza(Squat(), new ParametriRilevamento(), 100);
        Assert.All(ConfrontoFiltri.Picchi(ConfrontoFiltri.Velocita([], TipoFiltro.Grezzo), r), p => Assert.True(double.IsNaN(p.VelocitaMs)));
    }
}
