using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Reports;
using static ErgoSpeed.Tests.Supporto.DatiReportProva;

namespace ErgoSpeed.Tests;

public sealed class ContestiMetricheTest
{
    private static SerieSalvata Serie(params (Ripetizione R, bool Esclusa)[] ripetizioni) =>
        new(1, 1, 1, 100, 1, StatoSerie.Completa, "serie", 0.1, MetricaPrincipale.Mpv, [],
            ripetizioni.Select(x => new RipetizioneArchiviata(x.R, x.Esclusa, 0)).ToList());

    [Fact]
    public void RipetizioniRimaste_SoloValideEDallaTerza()
    {
        var serie = Serie((Rip(1, 1.0, 0.9), false), (Rip(2, 1.5, 1.2), true), (Rip(3, 0.9, 0.8), false),
            (Rip(4, 0.8, 0.7), false));

        var c = ContestiMetriche.DellaSerie(serie, 80, null, 0.3);

        Assert.True(double.IsNaN(c[0].RipetizioniRimaste));
        Assert.True(double.IsNaN(c[1].RipetizioniRimaste));   // esclusa
        Assert.True(double.IsNaN(c[2].RipetizioniRimaste));   // seconda valida
        Assert.Equal(5, c[3].RipetizioniRimaste, 9);          // (0,8 − 0,3) ÷ 0,1
        Assert.All(c, x => Assert.Equal(80, x.MassaCorporeaKg));
    }

    [Fact]
    public void PercentualeUnoRm_ConLaMetricaDelProfilo()
    {
        var profilo = CalcoloProfili.CaricoVelocita(
            new[] { 60.0, 100, 140 }.Select(c => new PuntoCaricoVelocita(c, 1.3 - 0.005 * c)), 0.30, MetricaPrincipale.VelocitaMedia);

        var c = ContestiMetriche.DellaSerie(Serie((Rip(1, mpv: 0.5, vMedia: 0.8), false)), 80, profilo, 0.3);

        Assert.Equal(50, c[0].PercentualeUnoRm, 6); // usa la V media 0,8, non l'MPV
        Assert.True(double.IsNaN(ContestiMetriche.DellaSerie(Serie((Rip(1, 0.5, 0.8), false)), 80, null, 0.3)[0].PercentualeUnoRm));
    }

    [Fact]
    public void Rimisurate_PerditaRifattaConLeNuoveVelocita()
    {
        var serie = Serie((Rip(1, 0.8, 0.8), false), (Rip(2, 0.6, 0.6), false), (Rip(3, 0.4, 0.4), false));
        serie = serie with { Ripetizioni = serie.Ripetizioni.Select(r => r with { Perdita = 1 - r.Misure.Propulsiva.MpvMs / 0.8 }).ToList() };
        // la prima con questo filtro non si riconosce: il riferimento è la migliore delle altre
        var c = ContestiMetriche.Rimisurate(serie, [null, Rip(2, 0.5, 0.5), Rip(3, 0.4, 0.4)], 80, null, 0.3);
        Assert.Null(c[0]);
        Assert.Equal(0, c[1]!.Perdita!.Value, 9);
        Assert.Equal(0.2, c[2]!.Perdita!.Value, 9);

        // con un profilo il riferimento resta la velocità prevista, qui 0,8
        c = ContestiMetriche.Rimisurate(serie with { Riferimento = "profilo" }, [null, Rip(2, 0.5, 0.5), Rip(3, 0.4, 0.4)], 80, null, 0.3);
        Assert.Equal(0.375, c[1]!.Perdita!.Value, 9);
        Assert.Equal(0.5, c[2]!.Perdita!.Value, 9);
    }
}
