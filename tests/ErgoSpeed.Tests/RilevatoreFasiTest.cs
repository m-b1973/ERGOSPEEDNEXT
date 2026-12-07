using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public class RilevatoreFasiTest
{
    private static readonly ParametriRilevamento Predefiniti = new();

    [Fact]
    public void SquatSintetico_TreDisceseETreSalite_TremolioIgnorato()
    {
        var segnale = ElaborazioneSegnale.Elabora(Traiettoria.Squat(3).Campioni());

        var fasi = RilevatoreFasi.Trova(segnale, Predefiniti);

        Assert.Equal(
            new[] { VersoFase.Eccentrica, VersoFase.Concentrica, VersoFase.Eccentrica,
                    VersoFase.Concentrica, VersoFase.Eccentrica, VersoFase.Concentrica },
            fasi.Select(f => f.Verso));
        foreach (var f in fasi)
        {
            double ampiezzaMm = Math.Abs(segnale.PosizioneM[f.Fine] - segnale.PosizioneM[f.Inizio]) * 1000;
            Assert.InRange(ampiezzaMm, 590, 605);
        }
    }

    [Fact]
    public void LePauseNonEntranoNelleFasi()
    {
        var segnale = ElaborazioneSegnale.Elabora(Traiettoria.Squat(1).Campioni());

        var fasi = RilevatoreFasi.Trova(segnale, Predefiniti);

        // la discesa parte a 0,5 s dopo mezzo secondo di fermo
        Assert.InRange(segnale.Tempo(fasi[0].Inizio), 0.48, 0.53);
        // la salita dura 0,6 s: la fase non deve includere le pause prima e dopo
        double durataSalita = (fasi[1].Fine - fasi[1].Inizio) / segnale.Fs;
        Assert.InRange(durataSalita, 0.55, 0.62);
    }

    [Fact]
    public void VersoInvertito_LaPrimaDiscesaDiventaConcentrica()
    {
        var segnale = ElaborazioneSegnale.Elabora(Traiettoria.Squat(1).Campioni());

        var fasi = RilevatoreFasi.Trova(segnale, Predefiniti with { ConcentricaVersoAlto = false });

        Assert.Equal(new[] { VersoFase.Concentrica, VersoFase.Eccentrica }, fasi.Select(f => f.Verso));
    }

    [Fact]
    public void SoloTremoliiEFermi_NessunaFase()
    {
        var traiettoria = new Traiettoria(400).Fermo(1).VaiA(405, 0.1).VaiA(400, 0.1).Fermo(1).VaiA(395, 0.2).Fermo(1);

        var fasi = RilevatoreFasi.Trova(ElaborazioneSegnale.Elabora(traiettoria.Campioni()), Predefiniti);

        Assert.Empty(fasi);
    }

    [Fact]
    public void SoloChiuse_EscludeLaFaseAncoraInCorso()
    {
        // taglio a 6,3 s: a metà della terza salita (6,0 → 6,6 s)
        var campioni = Traiettoria.Squat(3).Campioni().Where(c => c.TempoS < 6.3).ToList();
        var segnale = ElaborazioneSegnale.Elabora(campioni);

        var tutte = RilevatoreFasi.Trova(segnale, Predefiniti);
        var chiuse = RilevatoreFasi.Trova(segnale, Predefiniti, soloChiuse: true);

        Assert.Equal(6, tutte.Count);
        Assert.Equal(VersoFase.Concentrica, tutte[^1].Verso);
        Assert.Equal(5, chiuse.Count);
        Assert.Equal(VersoFase.Eccentrica, chiuse[^1].Verso);
    }

    [Fact]
    public void SegnaleVuoto_NessunaFase()
    {
        Assert.Empty(RilevatoreFasi.Trova(SegnaleFiltrato.Vuoto, Predefiniti));
    }
}
