using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class RicostruzioneFasiTest
{
    [Fact]
    public void DaInizioEDurataSalvati_StesseMisureDellAnalisi()
    {
        var campioni = Traiettoria.Squat(3).Campioni();
        var analisi = AnalisiSerie.Analizza(campioni, new ParametriRilevamento(), 100);

        var ricostruite = RicostruzioneFasi.Dinamiche(campioni, analisi, concentricaVersoAlto: true, 100);

        Assert.Equal(analisi.Count, ricostruite.Count);
        for (int i = 0; i < analisi.Count; i++)
        {
            Assert.Equal(analisi[i].DinamicaConcentrica!.InOrdine(), ricostruite[i].Salita!.InOrdine(), new Tolleranza(1e-6));
            Assert.Equal(analisi[i].DinamicaEccentrica!.InOrdine(), ricostruite[i].Discesa!.InOrdine(), new Tolleranza(1e-6));
        }
    }

    [Fact]
    public void FaseFuoriDallaTracciaOTracciaVuota_SenzaMisure()
    {
        var campioni = Traiettoria.Squat(1).Campioni();
        var r = AnalisiSerie.Analizza(campioni, new ParametriRilevamento(), 100).Single();
        var spostata = r with { Concentrica = r.Concentrica with { InizioS = 1000 } };

        Assert.Null(RicostruzioneFasi.Dinamiche(campioni, [spostata], true, 100).Single().Salita);
        Assert.Null(RicostruzioneFasi.Dinamiche([], [r], true, 100).Single().Salita);
    }

    private sealed class Tolleranza(double t) : IEqualityComparer<double>
    {
        public bool Equals(double a, double b) => (double.IsNaN(a) && double.IsNaN(b)) || Math.Abs(a - b) <= t * Math.Max(1, Math.Abs(a));
        public int GetHashCode(double x) => 0;
    }
}
