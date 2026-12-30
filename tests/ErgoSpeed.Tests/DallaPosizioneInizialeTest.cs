using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

/// <summary>In piedi a 700 mm, fondo a 100: si scende di 600.</summary>
public sealed class DallaPosizioneInizialeTest
{
    private const double Tolleranza = 8;

    private static IReadOnlyList<Ripetizione> Analizza(List<Campione> campioni, bool iniziaInDiscesa = true) =>
        AnalisiSerie.Analizza(campioni, new ParametriRilevamento { IniziaConEccentrica = iniziaInDiscesa }, 100);

    internal static List<Campione> Salti() => new Traiettoria(700).Fermo(0.5)
        .VaiA(100, 0.8).VaiA(950, 0.6).VaiA(100, 0.9).VaiA(950, 0.6).VaiA(700, 0.3).Fermo(0.5).Campioni();

    [Fact]
    public void Squat_InizialeUgualeAlTotale_NienteOltreLaPartenza()
    {
        foreach (var r in Analizza(Traiettoria.Squat(3).Campioni()))
        {
            Assert.Equal(600, r.EccentricoDaInizialeMm, Tolleranza);
            Assert.Equal(0, r.EccentricoParzialeMm, Tolleranza);
            Assert.Equal(0, r.ConcentricoOltreInizialeMm, Tolleranza);
        }
    }

    [Fact]
    public void SaltiConsecutivi_ProfonditaCostante_IlVoloStaNelParzialeDellaDiscesaDopo()
    {
        var r = Analizza(Salti());

        Assert.Equal(2, r.Count);
        Assert.Equal(600, r[0].EccentricoDaInizialeMm, Tolleranza);
        Assert.Equal(0, r[0].EccentricoParzialeMm, Tolleranza);
        Assert.Equal(600, r[1].EccentricoDaInizialeMm, Tolleranza);
        Assert.Equal(850, r[1].Eccentrica!.AmpiezzaMm, Tolleranza);
        Assert.Equal(250, r[1].EccentricoParzialeMm, Tolleranza);
        Assert.All(r, x => Assert.Equal(250, x.ConcentricoOltreInizialeMm, Tolleranza));
    }

    [Fact]
    public void RisalitaIncompleta_ParzialeNegativo()
    {
        var r = Analizza(new Traiettoria(700).Fermo(0.5).VaiA(100, 0.8).VaiA(600, 0.6).Fermo(0.5).VaiA(100, 0.8).VaiA(700, 0.6)
            .Fermo(0.5).Campioni());

        Assert.Equal(-100, r[0].ConcentricoOltreInizialeMm, Tolleranza);
        Assert.Equal(-100, r[1].EccentricoParzialeMm, Tolleranza);
        Assert.Equal(600, r[1].EccentricoDaInizialeMm, Tolleranza);
    }

    [Fact]
    public void EserciziCheInizianoInSalita_SoloIlTotale()
    {
        var r = Analizza(new Traiettoria(100).Fermo(0.5).VaiA(700, 0.6).Fermo(0.3).VaiA(100, 0.8).Fermo(0.5).Campioni(), iniziaInDiscesa: false);

        Assert.Equal(600, r.Single().Eccentrica!.AmpiezzaMm, Tolleranza);
        Assert.True(double.IsNaN(r[0].EccentricoDaInizialeMm) && double.IsNaN(r[0].EccentricoParzialeMm)
                    && double.IsNaN(r[0].ConcentricoOltreInizialeMm));
    }

    [Fact]
    public void ConcentricaVersoIlBasso_StessiValori()
    {
        var capovolti = Salti().Select(c => new Campione(c.TempoS, 2000 - c.PosizioneMm)).ToList();
        var r = AnalisiSerie.Analizza(capovolti, new ParametriRilevamento { ConcentricaVersoAlto = false }, 100);

        Assert.Equal(600, r[1].EccentricoDaInizialeMm, Tolleranza);
        Assert.Equal(250, r[1].ConcentricoOltreInizialeMm, Tolleranza);
    }

