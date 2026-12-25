using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Tests.Supporto;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.Tests;

/// <summary>
/// Nei salti la salita finisce allo stacco, quando la forza a terra arriva a zero (a = −g). Nei salti di prova (850 mm in
/// 0,6 s, andamento a coseno) succede dopo 0,49 s e 783 mm.
/// </summary>
public sealed class StaccoTest
{
    private static IReadOnlyList<Ripetizione> Analizza(List<Campione> campioni) =>
        AnalisiSerie.Analizza(campioni, new ParametriRilevamento(), 100);

    [Fact]
    public void Salto_LaSalitaFinisceAlloStacco()
    {
        Assert.All(Analizza(DallaPosizioneInizialeTest.Salti()), r =>
        {
            Assert.InRange(r.Concentrica.DurataS, 0.44, 0.52);
            Assert.Equal(783, r.Concentrica.AmpiezzaMm, 25.0);
            Assert.Equal(1, r.Propulsiva.PercentualePropulsiva);
            Assert.Equal(r.Propulsiva.MpvMs, r.Concentrica.VelocitaMediaMs, 0.005);
        });
    }

    [Fact]
    public void Salto_LAltezzaRestaMisurataFinoAlPuntoPiuAlto() =>
        Assert.All(Analizza(DallaPosizioneInizialeTest.Salti()), r => Assert.Equal(250, r.ConcentricoOltreInizialeMm, 8.0));

    [Fact]
    public void SquatVeloceConFrenataFinale_LaSalitaRestaIntera()
    {
        // 600 mm in 0,45 s: si frena prima della fine, ma si torna solo alla posizione iniziale
        var r = Analizza(new Traiettoria(700).Fermo(0.5).VaiA(100, 0.8).VaiA(700, 0.45).Fermo(0.5).Campioni()).Single();

        Assert.True(r.Propulsiva.PercentualePropulsiva < 1);
        Assert.Equal(600, r.Concentrica.AmpiezzaMm, 10.0);
    }

    [Fact]
    public void SalitaLentaOltreLaPosizioneIniziale_NonEUnSalto()
    {
        var r = Analizza(new Traiettoria(700).Fermo(0.5).VaiA(100, 0.8).VaiA(950, 1.5).Fermo(0.5).Campioni()).Single();

        Assert.Equal(850, r.Concentrica.AmpiezzaMm, 10.0);
    }

    [Fact]
    public void ConcentricaVersoIlBasso_StessoStacco()
    {
        var dritto = Analizza(DallaPosizioneInizialeTest.Salti());
        var capovolto = AnalisiSerie.Analizza(
            DallaPosizioneInizialeTest.Salti().Select(c => new Campione(c.TempoS, 2000 - c.PosizioneMm)).ToList(),
            new ParametriRilevamento { ConcentricaVersoAlto = false }, 100);

        Assert.Equal(dritto.Select(r => r.Concentrica.AmpiezzaMm), capovolto.Select(r => r.Concentrica.AmpiezzaMm), (a, b) => Math.Abs(a - b) < 0.5);
    }

    [Fact]
    public void SerieSalvataPrima_AllAvvioLaSalitaVieneAccorciataAlloStacco()
    {
        using var db = new DatabaseTemporaneo();
        var esercizio = db.Esercizio("Squat");
        long atleta = db.Archivio.CreaAtleta("Mario", "Rossi");
        long sessione = db.Archivio.CreaSessione(atleta, new DateTime(2026, 12, 1), 100, TipoSessione.Allenamento);
        var campioni = DallaPosizioneInizialeTest.Salti();
        long id = db.Archivio.SalvaSerie(new SerieDaSalvare(sessione, esercizio.Id, 0, StatoSerie.Completa, "serie", 0.1,
            MetricaPrincipale.Mpv, campioni, Analizza(campioni).Select(m => new RipetizioneArchiviata(m, false, 0)).ToList()));
        var attese = db.Archivio.LeggiSerie(id).Ripetizioni.Select(r => r.Misure).ToList();
        // com'era nella 1.0.13: la salita arrivava vicino al punto più alto
        using (var c = new SqliteConnection($"Data Source={db.Archivio.PercorsoDb};Pooling=False"))
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "UPDATE Ripetizione SET ConDurataS = ConDurataS + 0.08, ConAmpiezzaMm = 848, ConVelocitaMediaMs = 1.5, " +
                              "PropPercentuale = 0.85; " + ArchivioMetricheEsteseTest.TogliMigrazione11 + "PRAGMA user_version = 9";
            cmd.ExecuteNonQuery();
        }

        db.Archivio.Inizializza();

        var lette = db.Archivio.LeggiSerie(id).Ripetizioni.Select(r => r.Misure).ToList();
        for (int i = 0; i < attese.Count; i++)
        {
            Assert.Equal(attese[i].Concentrica.DurataS, lette[i].Concentrica.DurataS, 6);
            Assert.Equal(attese[i].Concentrica.AmpiezzaMm, lette[i].Concentrica.AmpiezzaMm, 6);
            Assert.Equal(attese[i].Concentrica.VelocitaMediaMs, lette[i].Concentrica.VelocitaMediaMs, 6);
            Assert.Equal(1, lette[i].Propulsiva.PercentualePropulsiva, 6);
            Assert.Equal(attese[i].ConcentricoOltreInizialeMm, lette[i].ConcentricoOltreInizialeMm, 6);
            Assert.Equal(attese[i].DinamicaConcentrica!.LavoroJ, lette[i].DinamicaConcentrica!.LavoroJ, 6);
        }
    }

    [Fact]
    public void SquatVeloceSullePunte_107mmOltreLaPartenza_NonEUnSalto()
    {
        // come la ripetizione sulle punte più alta della prova del 25/12/2026; i salti più bassi in archivio superano 135 mm
        var r = Analizza(new Traiettoria(700).Fermo(0.5).VaiA(430, 0.8).VaiA(807, 0.35).VaiA(700, 0.45).Fermo(0.5).Campioni()).Single();

        Assert.Equal(107, r.ConcentricoOltreInizialeMm, 5.0);
        Assert.Equal(377, r.Concentrica.AmpiezzaMm, 8.0);
    }
}
