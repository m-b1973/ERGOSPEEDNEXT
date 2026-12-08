using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Tests.Supporto;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.Tests;

public sealed class ArchivioStoricoTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();

    private Archivio Archivio => _db.Archivio;

    public void Dispose() => _db.Dispose();

    private Atleta Atleta(string nome, string cognome, string? squadra = null)
    {
        long id = Archivio.CreaAtleta(nome, cognome, squadra);
        return Archivio.Atleti().Single(a => a.Id == id);
    }

    private long Serie(long sessione, string esercizio, double carico, int ripetizioni = 3, int escluse = 0,
        OrigineSerie origine = OrigineSerie.Acquisita, string? file = null)
    {
        var campioni = Traiettoria.Squat(ripetizioni).Campioni();
        var misure = AnalisiSerie.Analizza(campioni, new ParametriRilevamento(), carico + 80);
        var archiviate = misure.Select((m, i) => new RipetizioneArchiviata(m, i < escluse, i < escluse ? null : 0.0)).ToList();
        return Archivio.SalvaSerie(new SerieDaSalvare(sessione, _db.Esercizio(esercizio).Id, carico, StatoSerie.Completa,
            "serie", 0.10, MetricaPrincipale.Mpv, campioni, archiviate, origine, file));
    }

    [Fact]
    public void Migrazione_DaVersione1_ConservaIDatiEAggiungeLOrigine()
    {
        string percorso = Path.Combine(_db.Cartella, "vecchio.db");
        using (var c = new SqliteConnection($"Data Source={percorso};Pooling=False"))
        {
            c.Open();
            Migrazioni.Applica(c, finoA: 1);
            using var cmd = c.CreateCommand();
            cmd.CommandText =
                "INSERT INTO Atleta (Id, Nome, Cognome) VALUES (1, 'Mario', 'Rossi');" +
                "INSERT INTO Sessione (Id, AtletaId, DataOra, MassaCorporeaKg, Tipo) VALUES (1, 1, '2026-11-01T10:00:00', 80, 0);" +
                "INSERT INTO Serie (Id, SessioneId, EsercizioId, CaricoKg, Ordine, Stato, Riferimento, SogliaUsata, Metrica) " +
                "VALUES (1, 1, 1, 100, 1, 0, 'serie', 0.1, 0);";
            cmd.ExecuteNonQuery();
        }

        var archivio = new Archivio(percorso);
        archivio.Inizializza();

        var serie = archivio.LeggiSerie(1);
        Assert.Equal(OrigineSerie.Acquisita, serie.Origine);
        Assert.Empty(serie.Campioni);
        Assert.Equal("Mario Rossi", archivio.Sessioni(new FiltroSessioni()).Single().NomeAtleta);
        using var verifica = new SqliteConnection($"Data Source={percorso};Pooling=False");
        verifica.Open();
        Assert.Equal(Migrazioni.VersioneCorrente, Migrazioni.Versione(verifica));
    }

    [Fact]
    public void AggiornaAtleta_DatiSalvati_NomeVuotoRifiutato()
    {
        var mario = Atleta("Mario", "Rossi");

        Archivio.AggiornaAtleta(mario with { Squadra = "Seniores", DataNascita = new DateOnly(2000, 1, 2), Note = "destro" });

        var letto = Archivio.Atleti().Single();
        Assert.Equal(("Seniores", new DateOnly(2000, 1, 2), "destro"), (letto.Squadra, letto.DataNascita, letto.Note));
        Assert.Throws<ArgumentException>(() => Archivio.AggiornaAtleta(mario with { Nome = " " }));
    }

    [Fact]
    public void EliminaAtleta_CancellaSessioniSerieEMassa()
    {
        var mario = Atleta("Mario", "Rossi");
        var anna = Atleta("Anna", "Bianchi");
        long sessione = Archivio.CreaSessione(mario.Id, DateTime.Now, 80);
        long serie = Serie(sessione, "Squat", 100);
        Archivio.CreaSessione(anna.Id, DateTime.Now, 60);

        Archivio.EliminaAtleta(mario.Id);

        Assert.Equal(new[] { "Anna Bianchi" }, Archivio.Atleti().Select(a => a.NomeCompleto));
        Assert.Single(Archivio.Sessioni(new FiltroSessioni()));
        Assert.Throws<KeyNotFoundException>(() => Archivio.LeggiSerie(serie));
        Assert.Empty(Archivio.StoricoMassa(mario.Id));
    }

    [Fact]
    public void Squadre_DistinteOrdinateSenzaVuote()
    {
        Atleta("A", "A", "Juniores");
        Atleta("B", "B", "Seniores");
        Atleta("C", "C", "Juniores");
        Atleta("D", "D");

        Assert.Equal(new[] { "Juniores", "Seniores" }, Archivio.Squadre());
    }

    [Fact]
    public void StoricoMassa_DallaPiuRecente()
    {
        var mario = Atleta("Mario", "Rossi");
        Archivio.RegistraMassaCorporea(mario.Id, new DateTime(2026, 10, 1), 80);
        Archivio.RegistraMassaCorporea(mario.Id, new DateTime(2026, 12, 1), 82);

        Assert.Equal(new[] { 82.0, 80.0 }, Archivio.StoricoMassa(mario.Id).Select(m => m.Kg));
        Assert.Equal(new DateTime(2026, 12, 1), Archivio.StoricoMassa(mario.Id)[0].Data);
    }

    [Fact]
    public void Sessioni_FiltratePerAtletaEsercizioEPeriodo()
    {
        var mario = Atleta("Mario", "Rossi");
        var anna = Atleta("Anna", "Bianchi");
        long s1 = Archivio.CreaSessione(mario.Id, new DateTime(2026, 11, 1, 18, 0, 0), 80);
        Serie(s1, "Squat", 100);
        Serie(s1, "Panca piana", 60);
        long s2 = Archivio.CreaSessione(mario.Id, new DateTime(2026, 11, 15, 9, 0, 0), 81);
        Serie(s2, "Squat", 110, origine: OrigineSerie.ImportataGrezza, file: "C:\\vecchi\\a.csv");
        long s3 = Archivio.CreaSessione(anna.Id, new DateTime(2026, 11, 15, 23, 59, 0), 60);
        Serie(s3, "Panca piana", 40);

        var tutte = Archivio.Sessioni(new FiltroSessioni());
        Assert.Equal(new[] { s3, s2, s1 }, tutte.Select(s => s.Id));
        var prima = tutte.Single(s => s.Id == s1);
        Assert.Equal(("Mario Rossi", 2, "Panca piana, Squat", false, 80.0),
            (prima.NomeAtleta, prima.NumeroSerie, prima.Esercizi, prima.Importata, prima.MassaCorporeaKg));
        Assert.True(tutte.Single(s => s.Id == s2).Importata);

        Assert.Equal(new[] { s2, s1 }, Archivio.Sessioni(new FiltroSessioni(AtletaId: mario.Id)).Select(s => s.Id));
        Assert.Equal(new[] { s3, s1 },
            Archivio.Sessioni(new FiltroSessioni(EsercizioId: _db.Esercizio("Panca piana").Id)).Select(s => s.Id));
        Assert.Equal(new[] { s3, s2 },
            Archivio.Sessioni(new FiltroSessioni(Da: new DateTime(2026, 11, 15), A: new DateTime(2026, 11, 15))).Select(s => s.Id));
        Assert.Equal(new[] { s3 }, Archivio.Sessioni(new FiltroSessioni(), limite: 1).Select(s => s.Id));
    }

    [Fact]
    public void SerieDellaSessione_RipetizioniValideEMiglioreSenzaLeEscluse()
    {
        var mario = Atleta("Mario", "Rossi");
        long sessione = Archivio.CreaSessione(mario.Id, DateTime.Now, 80);
        long prima = Serie(sessione, "Squat", 100, ripetizioni: 3, escluse: 1);
        Serie(sessione, "Panca piana", 60, ripetizioni: 2);

        var serie = Archivio.SerieDellaSessione(sessione);

        Assert.Equal(new[] { 1, 2 }, serie.Select(s => s.Ordine));
        Assert.Equal(("Squat", 100.0, 2, StatoSerie.Completa, OrigineSerie.Acquisita),
            (serie[0].NomeEsercizio, serie[0].CaricoKg, serie[0].RipetizioniValide, serie[0].Stato, serie[0].Origine));
        double atteso = Archivio.LeggiSerie(prima).Ripetizioni.Where(r => !r.Esclusa).Max(r => r.Misure.Propulsiva.MpvMs);
        Assert.Equal(atteso, serie[0].Migliore!.Value, 9);
    }

    [Fact]
    public void NoteEdEliminazioneDellaSessione()
    {
        var mario = Atleta("Mario", "Rossi");
        long sessione = Archivio.CreaSessione(mario.Id, DateTime.Now, 80);
        long serie = Serie(sessione, "Squat", 100);

        Archivio.AggiornaNoteSessione(sessione, "  ginocchio dolente ");
        Assert.Equal("ginocchio dolente", Archivio.Sessioni(new FiltroSessioni()).Single().Note);
        Archivio.AggiornaNoteSessione(sessione, "");
        Assert.Null(Archivio.Sessioni(new FiltroSessioni()).Single().Note);

        Archivio.EliminaSessione(sessione);

        Assert.Empty(Archivio.Sessioni(new FiltroSessioni()));
        Assert.Throws<KeyNotFoundException>(() => Archivio.LeggiSerie(serie));
        Assert.Single(Archivio.Atleti());
    }

    [Fact]
    public void GiaImportato_PerPercorsoSenzaDistinguereLeMaiuscole()
    {
        var mario = Atleta("Mario", "Rossi");
        long sessione = Archivio.CreaSessione(mario.Id, DateTime.Now, 80);
        Assert.False(Archivio.GiaImportato("C:\\vecchi\\squat.csv"));

        Serie(sessione, "Squat", 100, origine: OrigineSerie.ImportataGrezza, file: "C:\\vecchi\\squat.csv");

        Assert.True(Archivio.GiaImportato("c:\\VECCHI\\squat.csv"));
        Assert.False(Archivio.GiaImportato("C:\\vecchi\\altro.csv"));
    }

    [Fact]
    public void CreaEsercizio_ConValidazioneENomeUnico()
    {
        var modello = _db.Esercizio("Squat") with { Id = 0, Nome = "Affondo", MvtMs = 0.35, SogliaPerdita = 0.2 };

        long id = Archivio.CreaEsercizio(modello);

        Assert.Equal(modello with { Id = id }, Archivio.Esercizi().Single(e => e.Id == id));
        Assert.Equal("Esiste già un esercizio con questo nome.",
            Assert.Throws<ArgumentException>(() => Archivio.CreaEsercizio(modello with { Nome = "squat" })).Message);
        Assert.Throws<ArgumentException>(() => Archivio.CreaEsercizio(modello with { Nome = "X", MvtMs = 0 }));
        Assert.Throws<ArgumentException>(() => Archivio.CreaEsercizio(modello with { Nome = "Y", QuotaMassaCorporea = 1.5 }));
        Assert.Throws<ArgumentException>(() => Archivio.AggiornaEsercizio(_db.Esercizio("Squat") with { Nome = "Panca piana" }));
        Assert.Equal(6, Archivio.Esercizi().Count);
    }

    [Fact]
    public void SogliaAtletaEsercizio_LettaSeImpostata()
    {
        var mario = Atleta("Mario", "Rossi");
        var squat = _db.Esercizio("Squat");
        Assert.Null(Archivio.SogliaAtletaEsercizio(mario.Id, squat.Id));

        Archivio.ImpostaSogliaAtletaEsercizio(mario.Id, squat.Id, 0.15);

        Assert.Equal(0.15, Archivio.SogliaAtletaEsercizio(mario.Id, squat.Id));
    }

    [Fact]
    public void Rilevamento_PredefinitoSalvatoERiletto_ValoriNonValidiRifiutati()
    {
        Assert.Equal(new ImpostazioniRilevamento(), Archivio.LeggiRilevamento());

        Archivio.SalvaRilevamento(new ImpostazioniRilevamento(0.2, 0.08, 0.15));
        Assert.Equal(new ImpostazioniRilevamento(0.2, 0.08, 0.15), Archivio.LeggiRilevamento());

        Assert.Throws<ArgumentException>(() => Archivio.SalvaRilevamento(new ImpostazioniRilevamento(DurataMinimaS: 0)));
        Assert.Throws<ArgumentException>(() => Archivio.SalvaRilevamento(new ImpostazioniRilevamento(SogliaVelocitaMs: 2)));
        Assert.Throws<ArgumentException>(() => Archivio.SalvaRilevamento(new ImpostazioniRilevamento(FermoFineFaseS: double.NaN)));
        Archivio.ScriviImpostazione("Rilevamento.DurataMinimaS", "abc");
        Assert.Equal(new ImpostazioniRilevamento(0.15, 0.08, 0.15), Archivio.LeggiRilevamento());
    }
}
