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

    private static IReadOnlyList<Ripetizione?> Rimisura(List<Campione> campioni, TipoFiltro filtro, IReadOnlyList<Ripetizione> salvate, ParametriRilevamento p) =>
        AnalisiSerie.Rimisura(ConfrontoFiltri.Segnale(campioni, filtro), salvate, p, 100);

    [Fact]
    public void Rimisura_A10Hz_UgualeAlleMisureSalvate()
    {
        var campioni = Squat();
        var salvate = AnalisiSerie.Analizza(campioni, new ParametriRilevamento(), 100);
        Assert.Equal(2, salvate.Count);
        Assert.Equal(salvate, Rimisura(campioni, TipoFiltro.Hz10, salvate, new ParametriRilevamento()));
    }

    [Fact]
    public void Rimisura_AltriFiltri_StesseRipetizioniEQuasiLeStessePosizioni()
    {
        var campioni = Squat();
        var salvate = AnalisiSerie.Analizza(campioni, new ParametriRilevamento(), 100);
        foreach (var f in new[] { TipoFiltro.Media5mm, TipoFiltro.Grezzo })
            foreach (var (nuova, vecchia) in Rimisura(campioni, f, salvate, new ParametriRilevamento()).Zip(salvate))
            {
                Assert.NotNull(nuova);
                Assert.Equal(vecchia.Numero, nuova.Numero);
                Assert.NotEqual(vecchia.Concentrica.VelocitaPiccoMs, nuova.Concentrica.VelocitaPiccoMs);
                Assert.InRange(nuova.Concentrica.VelocitaPiccoMs / vecchia.Concentrica.VelocitaPiccoMs, 0.95, 1.10);
                Assert.Equal(vecchia.Concentrica.AmpiezzaMm, nuova.Concentrica.AmpiezzaMm, 5.0);
                Assert.Equal(vecchia.EccentricoDaInizialeMm, nuova.EccentricoDaInizialeMm, 5.0);
            }
    }

    [Fact]
    public void Rimisura_SalitaColFiloCheRientra_VelocitaPositiva()
    {
        // stessa serie vista da un sensore in alto: la posizione cala mentre il carico sale
        var campioni = Squat().Select(c => new Campione(c.TempoS, 1000 - c.PosizioneMm)).ToList();
        var p = new ParametriRilevamento { ConcentricaVersoAlto = false };
        var salvate = AnalisiSerie.Analizza(campioni, p, 100);
        Assert.Equal(2, salvate.Count);
        foreach (var f in Enum.GetValues<TipoFiltro>())
            Assert.All(Rimisura(campioni, f, salvate, p).Zip(salvate),
                x => Assert.InRange(x.First!.Concentrica.VelocitaPiccoMs / x.Second.Concentrica.VelocitaPiccoMs, 0.95, 1.10));
    }

    /// <summary>Le serie vecchie contavano anche la prima salita e discese meno profonde: restano le loro ripetizioni.</summary>
    [Fact]
    public void Rimisura_RegoleCambiateDopo_RestanoLeRipetizioniSalvate()
    {
        var campioni = Squat();
        var salvate = AnalisiSerie.Analizza(campioni, new ParametriRilevamento(), 100);
        IReadOnlyList<Ripetizione> vecchie = [salvate[0] with { Eccentrica = null }, salvate[1]];
        var esito = Rimisura(campioni, TipoFiltro.Hz10, vecchie, new ParametriRilevamento { AmpiezzaMinimaMm = 900 });
        Assert.Equal(2, esito.Count(r => r is not null));
        Assert.Null(esito[0]!.Eccentrica);
        Assert.Equal(salvate[1].Concentrica, esito[1]!.Concentrica);
    }

    [Fact]
    public void Rimisura_SenzaCampioni_Mancanti()
    {
        var r = AnalisiSerie.Analizza(Squat(), new ParametriRilevamento(), 100);
        Assert.All(Rimisura([], TipoFiltro.Grezzo, r, new ParametriRilevamento()), Assert.Null);
    }
}
