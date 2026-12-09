using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Tests;

public sealed class StimeProfiloTest
{
    // v = 1,3 − 0,005·carico, MVT 0,30 → 1RM = 200 kg
    private static readonly ProfiloCaricoVelocita Profilo = CalcoloProfili.CaricoVelocita(
        new[] { 60.0, 100, 140 }.Select(c => new PuntoCaricoVelocita(c, 1.3 - 0.005 * c)), 0.30, MetricaPrincipale.Mpv);

    [Fact]
    public void PercentualeUnoRm_DallaRetta()
    {
        Assert.Equal(200, Profilo.UnoRmKg, 6);
        Assert.Equal(50, StimeProfilo.PercentualeUnoRm(Profilo, 0.8), 6);  // 0,8 m/s → 100 kg
        Assert.Equal(100, StimeProfilo.PercentualeUnoRm(Profilo, 0.3), 6);
        Assert.True(double.IsNaN(StimeProfilo.PercentualeUnoRm(Profilo, double.NaN)));
    }

    [Fact]
    public void RipetizioniRimaste_DallaTerzaValidaEMaiSottoZero()
    {
        double[] v = [1.0, 0.9, 0.8, 0.35, 0.2];

        Assert.True(double.IsNaN(StimeProfilo.RipetizioniRimaste(v, 1, 0.3)));
        Assert.Equal(5, StimeProfilo.RipetizioniRimaste(v, 2, 0.3), 9);          // calo 0,1 per rip.: (0,8−0,3)/0,1
        Assert.Equal(0, StimeProfilo.RipetizioniRimaste(v, 4, 0.3), 9);          // sotto MVT → 0
        Assert.True(double.IsNaN(StimeProfilo.RipetizioniRimaste([0.8, 0.9, 1.0], 2, 0.3))); // nessun calo
    }

    [Fact]
    public void PercentualeUnoRm_FuoriDaZeroACentocinquanta_Assente()
    {
        // 1,5 m/s è sopra l'intercetta della retta: il carico previsto sarebbe negativo
        Assert.True(double.IsNaN(StimeProfilo.PercentualeUnoRm(Profilo, 1.5)));
        // 0 m/s → 260 kg = 130%: lento, ma ancora plausibile
        Assert.Equal(130, StimeProfilo.PercentualeUnoRm(Profilo, 0), 6);
        // −0,2 m/s → 300 kg = 150% è il limite; oltre non ha senso
        Assert.True(double.IsNaN(StimeProfilo.PercentualeUnoRm(Profilo, -0.3)));
    }
}
