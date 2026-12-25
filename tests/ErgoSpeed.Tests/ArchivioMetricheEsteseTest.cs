using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Tests.Supporto;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.Tests;

public sealed class ArchivioMetricheEsteseTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();

    public void Dispose() => _db.Dispose();

    private long SalvaSquat(int ripetizioni = 2)
    {
        long atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        long sessione = _db.Archivio.CreaSessione(atleta, new DateTime(2026, 12, 1), 80, TipoSessione.Allenamento);
        var esercizio = _db.Esercizio("Squat");
        var campioni = Traiettoria.Squat(ripetizioni).Campioni();
        double massaSistema = 60 + esercizio.QuotaMassaCorporea * 80;
        var misure = AnalisiSerie.Analizza(campioni, new ParametriRilevamento(), massaSistema);
        return _db.Archivio.SalvaSerie(new SerieDaSalvare(sessione, esercizio.Id, 60, StatoSerie.Completa, "serie", 0.1,
            MetricaPrincipale.Mpv, campioni, misure.Select(m => new RipetizioneArchiviata(m, false, 0)).ToList()));
    }

    private void Esegui(string sql)
    {
        using var c = new SqliteConnection($"Data Source={_db.Archivio.PercorsoDb};Pooling=False");
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private const string TogliMigrazione8 =
        "ALTER TABLE Ripetizione DROP COLUMN EccDaInizialeMm; ALTER TABLE Ripetizione DROP COLUMN ConOltreInizialeMm; " + TogliMigrazione11;

    internal const string TogliMigrazione13 = "ALTER TABLE Ripetizione DROP COLUMN ConAnticipoInversioneS; DROP TABLE VideoSerie; ALTER TABLE Serie DROP COLUMN RegistrataIl; ";

    /// <summary>Le colonne delle migrazioni da 11 a 13: da togliere quando si torna a una versione precedente.</summary>
    internal const string TogliMigrazione11 = "ALTER TABLE Serie DROP COLUMN Correzioni; ALTER TABLE Serie DROP COLUMN DivisaDa; " +
        "ALTER TABLE ProfiloCaricoVelocita DROP COLUMN ProfonditaMinMm; ALTER TABLE ProfiloCaricoVelocita DROP COLUMN ProfonditaMaxMm; " + TogliMigrazione13;

    [Fact]
    public void DallaPosizioneIniziale_SalvateRilette_ERicalcolateNelleSerieVecchie()
    {
        long id = SalvaSquat();
        var originale = _db.Archivio.LeggiSerie(id).Ripetizioni[1].Misure;
        Assert.Equal(600, originale.EccentricoDaInizialeMm, 8.0);
        Assert.Equal(0, originale.ConcentricoOltreInizialeMm, 8.0);
        Esegui(TogliMigrazione8 + "PRAGMA user_version = 7"); // come una serie salvata con la 1.0.11

        _db.Archivio.Inizializza();

        var ricalcolata = _db.Archivio.LeggiSerie(id).Ripetizioni[1].Misure;
        Assert.Equal(originale.EccentricoDaInizialeMm, ricalcolata.EccentricoDaInizialeMm, 6);
        Assert.Equal(originale.ConcentricoOltreInizialeMm, ricalcolata.ConcentricoOltreInizialeMm, 6);
        Assert.Equal(0, _db.Archivio.RicalcolaMetricheEstese());
    }

    [Fact]
    public void Migrazione9_AggiornaLoSpostamentoEccentricoTotale_LeSerieSenzaCampioniNo()
    {
        long id = SalvaSquat();
        double atteso = _db.Archivio.LeggiSerie(id).Ripetizioni[1].Misure.Eccentrica!.AmpiezzaMm;
        long sessione = _db.Archivio.LeggiSerie(id).SessioneId;
        long importata = _db.Archivio.SalvaSerie(new SerieDaSalvare(sessione, _db.Esercizio("Squat").Id, 60, StatoSerie.Completa,
            "importato", 0.1, MetricaPrincipale.VelocitaMedia, [], [new RipetizioneArchiviata(DatiReportProva.Rip(1, 0.9, 0.8), false, null)]));
        double diPrima = _db.Archivio.LeggiSerie(importata).Ripetizioni[0].Misure.Eccentrica!.AmpiezzaMm;
        Esegui($"UPDATE Ripetizione SET EccAmpiezzaMm = EccAmpiezzaMm - 11 WHERE SerieId = {id}; {TogliMigrazione11}PRAGMA user_version = 8");

        _db.Archivio.Inizializza();

        Assert.Equal(atteso, _db.Archivio.LeggiSerie(id).Ripetizioni[1].Misure.Eccentrica!.AmpiezzaMm, 6);
        Assert.Equal(diPrima, _db.Archivio.LeggiSerie(importata).Ripetizioni[0].Misure.Eccentrica!.AmpiezzaMm);
    }

    [Fact]
    public void SerieNuova_SalvaERileggeLeMetricheEstese()
    {
        long id = SalvaSquat();

        var letta = _db.Archivio.LeggiSerie(id).Ripetizioni[0].Misure;

        Assert.NotNull(letta.DinamicaConcentrica);
        Assert.True(letta.DinamicaConcentrica!.LavoroJ > 0);
        Assert.True(letta.DinamicaEccentrica!.RfdNs > 0); // RFD di frenata
    }

    [Fact]
    public void Migrazione6_RicalcolaLeSerieConCampioni_PerRfdDiFrenataEControllo()
    {
        long id = SalvaSquat();
        var originale = _db.Archivio.LeggiSerie(id).Ripetizioni[1].Misure;
        // come una serie salvata con la 1.0.4: RFD di frenata mai calcolata, metriche già segnate come fatte
        Esegui("UPDATE Ripetizione SET EccRfdNs = NULL; DROP TABLE ObiettivoProfondita; " + TogliMigrazione8 + "PRAGMA user_version = 5");

        _db.Archivio.Inizializza();

        var ricalcolata = _db.Archivio.LeggiSerie(id).Ripetizioni[1].Misure;
        Assert.Equal(originale.DinamicaEccentrica!.RfdNs, ricalcolata.DinamicaEccentrica!.RfdNs, 6);
        Assert.Equal(originale.DinamicaConcentrica!.LavoroJ, ricalcolata.DinamicaConcentrica!.LavoroJ, 6);
        Assert.Equal(0, _db.Archivio.RicalcolaMetricheEstese());
    }

    [Fact]
    public void Migrazione10_RicalcolaLRfdDiFrenataDelleSerieGiaSalvate()
    {
        long id = SalvaSquat();
        double attesa = _db.Archivio.LeggiSerie(id).Ripetizioni[1].Misure.DinamicaEccentrica!.RfdNs;
        Esegui("UPDATE Ripetizione SET EccRfdNs = 71; " + TogliMigrazione11 + "PRAGMA user_version = 9"); // valore di una versione precedente

        _db.Archivio.Inizializza();

        Assert.Equal(attesa, _db.Archivio.LeggiSerie(id).Ripetizioni[1].Misure.DinamicaEccentrica!.RfdNs, 6);
    }

    [Fact]
    public void SerieVecchia_RicalcolataAllAvvio_UnaSolaVolta()
    {
        long id = SalvaSquat();
        var originale = _db.Archivio.LeggiSerie(id).Ripetizioni[1].Misure.DinamicaConcentrica!;
        Esegui("UPDATE Ripetizione SET DinamicaCalcolata = 0, ConLavoroJ = NULL");

        Assert.Null(_db.Archivio.LeggiSerie(id).Ripetizioni[1].Misure.DinamicaConcentrica);
        _db.Archivio.Inizializza();

        var ricalcolata = _db.Archivio.LeggiSerie(id).Ripetizioni[1].Misure.DinamicaConcentrica!;
        Assert.Equal(originale.LavoroJ, ricalcolata.LavoroJ, 6);
        Assert.Equal(0, _db.Archivio.RicalcolaMetricheEstese());
    }

    [Fact]
    public void SerieSenzaCampioni_ResteSenzaMetricheEDAvvioNonFallisce()
    {
        long atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        long sessione = _db.Archivio.CreaSessione(atleta, new DateTime(2026, 12, 1), 80, TipoSessione.Allenamento);
        var r = DatiReportProva.RipDaRiepilogo(1, 0.8);
        long id = _db.Archivio.SalvaSerie(new SerieDaSalvare(sessione, _db.Esercizio("Squat").Id, 60, StatoSerie.Completa,
            "importato", 0.1, MetricaPrincipale.VelocitaMedia, [], [new RipetizioneArchiviata(r, false, null)]));
        Esegui("UPDATE Ripetizione SET DinamicaCalcolata = 0");

        _db.Archivio.Inizializza();

        Assert.Null(_db.Archivio.LeggiSerie(id).Ripetizioni[0].Misure.DinamicaConcentrica);
        Assert.Equal(0, _db.Archivio.RicalcolaMetricheEstese());
    }

    [Fact]
    public void CampioniIllegibili_AvvioNonFallisce_SerieSegnataSenzaMetriche()
    {
        long rovinata = SalvaSquat();
        long buona = SalvaSquat();
        Esegui("UPDATE Ripetizione SET DinamicaCalcolata = 0, ConLavoroJ = NULL");
        Esegui($"UPDATE CampioniSerie SET Dati = X'FF00' WHERE SerieId = {rovinata}");

        _db.Archivio.Inizializza();

        Assert.NotNull(_db.Archivio.LeggiSerie(buona).Ripetizioni[0].Misure.DinamicaConcentrica);
        Assert.Null(_db.Archivio.LeggiSerie(rovinata, conCampioni: false).Ripetizioni[0].Misure.DinamicaConcentrica);
        Assert.Equal(0, _db.Archivio.RicalcolaMetricheEstese());
    }
}