    [Fact]
    public void FondoRaggiuntoLentamente_ProfonditaETotaleFinoAlPuntoPiuBasso()
    {
        // gli ultimi 20 mm a meno di 0,05 m/s: la fase di discesa finisce prima, il punto più basso no
        var r = Analizza(new Traiettoria(700).Fermo(0.5).VaiA(100, 0.8).VaiA(80, 0.8).VaiA(700, 0.6).Fermo(0.5).Campioni()).Single();

        Assert.InRange(r.EccentricoDaInizialeMm, 613, 622);
        Assert.Equal(r.EccentricoDaInizialeMm, r.Eccentrica!.AmpiezzaMm, 3);
        Assert.Equal(0, r.EccentricoParzialeMm, 3);
    }

    /// <summary>Salto singolo: dall'apice si ammortizza di 130 mm sotto la posizione iniziale e ci si rialza.</summary>
    internal static Traiettoria SaltoSingolo(Traiettoria t) =>
        t.VaiA(400, 0.8).VaiA(950, 0.6).VaiA(570, 0.35).VaiA(700, 0.35).Fermo(0.8);

    [Fact]
    public void SaltiSingoli_LAtterraggioNonEUnaRipetizione()
    {
        var esito = AnalisiSerie.AnalizzaTutto(SaltoSingolo(SaltoSingolo(new Traiettoria(700).Fermo(0.5))).Campioni(),
            new ParametriRilevamento(), 100);

        Assert.Equal([1, 2], esito.Ripetizioni.Select(r => r.Numero));
        Assert.All(esito.Ripetizioni, r => Assert.Equal(300, r.EccentricoDaInizialeMm, Tolleranza));
        Assert.Equal(2, esito.Atterraggi.Count);
        Assert.Equal(1.9, esito.Atterraggi[0].InizioS, 0.1);
        Assert.Equal(2.6, esito.Atterraggi[0].FineS, 0.1);
    }

    [Fact]
    public void AtterraggioProfondoQuantoIlSalto_NonERipetizione()
    {
        var esito = AnalisiSerie.AnalizzaTutto(new Traiettoria(700).Fermo(0.5).VaiA(400, 0.8).VaiA(950, 0.6).VaiA(410, 0.9).VaiA(700, 0.9)
            .Fermo(0.5).Campioni(), new ParametriRilevamento(), 100);

        // seduta del 27/12/2026: con carichi pesanti si ammortizza anche al 100% della profondità del salto
        Assert.Single(esito.Ripetizioni);
        Assert.Single(esito.Atterraggi);
    }

    [Fact]
    public void DiscesaDallAltoDopoUnaSalitaLenta_ERipetizione()
    {
        // non è un salto: si sale di 250 mm oltre la partenza a meno di 1 m/s, senza volo
        var esito = AnalisiSerie.AnalizzaTutto(new Traiettoria(700).Fermo(0.5).VaiA(400, 0.8).VaiA(950, 2).VaiA(410, 1.5).VaiA(700, 1.2)
            .Fermo(0.5).Campioni(), new ParametriRilevamento(), 100);

        Assert.Equal(2, esito.Ripetizioni.Count);
        Assert.Empty(esito.Atterraggi);
    }

    [Fact]
    public void RimbalziPocoProfondiMaConSalto_SonoRipetizioni()
    {
        var esito = AnalisiSerie.AnalizzaTutto(new Traiettoria(700).Fermo(0.5).VaiA(100, 0.8).VaiA(950, 0.6).VaiA(550, 0.4).VaiA(950, 0.4)
            .VaiA(700, 0.3).Fermo(0.5).Campioni(), new ParametriRilevamento(), 100);

        Assert.Equal(2, esito.Ripetizioni.Count);
    }

    [Fact]
    public void SquatPocoProfondoSenzaSaltoPrima_ERipetizione()
    {
        var r = Analizza(new Traiettoria(700).Fermo(0.5).VaiA(100, 0.8).VaiA(700, 0.6).Fermo(0.5).VaiA(550, 0.5).VaiA(700, 0.5)
            .Fermo(0.5).Campioni());

        Assert.Equal(2, r.Count);
    }

