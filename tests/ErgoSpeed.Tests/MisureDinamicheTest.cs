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
    public void Rfd_PositivaInSalitaEDiFrenataInDiscesa()
    {
        Assert.True(double.IsNaN(Salita.RfdNs) || Salita.RfdNs >= 0);
        Assert.True(Discesa.RfdNs > 0);
    }

    /// <summary>
    /// Fase di 500 ms a 1000 Hz con accelerazione (verso l'alto) lineare a tratti tra i punti (indice, m/s²): in salita e
    /// in discesa la forza è m · (a + g).
    /// </summary>
    private static MisureDinamiche FaseConAccelerazione(VersoFase verso, params (int Indice, double A)[] punti)
    {
        var a = new double[500];
        for (int k = 0; k + 1 < punti.Length; k++)
        {
            var (i0, a0) = punti[k];
            var (i1, a1) = punti[k + 1];
            for (int i = i0; i <= i1; i++) a[i] = a0 + (a1 - a0) * (i - i0) / (i1 - i0);
        }
        var segnale = new ErgoSpeed.Analysis.Segnale.SegnaleFiltrato(0, 1000, new double[500], new double[500], a);
        return CalcoloDinamica.Misura(segnale, new Fase(verso, 0, 499), new ParametriRilevamento(), Massa);
    }

    [Fact]
    public void Rfd_Salita_DallInizioAlPiccoDiForza()
    {
        var d = FaseConAccelerazione(VersoFase.Concentrica, (0, 0), (200, 5), (499, 0));

        Assert.Equal(Massa * 5 / 0.2, d.RfdNs, 6);
    }

    [Fact]
    public void Rfd_Salita_VuotaSeIlPiccoArrivaPrimaDi0_1s()
    {
        // con i carichi il picco di forza cade subito dopo il fondo: pochi ms, valore dominato dal disturbo
        var d = FaseConAccelerazione(VersoFase.Concentrica, (0, 0), (50, 5), (499, 0));

        Assert.True(double.IsNaN(d.RfdNs));
    }

    [Fact]
    public void RfdDiFrenata_DalMinimoAlPiccoDiForzaDopoIlMinimo()
    {
        // scarico fino a −4 m/s² a 100 ms, poi frenata fino a +6 m/s² a 400 ms
        var d = FaseConAccelerazione(VersoFase.Eccentrica, (0, 0), (100, -4), (400, 6), (499, 0));

        Assert.Equal(Massa * 10 / 0.3, d.RfdNs, 6);
    }

    [Fact]
    public void RfdDiFrenata_VuotaSeDalMinimoAlPiccoPassanoMenoDi0_1s()
    {
        var d = FaseConAccelerazione(VersoFase.Eccentrica, (0, 0), (300, -4), (350, 6), (499, 6));

        Assert.True(double.IsNaN(d.RfdNs));
    }

    [Theory]
    [InlineData(1.5, true)]   // discesa lenta: la forza oscilla intorno al peso (1,15 volte) e la pendenza non dice nulla
    [InlineData(2.5, false)]  // frenata vera: 1,25 volte il peso
    public void RfdDiFrenata_VuotaSeLaFrenataSuperaDiPocoIlPeso(double accelerazioneMassima, bool vuota)
    {
        var d = FaseConAccelerazione(VersoFase.Eccentrica, (0, 0), (100, -1), (400, accelerazioneMassima), (499, 0));

        Assert.Equal(vuota, double.IsNaN(d.RfdNs));
    }

    [Fact]
    public void Ordine_AndataERitorno()
    {
        Assert.Equal(15, MisureDinamiche.Nomi.Count);
        Assert.Equal(Salita, MisureDinamiche.DaOrdine(Salita.InOrdine()));
    }
}
