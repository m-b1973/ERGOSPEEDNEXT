using ErgoSpeed.Analysis.Profili;

namespace ErgoSpeed.Tests;

public class CurvePotenzaTest
{
    /// <summary>F = 2000 − 1000·v (F0 2000 N, V0 2 m/s, Pmax 1000 W); v = 1,3 − 0,005·carico; carico ottimale 60 kg.</summary>
    private static ProfiloForzaVelocita Profilo() =>
        CalcoloProfili.ForzaVelocita(new[] { (60.0, 1.0), (100, 0.8), (140, 0.6) }
            .Select(p => new PuntoForzaVelocita(p.Item1, 2000 - 1000 * p.Item2, p.Item2)), 80);

    [Fact]
    public void PotenzaVelocita_DaZeroAllaVelocitaConIlSoloCorpo()
    {
        var fv = Profilo();

        var curva = CurvePotenza.PotenzaVelocita(fv);

        // con carico extra 0 la retta dà 1,3 m/s: oltre servirebbe un carico più leggero del corpo
        Assert.Equal(1.3, CurvePotenza.VelocitaSoloCorpo(fv), 9);
        Assert.Equal(CurvePotenza.PuntiCurva + 1, curva.Count);
        Assert.Equal((0.0, 0.0), (curva[0].X, curva[0].PotenzaW));
        Assert.Equal(1.3, curva[^1].X, 9);
        Assert.Equal(910, curva[^1].PotenzaW, 6);
        Assert.Equal(960, CurvePotenza.Potenza(fv, 0.8), 6);
        Assert.Equal(0, CurvePotenza.Potenza(fv, 2.5));
    }

    [Fact]
    public void MassimoRaggiungibile_PmaxSeAlPortataAltrimentiIlSoloCorpo()
    {
        var pieno = CurvePotenza.MassimoRaggiungibile(Profilo());
        Assert.Equal(1, pieno.VelocitaMs, 9);
        Assert.Equal(1000, pieno.PotenzaW, 6);
        Assert.True(pieno.Teorica);

        // v = 0,9 − 0,005·carico: con il solo corpo 0,9 m/s, sotto V0/2 = 1 m/s
        var lento = new ProfiloForzaVelocita(2000, 2, 1000, -1000, 1, 80, double.NaN,
            [new PuntoForzaVelocita(20, 1200, 0.8), new PuntoForzaVelocita(60, 1400, 0.6), new PuntoForzaVelocita(100, 1600, 0.4)]);
        var m = CurvePotenza.MassimoRaggiungibile(lento);
        Assert.Equal(0.9, m.VelocitaMs, 9);
        Assert.Equal(2000 * 0.9 - 1000 * 0.81, m.PotenzaW, 6);
        Assert.False(m.Teorica);
    }

    [Fact]
    public void Sintesi_CaricoEPotenzaAllaStessaVelocita()
    {
        var sintesi = CurvePotenza.Sintesi(Profilo());

        Assert.Equal(0, sintesi[0].VelocitaMs);
        Assert.Equal(260, sintesi[0].CaricoExtraKg, 6);
        Assert.Equal(0, sintesi[0].PotenzaW, 6);
        Assert.Equal(2000, sintesi[0].ForzaN, 6);
        Assert.Equal(1.3, sintesi[^1].VelocitaMs, 9);
        Assert.Equal(0, sintesi[^1].CaricoExtraKg, 6);
        Assert.Equal(910, sintesi[^1].PotenzaW, 6);
    }

    [Fact]
    public void CaricoPotenza_MassimoAlCaricoOttimaleEFineQuandoLaVelocitaSiAnnulla()
    {
        var fv = Profilo();

        var curva = CurvePotenza.CaricoPotenza(fv, punti: 260);

        Assert.Equal(0, curva[0].X);
        Assert.Equal(260, curva[^1].X, 6);
        Assert.Equal(0, curva[^1].PotenzaW, 6);
        var massimo = curva.MaxBy(p => p.PotenzaW)!;
        Assert.Equal(fv.CaricoOttimaleKg, massimo.X, 6);
        Assert.Equal(fv.PmaxW, massimo.PotenzaW, 6);
        Assert.Equal(960, curva.Single(p => Math.Abs(p.X - 100) < 1e-9).PotenzaW, 6);
    }

    [Fact]
    public void PuntiMisurati_ForzaPerVelocitaDiOgniCarico()
    {
        var punti = CurvePotenza.PuntiMisurati(Profilo());

        Assert.Equal(new[] { 60.0, 100, 140 }, punti.Select(p => p.CaricoKg));
        Assert.Equal(new[] { 1000.0, 960, 840 }, punti.Select(p => Math.Round(p.PotenzaW, 6)));
        Assert.Equal(0.8, punti[1].VelocitaMs);
    }

    [Fact]
    public void RettaCaricoVelocitaCheNonScende_CurvaCaricoPotenzaVuota()
    {
        // stessa velocità a tutti i carichi: la forza scende con la velocità solo per costruzione dei punti
        var fv = new ProfiloForzaVelocita(2000, 2, 1000, -1000, 1, 80, double.NaN,
            [new PuntoForzaVelocita(60, 1000, 1.0), new PuntoForzaVelocita(100, 1000, 1.0), new PuntoForzaVelocita(140, 1000, 1.0)]);

        Assert.Empty(CurvePotenza.CaricoPotenza(fv));
        Assert.Empty(CurvePotenza.Sintesi(fv));
        Assert.Equal(2, CurvePotenza.VelocitaSoloCorpo(fv));
        Assert.NotEmpty(CurvePotenza.PotenzaVelocita(fv));
    }
}