    [Fact]
    public void SerieArchiviata_RicostruitaConGliStessiValori()
    {
        var campioni = Salti();
        var r = Analizza(campioni);

        var ricostruite = RicostruzioneFasi.DallaPosizioneIniziale(campioni, r, concentricaVersoAlto: true, iniziaConEccentrica: true);

        Assert.Equal(r.Select(x => (x.EccentricoDaInizialeMm, x.ConcentricoOltreInizialeMm, x.Eccentrica!.AmpiezzaMm)), ricostruite);
        Assert.All(RicostruzioneFasi.DallaPosizioneIniziale([], r, true, true), x => Assert.True(double.IsNaN(x.Discesa)));
    }

    private static readonly ParametriRilevamento Minimo300 = new() { AmpiezzaMinimaMm = 300 };

    [Fact]
    public void DiscesaPocoSottoIlMinimo_SalitaSopra_LaRipetizioneRestaIntera()
    {
        // prova del 25/12/2026: minimo a 300 mm, si scendeva di 260-295 e si saliva un po' di più, sulle punte
        var r = AnalisiSerie.Analizza(new Traiettoria(700).Fermo(0.5).VaiA(420, 0.8).VaiA(770, 0.5).VaiA(700, 0.4).Fermo(0.5)
            .VaiA(420, 0.8).VaiA(770, 0.5).VaiA(700, 0.4).Fermo(0.5).Campioni(), Minimo300, 100);

        Assert.Equal(2, r.Count);
        Assert.All(r, x => Assert.Equal(280, x.EccentricoDaInizialeMm, Tolleranza));
        Assert.All(r, x => Assert.Equal(280, x.Eccentrica!.AmpiezzaMm, Tolleranza));
    }

    [Fact]
    public void SaltiConDiscesaSottoIlMinimo_LaDiscesaNonEQuellaDellAtterraggioPrecedente()
    {
        // si atterra 80 mm sotto la partenza (320 dall'apice, sopra il minimo), ci si rialza e si riparte
        var r = AnalisiSerie.Analizza(new Traiettoria(700).Fermo(0.5).VaiA(430, 0.7).VaiA(940, 0.5).VaiA(620, 0.3).VaiA(700, 0.3)
            .Fermo(1).VaiA(430, 0.7).VaiA(940, 0.5).VaiA(620, 0.3).VaiA(700, 0.3).Fermo(1).Campioni(), Minimo300, 100);

        Assert.Equal(2, r.Count);
        Assert.All(r, x => Assert.Equal(270, x.Eccentrica!.AmpiezzaMm, Tolleranza));
        Assert.All(r, x => Assert.Equal(270, x.EccentricoDaInizialeMm, Tolleranza));
    }

    [Fact]
    public void RipetizioniSottoIlMinimo_NonContanoMaSiSegnalano()
    {
        var esito = AnalisiSerie.AnalizzaTutto(new Traiettoria(700).Fermo(0.5).VaiA(420, 0.8).VaiA(700, 0.6).Fermo(0.5)
            .VaiA(300, 0.8).VaiA(700, 0.6).Fermo(0.5).Campioni(), Minimo300, 100);

        var r = Assert.Single(esito.Ripetizioni);
        Assert.Equal(1, r.Numero);
        Assert.Equal(400, r.EccentricoDaInizialeMm, Tolleranza);
        var (inizio, fine) = Assert.Single(esito.SottoMinimo);
        Assert.Equal(0.5, inizio, 0.15);
        Assert.Equal(1.9, fine, 0.15);
    }

    [Fact]
    public void Trazioni_AggiustamentoSottoIlMinimo_NonDiventaLaSalitaAllaSbarra()
    {
        var esito = AnalisiSerie.AnalizzaTutto(new Traiettoria(0).Fermo(0.5).VaiA(150, 0.4).Fermo(0.4).VaiA(700, 0.7).Fermo(2)
            .VaiA(1200, 0.9).Fermo(0.3).VaiA(700, 1).Fermo(0.5).Campioni(), Minimo300 with { IniziaConEccentrica = false }, 100);

        Assert.Equal(500, Assert.Single(esito.Ripetizioni).Concentrica.AmpiezzaMm, Tolleranza);
    }
}
