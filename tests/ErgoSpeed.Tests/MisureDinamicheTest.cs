using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class MisureDinamicheTest
{
    private const double Massa = 100;
    private static readonly Ripetizione Rip =
        AnalisiSerie.Analizza(Traiettoria.Squat(1).Campioni(), new ParametriRilevamento(), Massa).Single();

    private static MisureDinamiche Salita => Rip.DinamicaConcentrica!;
    private static MisureDinamiche Discesa => Rip.DinamicaEccentrica!;

    private static void Vicino(double atteso, double valore, double tolleranzaRelativa) =>
        Assert.True(Math.Abs(valore - atteso) <= Math.Abs(atteso) * tolleranzaRelativa, $"atteso {atteso}, ottenuto {valore}");

    [Fact]
    public void Lavoro_ComePesoPerAltezza_InSalitaEInDiscesa()
    {
        Vicino(Massa * 9.81 * 0.6, Salita.LavoroJ, 0.04);
        Vicino(Massa * 9.81 * 0.6, Discesa.LavoroJ, 0.04);
    }

    [Fact]
    public void Impulso_ComePesoPerDurata()
    {
        Vicino(Massa * 9.81 * Rip.Concentrica.DurataS, Salita.ImpulsoNs, 0.04);
        Vicino(Massa * 9.81 * Rip.Eccentrica!.DurataS, Discesa.ImpulsoNs, 0.04);
    }

    [Fact]
    public void MediaDiAccelerazione_PiccoDiVelocitaDivisoTempoAlPicco()
    {
        Assert.Equal(Rip.Concentrica.VelocitaPiccoMs / Rip.Concentrica.TempoAlPiccoS, Salita.AccelerazioneMediaMs2, 9);
        Vicino(1.571 / 0.3, Salita.AccelerazioneMediaMs2, 0.08);
    }

    [Fact]
    public void ForzaEPotenza_MaxNonSottoLaMediaEDentroLaFase()
    {
        foreach (var (d, f) in new[] { (Salita, Rip.Concentrica), (Discesa, Rip.Eccentrica!) })
        {
            Assert.True(d.ForzaMaxN >= d.ForzaMediaN && d.PotenzaMaxW >= d.PotenzaMediaW);
            Assert.InRange(d.TempoForzaMaxS, 0, f.DurataS);
            Assert.InRange(d.TempoPotenzaMaxS, 0, f.DurataS);
            Assert.InRange(d.SpazioForzaMaxMm, 0, f.AmpiezzaMm + 1);
            Assert.InRange(d.SpazioAccelerazioneMaxMm, 0, f.AmpiezzaMm + 1);
        }
        Vicino(Massa * 9.81, Salita.ForzaMediaN, 0.05);
    }

    [Fact]
    public void Discesa_LaForzaMassimaEInFrenataNellaSecondaMeta()
    {
        Assert.True(Discesa.TempoForzaMaxS > Rip.Eccentrica!.DurataS / 2);
        Assert.True(Discesa.ForzaMaxN > Massa * 9.81);
    }

    [Fact]
    public void Rfd_PositivaInSalitaEAssenteInDiscesa()
    {
        Assert.True(double.IsNaN(Salita.RfdNs) || Salita.RfdNs >= 0);
        Assert.True(double.IsNaN(Discesa.RfdNs));
    }

    [Fact]
    public void Ordine_AndataERitorno()
    {
        Assert.Equal(15, MisureDinamiche.Nomi.Count);
        Assert.Equal(Salita, MisureDinamiche.DaOrdine(Salita.InOrdine()));
    }
}
