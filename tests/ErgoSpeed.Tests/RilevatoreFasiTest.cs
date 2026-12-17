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

    [Theory]
    [InlineData(700, 0.3, 600)] // breve sosta: la discesa resta una sola
    [InlineData(700, 0.9, 400)] // sosta lunga: conta l'ultimo tratto
    [InlineData(0, 0.3, 600)]   // anche se la serie è stata avviata prima di alzarsi
    public void SostaAMetaDiscesa(double inizio, double sostaS, double attesa)
    {
        var campioni = new Traiettoria(inizio).Fermo(1).VaiA(700, 0.9).Fermo(1).VaiA(500, 0.5).Fermo(sostaS).VaiA(100, 0.8).Fermo(0.3).VaiA(700, 0.6).Fermo(1);

        var r = AnalisiSerie.Analizza(campioni.Campioni(), Predefiniti, 100)[^1];

        Assert.InRange(r.Eccentrica!.AmpiezzaMm, attesa - 5, attesa + 2);
    }

    [Theory]
    [InlineData(true, 1)]  // squat: alzarsi prima della prima discesa non è una ripetizione
    [InlineData(false, 2)] // stacco: ogni salita conta
    public void SalitaPrimaDellaPrimaDiscesa(bool iniziaConEccentrica, int attese)
    {
        var campioni = new Traiettoria(0).Fermo(1).VaiA(540, 1).Fermo(1).VaiA(30, 0.8).Fermo(0.3).VaiA(540, 0.6).Fermo(1);

        var ripetizioni = AnalisiSerie.Analizza(campioni.Campioni(),
            Predefiniti with { IniziaConEccentrica = iniziaConEccentrica }, 100);

        Assert.Equal(attese, ripetizioni.Count);
        Assert.Equal(1, ripetizioni[0].Numero);
        Assert.NotNull(ripetizioni[0].Eccentrica);
    }

    [Theory]
    [InlineData(600, 600)] // sale sulla sbarra e resta appeso
    [InlineData(800, 600)] // salta, poi si assesta più in basso
    public void Trazioni_LaSalitaAllaSbarraNonConta(double salto, double appeso)
    {
        var campioni = new Traiettoria(0).Fermo(1).VaiA(salto, 0.6).VaiA(appeso, 0.3).Fermo(2)
            .VaiA(1100, 0.9).Fermo(0.2).VaiA(600, 1).Fermo(0.3).VaiA(1100, 0.9).Fermo(0.2).VaiA(600, 1).Fermo(1);

        var r = AnalisiSerie.Analizza(campioni.Campioni(), Predefiniti with { IniziaConEccentrica = false }, 100);

        Assert.Equal(2, r.Count);
        Assert.All(r, x => Assert.InRange(x.Concentrica.AmpiezzaMm, 490, 502));
    }

    [Fact]
    public void Trazioni_SerieAvviataDaAppesi_LaPrimaConta()
    {
        var campioni = new Traiettoria(600).Fermo(1).VaiA(1100, 0.9).Fermo(1.5).VaiA(600, 1).Fermo(2).VaiA(1100, 0.9)
            .Fermo(0.2).VaiA(600, 1).Fermo(1);

        Assert.Equal(2, AnalisiSerie.Analizza(campioni.Campioni(), Predefiniti with { IniziaConEccentrica = false }, 100).Count);
    }

    [Fact]
    public void SostaInPiediDopoUnSalto_LaDiscesaCominciaDaLi()
    {
        var campioni = new Traiettoria(500).Fermo(1).VaiA(0, 0.8).Fermo(0.2).VaiA(950, 0.6).VaiA(500, 0.4).Fermo(0.3)
            .VaiA(0, 0.8).Fermo(0.2).VaiA(950, 0.6).Fermo(1);

        var ripetizioni = AnalisiSerie.Analizza(campioni.Campioni(), Predefiniti, 100);

        Assert.Equal(2, ripetizioni.Count);
        Assert.InRange(ripetizioni[1].Eccentrica!.AmpiezzaMm, 490, 502);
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
