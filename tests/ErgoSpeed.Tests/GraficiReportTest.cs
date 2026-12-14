using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Reports;
using static ErgoSpeed.Tests.Supporto.DatiReportProva;

namespace ErgoSpeed.Tests;

public class GraficiReportTest
{
    private static readonly byte[] FirmaPng = [0x89, 0x50, 0x4E, 0x47];

    private static SerieReport SerieProva(params RipetizioneArchiviata[] ripetizioni)
    {
        var serie = new SerieSalvata(1, 1, 1, 60, 1, StatoSerie.Completa, "serie", 0.1, MetricaPrincipale.Mpv, [], ripetizioni);
        return new(serie, "Squat", ContestiMetriche.DellaSerie(serie, 80, null, 0.3));
    }

    private static ProfiloForzaVelocita Fv(double caricoOttimale = 60) =>
        new(2000, 2, 1000, -1000, 1, 80, caricoOttimale,
            [new PuntoForzaVelocita(60, 1000, 1), new PuntoForzaVelocita(100, 1200, 0.8), new PuntoForzaVelocita(140, 1400, 0.6)]);

    [Fact]
    public void Ripetizioni_ConEscluseESenzaDiscesa_Png()
    {
        var serie = SerieProva(new RipetizioneArchiviata(Rip(1, 1.0, 0.9), false, 0),
            new RipetizioneArchiviata(Rip(2, 0.9, 0.8, discesaMs: null), true, null));

        Assert.Equal(FirmaPng, GraficiReport.Ripetizioni(serie)[..4]);
    }

    [Fact]
    public void Ripetizioni_TuttiValoriMancantiOSerieVuota_Png()
    {
        Assert.Equal(FirmaPng, GraficiReport.Ripetizioni(SerieProva(new RipetizioneArchiviata(RipDaRiepilogo(1, double.NaN), false, null)))[..4]);
        Assert.Equal(FirmaPng, GraficiReport.Ripetizioni(SerieProva())[..4]);
    }

    [Fact]
    public void Profili_QuattroGrafici_Png()
    {
        var cv = CalcoloProfili.CaricoVelocita(
            new[] { 60.0, 100, 140 }.Select(c => new PuntoCaricoVelocita(c, 1.3 - 0.005 * c)), 0.3, MetricaPrincipale.Mpv);

        Assert.Equal(FirmaPng, GraficiReport.CaricoVelocita(cv)[..4]);
        Assert.Equal(FirmaPng, GraficiReport.ForzaVelocita(Fv())[..4]);
        Assert.Equal(FirmaPng, GraficiReport.CaricoPotenza(Fv())[..4]);
        Assert.Equal(FirmaPng, GraficiReport.PotenzaVelocita(Fv())[..4]);
        Assert.Equal(FirmaPng, GraficiReport.CaricoPotenza(Fv(), 80, 1)[..4]);
        Assert.Equal(FirmaPng, GraficiReport.Sintesi(Fv(), 80, 1)[..4]);
        Assert.Equal(FirmaPng, GraficiReport.Sintesi(Fv())[..4]);
    }

    [Fact]
    public void ForzaVelocita_ConPesoCorporeo_Png() =>
        Assert.Equal(FirmaPng, GraficiReport.ForzaVelocita(Fv(), quotaMassaCorporea: 1)[..4]);

    [Fact]
    public void PesoCorporeo_QuotaPerMassaPerG_NaNSeQuotaZero()
    {
        Assert.Equal(80 * CalcoloMisure.G, Fv().PesoCorporeoN(1), 6);
        Assert.Equal(0.5 * 80 * CalcoloMisure.G, Fv().PesoCorporeoN(0.5), 6);
        Assert.True(double.IsNaN(Fv().PesoCorporeoN(0)));
    }

    [Fact]
    public void EtichettaPeso_MassaEForza()
    {
        Assert.Equal("Peso corporeo 80 kg (785 N)", GraficiReport.EtichettaPeso(Fv(), 1, 784.8));
        Assert.Equal("Peso corporeo 80 kg × 50% (392 N)", GraficiReport.EtichettaPeso(Fv(), 0.5, 392.4));
    }

    [Fact]
    public void MassimoForza_ComprendePuntiEPeso()
    {
        var fv = Fv() with { F0N = 1000 };
        Assert.Equal(1400, GraficiReport.MassimoForza(fv, double.NaN));
        Assert.Equal(1600, GraficiReport.MassimoForza(fv, 1600));
    }

    [Fact]
    public void L0_CaricoAVelocitaZero_EtichetteEMassimo()
    {
        // v = 1,5 − 0,008·carico: L0 = 187,5 kg; 1RM a 0,30 m/s = 150 kg
        var cv = CalcoloProfili.CaricoVelocita(
            new[] { 60.0, 100, 140 }.Select(c => new PuntoCaricoVelocita(c, 1.5 - 0.008 * c)), 0.3, MetricaPrincipale.Mpv);

        Assert.Equal(187.5, cv.L0Kg, 6);
        Assert.Equal("L0 ≈ 188 kg (teorico, a velocità 0)", GraficiReport.EtichettaL0(cv));
        Assert.Equal("1RM 150 kg a 0,30 m/s (MVT)", GraficiReport.EtichettaUnoRm(cv));
        Assert.Equal(187.5, GraficiReport.MassimoCarico(cv), 6);
        Assert.Equal(FirmaPng, GraficiReport.CaricoVelocita(cv, 77, 1)[..4]);
    }

    [Fact]
    public void L0_RettaCheNonScende_NaN() =>
        Assert.True(double.IsNaN((new ProfiloCaricoVelocita(MetricaPrincipale.Mpv, 0.5, 0.001, 0.9, 0.3, 100, 10, 80, [])).L0Kg));

    [Fact]
    public void CaricoPotenza_CaricoOttimaleNegativo_PngSenzaErrori() =>
        Assert.Equal(FirmaPng, GraficiReport.CaricoPotenza(Fv(caricoOttimale: -18.3))[..4]);

    [Fact]
    public void Andamento_UnoONessunPunto_Png()
    {
        Assert.Equal(FirmaPng, GraficiReport.Andamento("1RM stimato", "kg", [(new DateTime(2026, 12, 1), 200)])[..4]);
        Assert.Equal(FirmaPng, GraficiReport.Andamento("1RM stimato", "kg", [])[..4]);
    }
}
