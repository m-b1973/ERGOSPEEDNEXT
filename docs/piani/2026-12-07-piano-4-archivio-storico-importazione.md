# ErgoSpeed Next — Piano 4: archivio atleti, storico, importazione e impostazioni complete

> **Per chi esegue (agenti):** SKILL RICHIESTA: superpowers:subagent-driven-development (consigliata) oppure superpowers:executing-plans per eseguire il piano un task alla volta. I passi usano le caselle (`- [ ]`) per tenere traccia dell'avanzamento.

**Obiettivo:** le tre voci della barra laterale ancora vuote diventano utilizzabili, tranne Profili.

- **Atleti:**
  - elenco con ricerca e filtro per squadra;
  - scheda modificabile con lo storico della massa corporea, le ultime sessioni e le soglie di perdita personali.
- **Storico e report:**
  - sessioni filtrabili per atleta, esercizio e periodo;
  - dettaglio di ogni serie con ripetizioni, barre e traccia;
  - note ed eliminazione delle sessioni;
  - importazione dei file del vecchio ErgoSpeed.
- **Impostazioni:**
  - libreria esercizi;
  - soglie di rilevamento del §7;
  - backup manuale.

In più si correggono i problemi minori rimasti dal piano 3.

**Architettura:**
- **`ErgoSpeed.Data`:**
  - migrazione 2: origine della serie e file importato;
  - interrogazioni per lo storico;
  - modifica ed eliminazione di atleti e sessioni;
  - creazione degli esercizi;
  - soglie di rilevamento nelle impostazioni.
- **`ErgoSpeed.Analysis`:** lettore del vecchio file di riepilogo.
- **`ErgoSpeed.Live`:**
  - `Importazione`: il file grezzo viene rianalizzato, il riepilogo si importa così com'è;
  - parametri di rilevamento e perdita di velocità calcolati in un punto solo, per lo strumento dal vivo e per l'importazione;
  - salvataggio delle serie interrotte fuori dal thread del sensore.
- **`ErgoSpeed.App`:** schermate Atleti, Storico (con la finestra di importazione) e Impostazioni complete. Ogni schermata si ricarica quando viene aperta.

**Tecnologie:** .NET 10, WPF, CommunityToolkit.Mvvm 8.4.2, ScottPlot.WPF 5.1.59, Microsoft.Data.Sqlite 11.0.0, xUnit.

**Documenti di riferimento:** specifica `docs/specifiche/2026-12-07-ergospeed-next-design.md`, soprattutto §7, §9, §12, §13 (schermate 1, 4 e 5) e §14 (importazione).

Tutti i comandi si eseguono da `C:\Users\matte\Desktop\Spinitalia\ErgoSpeedNext`, sul branch `piano-4` creato da `main`.

**Divisione del lavoro restante (decisa con questo piano):**
- **Piano 5:** profili carico-velocità e forza-velocità, perdita rispetto al profilo, zone, 1RM nella scheda atleta.
- **Piano 6:** report PDF ed Excel, esportazione CSV, confronto tra due sessioni, installer.

## Vincoli globali

- **L'originale non si tocca.** Mai scrivere, spostare o cancellare nella cartella `C:\Users\matte\Desktop\Spinitalia\ergospeed_2023`. I file da importare si aprono **solo in lettura** (`FileAccess.Read`). Nel collaudo si importano copie messe in `probe-log\`.
- **Piattaforma:** .NET 10, Windows 10/11 a 64 bit, offline. `TreatWarningsAsErrors` resta attivo.
- **Database:**
  - le modifiche allo schema si fanno **solo con un nuovo passo di migrazione**; i passi già esistenti non si toccano;
  - ogni scrittura che riguarda più tabelle avviene in una sola transazione.
- **Interfaccia:**
  - testi in italiano e tema scuro;
  - pulsanti principali alti almeno 48 px;
  - velocità in m/s con 2 decimali, ampiezze in mm;
  - un valore che manca (NaN) si mostra come "–".
- **Thread grafico:** gli eventi che arrivano da altri thread si passano con `Dispatcher.InvokeAsync`, mai con `Invoke`.
- **Azioni che cancellano dati:** eliminare un atleta o una sessione chiede sempre conferma e dice cosa si perde.
- **Codice WPF:** nei file di `ErgoSpeed.App` che usano `File`, `Path` o `IOException` va aggiunto `using System.IO;`, perché l'SDK WPF non lo importa da solo.
- **Fine riga dei file:** i file `.cs` di Data, Live, Analysis e dei test sono LF, quelli di App sono CRLF. Python su Windows riscrive in CRLF: dopo le modifiche fatte con uno script, controllare con `git diff --stat` che compaiano solo le righe cambiate.
- **Commit:** ogni messaggio di commit termina con la riga `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Cosa controllare in revisione

1. **File vecchi strani:** file vuoto, file di un altro programma, ultima riga troncata, accenti in Windows-1252. Ci vuole un messaggio chiaro e **niente salvato a metà**: nessuna sessione vuota resta nell'archivio. Test nel Task 2.
2. **Lo stesso file importato due volte.** Va avvisato e serve una conferma esplicita: niente doppioni silenziosi. Test nel Task 2.
3. **Atleta o sessione eliminati, o atleta modificato, mentre la schermata Allenamento è pronta.** La schermata non deve restare legata a un atleta che non esiste più o ai suoi vecchi dati. Test di cancellazione a cascata nel Task 1, ricarica nel Task 4, prova manuale nel Task 7.
4. **Esercizio modificato con valori non validi** (MVT 0, quota 150%, nome vuoto o duplicato). Messaggio chiaro, niente salvato. Le serie passate restano intatte. Test nel Task 1.
5. **Storico con centinaia di sessioni.** L'elenco resta veloce: si mostrano al massimo 500 sessioni con un avviso. Test del limite nel Task 1.

---

## Struttura dei file

```
src/ErgoSpeed.Data/Modelli.cs                     (modifica) OrigineSerie, FiltroSessioni, RiepilogoSessione, RiepilogoSerie,
                                                  MisuraMassa, ImpostazioniRilevamento; Origine in SerieDaSalvare/SerieSalvata
src/ErgoSpeed.Data/Migrazioni.cs                  (modifica) passo 2; Applica(…, finoA) per i test
src/ErgoSpeed.Data/Archivio.cs                    (modifica) esercizi: validazione comune e CreaEsercizio; rilevamento
src/ErgoSpeed.Data/Archivio.Serie.cs              (modifica) Origine/FileOrigine in SalvaSerie e LeggiSerie
src/ErgoSpeed.Data/Archivio.Storico.cs            atleti, sessioni, serie della sessione, importati
src/ErgoSpeed.Data/Backup.cs                      (modifica) Crea (backup manuale)
src/ErgoSpeed.Data/ErgoSpeed.Data.csproj          (modifica) InternalsVisibleTo per i test
src/ErgoSpeed.Analysis/Formati/FormatoRiepilogo.cs riconoscimento dei file e lettura del riepilogo
src/ErgoSpeed.Live/ParametriEsercizio.cs          parametri di rilevamento da esercizio + impostazioni
src/ErgoSpeed.Live/ValutazionePerdita.cs          perdita di velocità per ripetizione (dal vivo e importazione)
src/ErgoSpeed.Live/Importazione.cs                importazione dei file grezzi e dei riepiloghi
src/ErgoSpeed.Live/SerieDalVivo.cs                (modifica) usa ValutazionePerdita; ignora scollegamento durante l'avvio
src/ErgoSpeed.Live/SessioneAllenamento.cs         (modifica) parametri, salvataggio interrotte in background, lock
src/ErgoSpeed.App/Tema.xaml                       (modifica) convertitore di visibilità
src/ErgoSpeed.App/Formato.cs                      numeri per l'interfaccia ("–" se mancano)
src/ErgoSpeed.App/ViewModels/ISezioneAttivabile.cs
src/ErgoSpeed.App/ViewModels/MainViewModel.cs     (sostituito) nuove sezioni, attivazione
src/ErgoSpeed.App/ViewModels/LiveViewModel.cs     (modifica) ricarica, errori del database, salvataggi in attesa
src/ErgoSpeed.App/ViewModels/AtletiViewModel.cs
src/ErgoSpeed.App/ViewModels/StoricoViewModel.cs
src/ErgoSpeed.App/ViewModels/ImportaViewModel.cs
src/ErgoSpeed.App/ViewModels/ImpostazioniViewModel.cs (sostituito)
src/ErgoSpeed.App/Views/AtletiView.xaml(.cs), StoricoView.xaml(.cs), ImportaWindow.xaml(.cs), ImpostazioniView.xaml (sostituito)
src/ErgoSpeed.App/MainWindow.xaml                 (modifica) template delle nuove viste
tests/ErgoSpeed.Tests/ArchivioStoricoTest.cs, FormatoRiepilogoTest.cs, ImportazioneTest.cs
tests/ErgoSpeed.Tests/SerieDalVivoTest.cs, SessioneAllenamentoTest.cs, BackupTest.cs  (aggiunte)
tests/ErgoSpeed.Tests/Supporto/SensoreFinto.cs    (modifica) ScollegaDuranteAvvio
docs/collaudi/2026-12-collaudo-piano-4.md
```

---

### Task 1: `ErgoSpeed.Data`: migrazione 2, storico, atleti, esercizi, rilevamento, backup manuale

**File:** quelli di `ErgoSpeed.Data` nella struttura qui sopra; test `tests/ErgoSpeed.Tests/ArchivioStoricoTest.cs` e aggiunte a `BackupTest.cs`.

**Interfacce:**
- Usa (piano 3):
  - `Archivio` con `Apri`, `Comando`, `Vuoto`, `Testo`, `ValidaSoglia`, `FormatoData`, `FormatoDataOra`;
  - `SerieDaSalvare`, `SerieSalvata`, `CodificaCampioni`, `Migrazioni`.
- Produce (namespace `ErgoSpeed.Data`):
  - enum `OrigineSerie { Acquisita, ImportataGrezza, ImportataRiepilogo }`;
  - `SerieDaSalvare(..., IReadOnlyList<RipetizioneArchiviata> Ripetizioni, OrigineSerie Origine = Acquisita, string? FileOrigine = null)` e `SerieSalvata(..., Ripetizioni, OrigineSerie Origine = Acquisita, string? FileOrigine = null)`: i due campi nuovi sono in fondo e facoltativi, quindi il codice esistente compila senza modifiche;
  - record `FiltroSessioni(long? AtletaId = null, long? EsercizioId = null, DateTime? Da = null, DateTime? A = null)`: `A` è incluso, cioè tutto il giorno;
  - record `RiepilogoSessione(long Id, long AtletaId, string NomeAtleta, DateTime DataOra, double MassaCorporeaKg, TipoSessione Tipo, string? Note, int NumeroSerie, string Esercizi, bool Importata)`;
  - record `RiepilogoSerie(long Id, int Ordine, long EsercizioId, string NomeEsercizio, double CaricoKg, StatoSerie Stato, OrigineSerie Origine, MetricaPrincipale Metrica, int RipetizioniValide, double? Migliore)`;
  - record `MisuraMassa(DateTime Data, double Kg)`;
  - record `ImpostazioniRilevamento(double DurataMinimaS = 0.15, double SogliaVelocitaMs = 0.05, double FermoFineFaseS = 0.10)`;
  - in `Archivio`:
    - atleti: `AggiornaAtleta(Atleta)`, `EliminaAtleta(long)`, `Squadre()`, `StoricoMassa(long)`;
    - sessioni e serie: `Sessioni(FiltroSessioni, int? limite = null)`, `SerieDellaSessione(long)`, `AggiornaNoteSessione(long, string?)`, `EliminaSessione(long)`, `GiaImportato(string)`;
    - esercizi e soglie: `CreaEsercizio(Esercizio) : long`, `SogliaAtletaEsercizio(long, long) : double?`;
    - rilevamento: `LeggiRilevamento()`, `SalvaRilevamento(ImpostazioniRilevamento)`;
  - `Backup.Crea(Archivio, DateTime) : string`, la copia manuale;
  - `Migrazioni.Applica(SqliteConnection, int? finoA = null)`, internal, accessibile ai test.
- **Regole:**
  - **Migliore** è il valore più alto della metrica della serie tra le ripetizioni non escluse; null se non ce ne sono.
  - **Importata** vale true se la sessione ha almeno una serie con origine diversa da `Acquisita`.
  - **Soglie di rilevamento valide:** durata minima 0,05–2 s, soglia di velocità 0,01–0,5 m/s, fermo 0,02–1 s. Un valore salvato non valido si sostituisce con il predefinito.

- [ ] **Passo 1: creare il branch e scrivere i test che devono fallire**

```powershell
git switch -c piano-4
```

`tests/ErgoSpeed.Tests/ArchivioStoricoTest.cs`:

```csharp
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
```

Aggiungere in fondo alla classe `BackupTest`:

```csharp
    [Fact]
    public void Crea_CopiaAncheSeLUltimaERecente()
    {
        Backup.SeNecessario(_db.Archivio, new DateTime(2026, 12, 7, 10, 0, 0));

        string copia = Backup.Crea(_db.Archivio, new DateTime(2026, 12, 7, 10, 30, 0));

        Assert.Equal(Path.Combine(CartellaBackup, "ergospeed_20261207_103000.db"), copia);
        Assert.Equal(2, Directory.GetFiles(CartellaBackup).Length);
    }
```

- [ ] **Passo 2: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~ArchivioStoricoTest|FullyQualifiedName~BackupTest"`
Atteso: la compilazione fallisce. Mancano `OrigineSerie`, `FiltroSessioni`, `Migrazioni.Applica(…, finoA)` (non accessibile dai test), `Backup.Crea` e gli altri.

- [ ] **Passo 3: scrivere l'implementazione**

In `src/ErgoSpeed.Data/ErgoSpeed.Data.csproj`, prima di `</Project>`, aggiungere:

```xml
  <ItemGroup>
    <InternalsVisibleTo Include="ErgoSpeed.Tests" />
  </ItemGroup>
```

In `src/ErgoSpeed.Data/Modelli.cs`:

- sostituire i record `SerieDaSalvare` e `SerieSalvata` con:

```csharp
/// <summary>Riferimento: "serie", "profilo" (piano 5) oppure "importato".</summary>
public sealed record SerieDaSalvare(long SessioneId, long EsercizioId, double CaricoKg, StatoSerie Stato,
    string Riferimento, double SogliaUsata, MetricaPrincipale Metrica, IReadOnlyList<Campione> Campioni,
    IReadOnlyList<RipetizioneArchiviata> Ripetizioni, OrigineSerie Origine = OrigineSerie.Acquisita,
    string? FileOrigine = null);

public sealed record SerieSalvata(long Id, long SessioneId, long EsercizioId, double CaricoKg, int Ordine,
    StatoSerie Stato, string Riferimento, double SogliaUsata, MetricaPrincipale Metrica,
    IReadOnlyList<Campione> Campioni, IReadOnlyList<RipetizioneArchiviata> Ripetizioni,
    OrigineSerie Origine = OrigineSerie.Acquisita, string? FileOrigine = null);
```

- aggiungere in fondo al file:

```csharp
/// <summary>Da dove viene una serie: acquisita dal sensore, rianalizzata da un file grezzo, copiata da un riepilogo.</summary>
public enum OrigineSerie { Acquisita, ImportataGrezza, ImportataRiepilogo }

/// <summary>Filtri dello storico; A comprende tutto il giorno indicato.</summary>
public sealed record FiltroSessioni(long? AtletaId = null, long? EsercizioId = null, DateTime? Da = null, DateTime? A = null);

public sealed record RiepilogoSessione(long Id, long AtletaId, string NomeAtleta, DateTime DataOra, double MassaCorporeaKg,
    TipoSessione Tipo, string? Note, int NumeroSerie, string Esercizi, bool Importata);

/// <summary>Migliore: valore più alto della metrica della serie tra le ripetizioni non escluse.</summary>
public sealed record RiepilogoSerie(long Id, int Ordine, long EsercizioId, string NomeEsercizio, double CaricoKg,
    StatoSerie Stato, OrigineSerie Origine, MetricaPrincipale Metrica, int RipetizioniValide, double? Migliore);

public sealed record MisuraMassa(DateTime Data, double Kg);

/// <summary>Soglie del rilevamento delle ripetizioni (§7) uguali per tutti gli esercizi.</summary>
public sealed record ImpostazioniRilevamento(double DurataMinimaS = 0.15, double SogliaVelocitaMs = 0.05,
    double FermoFineFaseS = 0.10);
```

In `src/ErgoSpeed.Data/Migrazioni.cs`:

- dopo la stringa del passo 1 (subito dopo la riga `""",` che la chiude, prima di `];`), aggiungere il passo 2:

```csharp
        """
        ALTER TABLE Serie ADD COLUMN Origine INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE Serie ADD COLUMN FileOrigine TEXT;
        CREATE INDEX IX_Sessione_Atleta ON Sessione (AtletaId, DataOra);
        CREATE INDEX IX_Serie_Sessione ON Serie (SessioneId);
        CREATE INDEX IX_Serie_FileOrigine ON Serie (FileOrigine COLLATE NOCASE);
        """,
```

- sostituire il metodo `Applica` con:

```csharp
    /// <summary>Applica i passi mancanti; finoA (solo per i test) si ferma a quella versione.</summary>
    public static void Applica(SqliteConnection connessione, int? finoA = null)
    {
        int ultima = Math.Min(finoA ?? Passi.Length, Passi.Length);
        for (long v = Versione(connessione); v < ultima; v++)
        {
            using var transazione = connessione.BeginTransaction();
            using var comando = connessione.CreateCommand();
            comando.Transaction = transazione;
            comando.CommandText = Passi[v] + $"\nPRAGMA user_version = {v + 1};";
            comando.ExecuteNonQuery();
            transazione.Commit();
        }
    }
```

In `src/ErgoSpeed.Data/Archivio.cs`:

- sostituire tutto il metodo `AggiornaEsercizio` con:

```csharp
    public void AggiornaEsercizio(Esercizio e)
    {
        ValidaEsercizio(e);
        using var c = Apri();
        using var cmd = Comando(c, null,
            "UPDATE Esercizio SET Nome = $n, ConcentricaVersoAlto = $cv, IniziaConEccentrica = $ie, " +
            "QuotaMassaCorporea = $q, MvtMs = $mvt, AmpiezzaMinimaMm = $amp, SogliaPerdita = $s WHERE Id = $id",
            ParametriEsercizio(e));
        EseguiConNomeUnico(cmd);
    }

    /// <summary>Nuovo esercizio della libreria; l'Id del parametro viene ignorato.</summary>
    public long CreaEsercizio(Esercizio e)
    {
        ValidaEsercizio(e);
        using var c = Apri();
        using var cmd = Comando(c, null,
            "INSERT INTO Esercizio (Nome, ConcentricaVersoAlto, IniziaConEccentrica, QuotaMassaCorporea, MvtMs, " +
            "AmpiezzaMinimaMm, SogliaPerdita) VALUES ($n, $cv, $ie, $q, $mvt, $amp, $s) RETURNING Id",
            ParametriEsercizio(e));
        return (long)EseguiConNomeUnico(cmd)!;
    }

    private static void ValidaEsercizio(Esercizio e)
    {
        if (string.IsNullOrWhiteSpace(e.Nome)) throw new ArgumentException("Il nome dell'esercizio è obbligatorio.");
        if (!(e.MvtMs > 0 && e.MvtMs < 2)) throw new ArgumentException("MVT non valida: inserire un valore tra 0 e 2 m/s.");
        if (!(e.QuotaMassaCorporea >= 0 && e.QuotaMassaCorporea <= 1))
            throw new ArgumentException("Quota di massa corporea non valida: inserire un valore tra 0% e 100%.");
        if (!(e.AmpiezzaMinimaMm >= 10 && e.AmpiezzaMinimaMm <= 2000))
            throw new ArgumentException("Ampiezza minima non valida: inserire un valore tra 10 e 2000 mm.");
        if (e.SogliaPerdita is { } s) ValidaSoglia(s);
    }

    private static (string, object?)[] ParametriEsercizio(Esercizio e) =>
    [
        ("$n", e.Nome.Trim()), ("$cv", e.ConcentricaVersoAlto), ("$ie", e.IniziaConEccentrica),
        ("$q", e.QuotaMassaCorporea), ("$mvt", e.MvtMs), ("$amp", e.AmpiezzaMinimaMm), ("$s", e.SogliaPerdita), ("$id", e.Id),
    ];

    /// <summary>Il nome è UNIQUE ma confrontato senza maiuscole: si controlla prima, poi si esegue.</summary>
    private static object? EseguiConNomeUnico(SqliteCommand cmd)
    {
        using (var verifica = Comando(cmd.Connection!, null,
                   "SELECT COUNT(*) FROM Esercizio WHERE Nome = $n COLLATE NOCASE AND Id <> $id",
                   ("$n", cmd.Parameters["$n"].Value), ("$id", cmd.Parameters["$id"].Value)))
        {
            if ((long)verifica.ExecuteScalar()! > 0) throw new ArgumentException("Esiste già un esercizio con questo nome.");
        }
        return cmd.ExecuteScalar();
    }
```

Nota: `Comando` aggiunge solo i parametri passati e SQLite ignora quelli che il testo non usa. Così `$id` nell'`INSERT` non dà fastidio e resta disponibile per il controllo del nome. Con Id 0 il controllo non esclude nessuna riga.

- dopo il metodo `SogliaPerdita` aggiungere:

```csharp
    /// <summary>Soglia personale della coppia atleta-esercizio, null se non impostata.</summary>
    public double? SogliaAtletaEsercizio(long atletaId, long esercizioId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "SELECT Soglia FROM SogliaAtletaEsercizio WHERE AtletaId = $a AND EsercizioId = $e",
            ("$a", atletaId), ("$e", esercizioId));
        return cmd.ExecuteScalar() is double s ? s : null;
    }

    // ---- soglie di rilevamento (§7)

    private const string ChiaveDurata = "Rilevamento.DurataMinimaS";
    private const string ChiaveVelocita = "Rilevamento.SogliaVelocitaMs";
    private const string ChiaveFermo = "Rilevamento.FermoFineFaseS";

    public ImpostazioniRilevamento LeggiRilevamento()
    {
        var p = new ImpostazioniRilevamento();
        return new ImpostazioniRilevamento(
            LeggiNumero(ChiaveDurata, 0.05, 2) ?? p.DurataMinimaS,
            LeggiNumero(ChiaveVelocita, 0.01, 0.5) ?? p.SogliaVelocitaMs,
            LeggiNumero(ChiaveFermo, 0.02, 1) ?? p.FermoFineFaseS);
    }

    public void SalvaRilevamento(ImpostazioniRilevamento r)
    {
        if (!(r.DurataMinimaS >= 0.05 && r.DurataMinimaS <= 2))
            throw new ArgumentException("Durata minima di una fase non valida: inserire un valore tra 0,05 e 2 s.");
        if (!(r.SogliaVelocitaMs >= 0.01 && r.SogliaVelocitaMs <= 0.5))
            throw new ArgumentException("Soglia di velocità non valida: inserire un valore tra 0,01 e 0,5 m/s.");
        if (!(r.FermoFineFaseS >= 0.02 && r.FermoFineFaseS <= 1))
            throw new ArgumentException("Fermo per fine fase non valido: inserire un valore tra 0,02 e 1 s.");
        ScriviImpostazione(ChiaveDurata, r.DurataMinimaS.ToString("R", CultureInfo.InvariantCulture));
        ScriviImpostazione(ChiaveVelocita, r.SogliaVelocitaMs.ToString("R", CultureInfo.InvariantCulture));
        ScriviImpostazione(ChiaveFermo, r.FermoFineFaseS.ToString("R", CultureInfo.InvariantCulture));
    }

    private double? LeggiNumero(string chiave, double min, double max) =>
        double.TryParse(LeggiImpostazione(chiave), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
        && v >= min && v <= max ? v : null;
```

In `src/ErgoSpeed.Data/Archivio.Serie.cs`:

- in `SalvaSerie` sostituire l'inserimento della serie:

```csharp
        using var serie = Comando(c, t,
            "INSERT INTO Serie (SessioneId, EsercizioId, CaricoKg, Ordine, Stato, Riferimento, SogliaUsata, Metrica) " +
            "VALUES ($s, $e, $c, $o, $st, $r, $so, $m) RETURNING Id",
            ("$s", s.SessioneId), ("$e", s.EsercizioId), ("$c", s.CaricoKg), ("$o", prossimo), ("$st", (int)s.Stato),
            ("$r", s.Riferimento), ("$so", s.SogliaUsata), ("$m", (int)s.Metrica));
```

  con:

```csharp
        using var serie = Comando(c, t,
            "INSERT INTO Serie (SessioneId, EsercizioId, CaricoKg, Ordine, Stato, Riferimento, SogliaUsata, Metrica, " +
            "Origine, FileOrigine) VALUES ($s, $e, $c, $o, $st, $r, $so, $m, $or, $f) RETURNING Id",
            ("$s", s.SessioneId), ("$e", s.EsercizioId), ("$c", s.CaricoKg), ("$o", prossimo), ("$st", (int)s.Stato),
            ("$r", s.Riferimento), ("$so", s.SogliaUsata), ("$m", (int)s.Metrica), ("$or", (int)s.Origine),
            ("$f", s.FileOrigine));
```

- sostituire tutto il metodo `LeggiSerie` con:

```csharp
    public SerieSalvata LeggiSerie(long id)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "SELECT s.SessioneId, s.EsercizioId, s.CaricoKg, s.Ordine, s.Stato, s.Riferimento, s.SogliaUsata, s.Metrica, " +
            "k.Dati, k.VersioneFormato, s.Origine, s.FileOrigine " +
            "FROM Serie s LEFT JOIN CampioniSerie k ON k.SerieId = s.Id WHERE s.Id = $id",
            ("$id", id));
        using var r = cmd.ExecuteReader();
        if (!r.Read()) throw new KeyNotFoundException($"Serie {id} non trovata.");
        IReadOnlyList<Analysis.Campione> campioni = r.IsDBNull(8) ? [] : CodificaCampioni.Decomprimi((byte[])r.GetValue(8), r.GetInt32(9));
        return new SerieSalvata(id, r.GetInt64(0), r.GetInt64(1), r.GetDouble(2), r.GetInt32(3), (StatoSerie)r.GetInt32(4),
            r.GetString(5), r.GetDouble(6), (MetricaPrincipale)r.GetInt32(7), campioni, LeggiRipetizioni(c, id),
            (OrigineSerie)r.GetInt32(10), r.IsDBNull(11) ? null : r.GetString(11));
    }
```

`src/ErgoSpeed.Data/Archivio.Storico.cs`:

```csharp
using System.Globalization;
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Data;

public sealed partial class Archivio
{
    public void AggiornaAtleta(Atleta a)
    {
        if (string.IsNullOrWhiteSpace(a.Nome)) throw new ArgumentException("Il nome dell'atleta è obbligatorio.");
        using var c = Apri();
        using var cmd = Comando(c, null,
            "UPDATE Atleta SET Nome = $n, Cognome = $c, Squadra = $s, DataNascita = $d, Note = $note WHERE Id = $id",
            ("$n", a.Nome.Trim()), ("$c", (a.Cognome ?? "").Trim()), ("$s", Vuoto(a.Squadra)),
            ("$d", a.DataNascita?.ToString(FormatoData, CultureInfo.InvariantCulture)), ("$note", Vuoto(a.Note)),
            ("$id", a.Id));
        cmd.ExecuteNonQuery();
    }

    /// <summary>Elimina l'atleta con massa corporea, soglie, sessioni, serie e ripetizioni (ON DELETE CASCADE).</summary>
    public void EliminaAtleta(long atletaId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, "DELETE FROM Atleta WHERE Id = $id", ("$id", atletaId));
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<string> Squadre()
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "SELECT DISTINCT Squadra FROM Atleta WHERE Squadra IS NOT NULL AND Squadra <> '' ORDER BY Squadra COLLATE NOCASE");
        using var r = cmd.ExecuteReader();
        var elenco = new List<string>();
        while (r.Read()) elenco.Add(r.GetString(0));
        return elenco;
    }

    public IReadOnlyList<MisuraMassa> StoricoMassa(long atletaId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "SELECT Data, Kg FROM MassaCorporea WHERE AtletaId = $a ORDER BY Data DESC, Id DESC", ("$a", atletaId));
        using var r = cmd.ExecuteReader();
        var elenco = new List<MisuraMassa>();
        while (r.Read()) elenco.Add(new MisuraMassa(LeggiDataOra(r.GetString(0)), r.GetDouble(1)));
        return elenco;
    }

    /// <summary>Sessioni dalla più recente; limite null = tutte.</summary>
    public IReadOnlyList<RiepilogoSessione> Sessioni(FiltroSessioni f, int? limite = null)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            """
            SELECT se.Id, se.AtletaId, TRIM(a.Nome || ' ' || a.Cognome), se.DataOra, se.MassaCorporeaKg, se.Tipo, se.Note,
                   (SELECT COUNT(*) FROM Serie s WHERE s.SessioneId = se.Id),
                   (SELECT GROUP_CONCAT(Nome, ', ') FROM
                       (SELECT DISTINCT e.Nome FROM Serie s JOIN Esercizio e ON e.Id = s.EsercizioId
                        WHERE s.SessioneId = se.Id ORDER BY e.Nome COLLATE NOCASE)),
                   EXISTS (SELECT 1 FROM Serie s WHERE s.SessioneId = se.Id AND s.Origine <> 0)
            FROM Sessione se JOIN Atleta a ON a.Id = se.AtletaId
            WHERE ($a IS NULL OR se.AtletaId = $a)
              AND ($e IS NULL OR EXISTS (SELECT 1 FROM Serie s WHERE s.SessioneId = se.Id AND s.EsercizioId = $e))
              AND ($da IS NULL OR se.DataOra >= $da)
              AND ($fino IS NULL OR se.DataOra < $fino)
            ORDER BY se.DataOra DESC, se.Id DESC
            LIMIT $limite
            """,
            ("$a", f.AtletaId), ("$e", f.EsercizioId),
            ("$da", f.Da?.Date.ToString(FormatoDataOra, CultureInfo.InvariantCulture)),
            ("$fino", f.A?.Date.AddDays(1).ToString(FormatoDataOra, CultureInfo.InvariantCulture)),
            ("$limite", limite ?? -1));
        using var r = cmd.ExecuteReader();
        var elenco = new List<RiepilogoSessione>();
        while (r.Read())
        {
            elenco.Add(new RiepilogoSessione(r.GetInt64(0), r.GetInt64(1), r.GetString(2), LeggiDataOra(r.GetString(3)),
                r.GetDouble(4), (TipoSessione)r.GetInt32(5), Testo(r, 6), r.GetInt32(7), Testo(r, 8) ?? "",
                r.GetInt64(9) != 0));
        }
        return elenco;
    }

    public IReadOnlyList<RiepilogoSerie> SerieDellaSessione(long sessioneId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            """
            SELECT s.Id, s.Ordine, s.EsercizioId, e.Nome, s.CaricoKg, s.Stato, s.Origine, s.Metrica,
                   (SELECT COUNT(*) FROM Ripetizione r WHERE r.SerieId = s.Id AND r.Esclusa = 0),
                   (SELECT MAX(CASE WHEN s.Metrica = 0 THEN r.MpvMs ELSE r.ConVelocitaMediaMs END)
                    FROM Ripetizione r WHERE r.SerieId = s.Id AND r.Esclusa = 0)
            FROM Serie s JOIN Esercizio e ON e.Id = s.EsercizioId
            WHERE s.SessioneId = $s ORDER BY s.Ordine
            """,
            ("$s", sessioneId));
        using var r = cmd.ExecuteReader();
        var elenco = new List<RiepilogoSerie>();
        while (r.Read())
        {
            elenco.Add(new RiepilogoSerie(r.GetInt64(0), r.GetInt32(1), r.GetInt64(2), r.GetString(3), r.GetDouble(4),
                (StatoSerie)r.GetInt32(5), (OrigineSerie)r.GetInt32(6), (MetricaPrincipale)r.GetInt32(7), r.GetInt32(8),
                r.IsDBNull(9) ? null : r.GetDouble(9)));
        }
        return elenco;
    }

    public void AggiornaNoteSessione(long sessioneId, string? note)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, "UPDATE Sessione SET Note = $n WHERE Id = $id", ("$n", Vuoto(note)), ("$id", sessioneId));
        cmd.ExecuteNonQuery();
    }

    /// <summary>Elimina la sessione con serie, campioni e ripetizioni (ON DELETE CASCADE). La massa registrata resta.</summary>
    public void EliminaSessione(long sessioneId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, "DELETE FROM Sessione WHERE Id = $id", ("$id", sessioneId));
        cmd.ExecuteNonQuery();
    }

    /// <summary>True se una serie è già stata importata da questo file (percorso completo, maiuscole ignorate).</summary>
    public bool GiaImportato(string percorsoCompleto)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "SELECT EXISTS (SELECT 1 FROM Serie WHERE FileOrigine = $f COLLATE NOCASE)", ("$f", percorsoCompleto));
        return (long)cmd.ExecuteScalar()! != 0;
    }

    private static DateTime LeggiDataOra(string testo) =>
        DateTime.ParseExact(testo, FormatoDataOra, CultureInfo.InvariantCulture);
}
```

`src/ErgoSpeed.Data/Backup.cs`: sostituire il metodo `SeNecessario` con i due metodi qui sotto. Le costanti e `DataDa` restano.

```csharp
    /// <summary>Crea una copia se l'ultima ha più di un giorno. Restituisce il file creato, oppure null.</summary>
    public static string? SeNecessario(Archivio archivio, DateTime adesso)
    {
        if (!File.Exists(archivio.PercorsoDb)) return null;
        string cartella = Cartella(archivio);
        var ultima = Directory.Exists(cartella)
            ? Directory.GetFiles(cartella, Prefisso + "*.db").Order(StringComparer.Ordinal).LastOrDefault()
            : null;
        if (ultima is not null && DataDa(ultima) is { } data && adesso - data < TimeSpan.FromDays(1)) return null;
        return Crea(archivio, adesso);
    }

    /// <summary>Crea subito una copia (backup manuale) e tiene le ultime DaConservare.</summary>
    public static string Crea(Archivio archivio, DateTime adesso)
    {
        string cartella = Cartella(archivio);
        Directory.CreateDirectory(cartella);
        string file = Path.Combine(cartella,
            Prefisso + adesso.ToString(FormatoNome, CultureInfo.InvariantCulture) + ".db");
        if (File.Exists(file)) return file;
        archivio.CopiaIn(file);
        var esistenti = Directory.GetFiles(cartella, Prefisso + "*.db").Order(StringComparer.Ordinal).ToList();
        foreach (var vecchio in esistenti.SkipLast(DaConservare)) File.Delete(vecchio);
        return file;
    }

    public static string Cartella(Archivio archivio) =>
        Path.Combine(Path.GetDirectoryName(archivio.PercorsoDb)!, "backup");
```

- [ ] **Passo 4: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~ArchivioStoricoTest|FullyQualifiedName~BackupTest"`, poi `dotnet test` e `dotnet build`.
Atteso:
- 16 test superati (12 nuovi più i 4 di `BackupTest`);
- suite completa verde;
- 0 avvisi.

- [ ] **Passo 5: commit**

```powershell
git add -A
git commit -m "ErgoSpeed.Data: migrazione 2, storico delle sessioni, atleti ed esercizi modificabili, soglie di rilevamento, backup manuale" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 2: Importazione dei vecchi file, parametri e perdita in comune

**File:**
- Creare:
  - `src/ErgoSpeed.Analysis/Formati/FormatoRiepilogo.cs`;
  - `src/ErgoSpeed.Live/ParametriEsercizio.cs`, `src/ErgoSpeed.Live/ValutazionePerdita.cs`, `src/ErgoSpeed.Live/Importazione.cs`.
- Modificare: `src/ErgoSpeed.Live/SerieDalVivo.cs`, `src/ErgoSpeed.Live/SessioneAllenamento.cs`.
- Test: `tests/ErgoSpeed.Tests/FormatoRiepilogoTest.cs`, `tests/ErgoSpeed.Tests/ImportazioneTest.cs`, aggiunta in `SessioneAllenamentoTest.cs`.

**Interfacce:**
- Usa:
  - Task 1: `OrigineSerie`, `GiaImportato`, `LeggiRilevamento`, `ImpostazioniRilevamento`, `EliminaSessione`;
  - piano 1: `FormatoErgoSpeed.LeggiFileGrezzo` (già in sola lettura e in Windows-1252), `AnalisiSerie`, `PerditaVelocita`;
  - piano 3: `ImpostazioniSerie`, `RipetizioneDalVivo`.
- Produce:
  - namespace `ErgoSpeed.Analysis.Formati`:
    - `enum TipoFileVecchio { Sconosciuto, Grezzo, Riepilogo }`;
    - `RigaRiepilogo(string Nome, string Esercizio, double CaricoKg, Ripetizione Misure, string? Nota)`;
    - `RiepilogoVecchio(DateTime? DataOra, IReadOnlyList<RigaRiepilogo> Righe)`;
    - `FormatoRiepilogo.Riconosci(string)`, `LeggiFile(string)`, `Leggi(TextReader)`;
  - namespace `ErgoSpeed.Live`:
    - `ParametriEsercizio.Da(Esercizio, ImpostazioniRilevamento) : ParametriRilevamento`;
    - `ValutazionePerdita.Valuta(IReadOnlyList<Ripetizione>, IReadOnlySet<int> escluse, ImpostazioniSerie) : IReadOnlyList<RipetizioneDalVivo>`;
    - `EsitoImportazione(long SessioneId, IReadOnlyList<long> Serie, int Ripetizioni)`;
    - `Importazione(Archivio)`, con `static DataDalNome(string) : DateTime?`, `ImportaGrezzo(...)` e `ImportaRiepilogo(...)` (firme nel codice).
- **Formato del riepilogo** (`riepilogo_2024-11-02.csv`):
  - **riga 1:** `02 11 2024;13:14:33;`;
  - **riga 2:** intestazioni, che iniziano con `Nome;Esercizio;Carico;N°Rip;Tempo;`;
  - **righe successive, 18 colonne:**
    - colonne 0–4: Nome, Esercizio, Carico, N°Rip, Tempo;
    - colonne 5–10, concentrica: Durata, Spost (mm), Vmedia, Vmax (mm/s), TdiVmax (s), SdiVmax (mm);
    - colonne 11–16, eccentrica: gli stessi sei valori, con segno negativo;
    - colonna 17: NOTA.
  - **Conversione:** le velocità vanno divise per 1000. L'eccentrica si salva in valore assoluto, come fa `CalcoloMisure`. Le misure propulsive non esistono e valgono NaN; anche l'inizio dell'eccentrica vale NaN.
- **Regole dell'importazione:**
  - **il file:** si apre solo in lettura; nel database si salva il suo percorso completo (`FileOrigine`);
  - **file già importato:** l'importazione si rifiuta con `InvalidOperationException("Questo file è già stato importato.")`, salvo `ancheSeGiaImportato: true`;
  - **errori:** ogni errore lascia l'archivio com'era, senza sessioni vuote;
  - **file grezzo:** si analizza con i parametri dell'esercizio e le soglie di rilevamento salvate:
    - la metrica è quella delle preferenze;
    - la perdita è calcolata sulla serie;
    - origine `ImportataGrezza`;
    - nessuna ripetizione trovata → `InvalidOperationException("Nessuna ripetizione trovata nel file: controlla esercizio e verso del movimento.")`;
  - **riepilogo:**
    - ogni carico distinto diventa una serie, nell'ordine in cui compare;
    - metrica `VelocitaMedia`, perché il vecchio programma non dà la MPV;
    - riferimento `"importato"`, origine `ImportataRiepilogo`, nessun campione;
  - **sessione:** tipo Allenamento, data e ora scelte dall'utente, nota `"Importata da <nome file>"`.

- [ ] **Passo 1: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/FormatoRiepilogoTest.cs`:

```csharp
using System.Text;
using ErgoSpeed.Analysis.Formati;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class FormatoRiepilogoTest : IDisposable
{
    private readonly string _cartella = Directory.CreateTempSubdirectory("ergospeed-riepilogo-").FullName;

    public void Dispose() => Directory.Delete(_cartella, recursive: true);

    private string File1252(string nome, string testo)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        string percorso = Path.Combine(_cartella, nome);
        File.WriteAllText(percorso, testo, Encoding.GetEncoding(1252));
        return percorso;
    }

    [Fact]
    public void LeggeIlRiepilogoDelVecchioProgramma()
    {
        var riepilogo = FormatoRiepilogo.LeggiFile(Percorsi.Dati("riepilogo_2024-11-02.csv"));

        Assert.Equal(new DateTime(2024, 11, 2, 13, 14, 33), riepilogo.DataOra);
        Assert.Equal(5, riepilogo.Righe.Count);
        var prima = riepilogo.Righe[0];
        Assert.Equal(("matteo", "squat", 10.0, 1), (prima.Nome, prima.Esercizio, prima.CaricoKg, prima.Misure.Numero));
        var con = prima.Misure.Concentrica;
        Assert.Equal((0.0, 0.51, 654.0, 1.273, 2.564, 0.29, 372.0),
            (con.InizioS, con.DurataS, con.AmpiezzaMm, con.VelocitaMediaMs, con.VelocitaPiccoMs, con.TempoAlPiccoS, con.PosizionePiccoMm));
        var ecc = prima.Misure.Eccentrica!;
        Assert.Equal((1.02, 665.0, 0.655, 1.541), (ecc.DurataS, ecc.AmpiezzaMm, ecc.VelocitaMediaMs, ecc.VelocitaPiccoMs));
        Assert.True(double.IsNaN(prima.Misure.Propulsiva.MpvMs));
        Assert.Equal(new[] { 654.0, 681, 681, 714, 679 }, riepilogo.Righe.Select(r => r.Misure.Concentrica.AmpiezzaMm));
    }

    [Fact]
    public void Riconosci_GrezzoRiepilogoEAltro()
    {
        Assert.Equal(TipoFileVecchio.Grezzo, FormatoRiepilogo.Riconosci(Percorsi.Dati("registrazione_2024-11-02.csv")));
        Assert.Equal(TipoFileVecchio.Riepilogo, FormatoRiepilogo.Riconosci(Percorsi.Dati("riepilogo_2024-11-02.csv")));
        Assert.Equal(TipoFileVecchio.Sconosciuto, FormatoRiepilogo.Riconosci(File1252("lista.csv", "Nome;Cognome\nAnna;Bianchi\n")));
        Assert.Equal(TipoFileVecchio.Sconosciuto, FormatoRiepilogo.Riconosci(File1252("vuoto.csv", "")));
    }

    [Fact]
    public void RigheRovinateScartate_AccentiInWindows1252()
    {
        var percorso = File1252("riepilogo.csv",
            "05 12 2024;09:00:00;\n" +
            "Nome;Esercizio;Carico;N°Rip;Tempo;Durata;Spost;Vmedia;Vmax;TdiVmax;SdiVmax;Durata;Spost;Vmedia;Vmax;TdiVmax;SdiVmax;NOTA;\n" +
            "Niccolò;panca;40.0; 1 ;0.00;0.80;400.00;500.00;900.00;0.30;200.00;1.00;-410.00;-400.00;-700.00;0.40;210.00;ok;\n" +
            "Niccolò;panca;40.0; x ;0.00;0.80;400.00\n" +
            "Niccolò;panca;40.0; 2 ;2.00;0.");

        var riepilogo = FormatoRiepilogo.LeggiFile(percorso);

        var riga = Assert.Single(riepilogo.Righe);
        Assert.Equal(("Niccolò", "ok", 0.5), (riga.Nome, riga.Nota, riga.Misure.Concentrica.VelocitaMediaMs));
    }

    [Fact]
    public void NessunaRipetizioneOIntestazioneSbagliata_ErroreChiaro()
    {
        var soloIntestazione = File1252("vuoto.csv", "05 12 2024;09:00:00;\nNome;Esercizio;Carico;N°Rip;\n");
        var altro = File1252("altro.csv", "Ergo01;\nTempo;Posizione\n");

        Assert.Contains("nessuna ripetizione", Assert.Throws<FormatException>(() => FormatoRiepilogo.LeggiFile(soloIntestazione)).Message);
        Assert.Contains("non è un riepilogo", Assert.Throws<FormatException>(() => FormatoRiepilogo.LeggiFile(altro)).Message);
    }
}
```

`tests/ErgoSpeed.Tests/ImportazioneTest.cs`:

```csharp
using System.Text;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class ImportazioneTest : IDisposable
{
    private static readonly DateTime Quando = new(2024, 11, 2, 13, 14, 31);

    private readonly DatabaseTemporaneo _db = new();
    private readonly Importazione _importazione;
    private readonly Atleta _atleta;
    private readonly string _file;

    public ImportazioneTest()
    {
        _importazione = new Importazione(_db.Archivio);
        long id = _db.Archivio.CreaAtleta("Matteo", "Rossi");
        _atleta = _db.Archivio.Atleti().Single(a => a.Id == id);
        Directory.CreateDirectory(Path.Combine(_db.Cartella, "vecchi"));
        _file = Path.Combine(_db.Cartella, "vecchi", "squat 2024 11 02 13 14 31.csv");
        File.Copy(Percorsi.Dati("registrazione_2024-11-02.csv"), _file);
    }

    public void Dispose() => _db.Dispose();

    private Esercizio Squat => _db.Esercizio("Squat");

    private string Riepilogo(string nome, params string[] righe)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        string percorso = Path.Combine(_db.Cartella, "vecchi", nome);
        File.WriteAllText(percorso, "02 11 2024;13:14:33;\n" +
            "Nome;Esercizio;Carico;N°Rip;Tempo;Durata;Spost;Vmedia;Vmax;TdiVmax;SdiVmax;Durata;Spost;Vmedia;Vmax;TdiVmax;SdiVmax;NOTA;\n" +
            string.Join("\n", righe), Encoding.GetEncoding(1252));
        return percorso;
    }

    private static string Riga(double carico, int numero, double vmedia) =>
        FormattableString.Invariant(
            $"matteo;squat;{carico:0.0}; {numero} ;{numero * 1.5:0.00};0.50;650.00;{vmedia:0.00};2000.00;0.30;380.00;1.00;-660.00;-650.00;-1500.00;0.25;260.00;;");

    [Theory]
    [InlineData("squat 2024 11 02 13 14 31.csv", "2024-11-02T13:14:31")]
    [InlineData("registrazione_2024-11-02.csv", "2024-11-02T00:00:00")]
    [InlineData("panca.csv", null)]
    public void DataDalNome(string nome, string? attesa)
    {
        Assert.Equal(attesa is null ? null : DateTime.Parse(attesa, System.Globalization.CultureInfo.InvariantCulture),
            Importazione.DataDalNome(Path.Combine("C:\\vecchi", nome)));
    }

    [Fact]
    public void Grezzo_RianalizzatoESalvatoComeImportato_FileIntatto()
    {
        byte[] prima = File.ReadAllBytes(_file);
        var modificato = File.GetLastWriteTimeUtc(_file);

        var esito = _importazione.ImportaGrezzo(_file, _atleta, 80, Squat, 10, Quando, new Preferenze());

        var serie = _db.Archivio.LeggiSerie(Assert.Single(esito.Serie));
        Assert.Equal(5, esito.Ripetizioni);
        Assert.Equal(5, serie.Ripetizioni.Count);
        Assert.Equal((OrigineSerie.ImportataGrezza, Path.GetFullPath(_file), 10.0, "serie", MetricaPrincipale.Mpv),
            (serie.Origine, serie.FileOrigine, serie.CaricoKg, serie.Riferimento, serie.Metrica));
        Assert.Equal(7526, serie.Campioni.Count);
        var sessione = _db.Archivio.Sessioni(new FiltroSessioni()).Single();
        Assert.Equal((Quando, 80.0, "Importata da squat 2024 11 02 13 14 31.csv", true),
            (sessione.DataOra, sessione.MassaCorporeaKg, sessione.Note, sessione.Importata));
        Assert.Equal(prima, File.ReadAllBytes(_file));
        Assert.Equal(modificato, File.GetLastWriteTimeUtc(_file));
    }

    [Fact]
    public void StessoFileDueVolte_RifiutatoSalvoConferma()
    {
        _importazione.ImportaGrezzo(_file, _atleta, 80, Squat, 10, Quando, new Preferenze());

        var errore = Assert.Throws<InvalidOperationException>(
            () => _importazione.ImportaGrezzo(_file, _atleta, 80, Squat, 10, Quando, new Preferenze()));
        Assert.Equal("Questo file è già stato importato.", errore.Message);
        Assert.Single(_db.Archivio.Sessioni(new FiltroSessioni()));

        _importazione.ImportaGrezzo(_file, _atleta, 80, Squat, 10, Quando, new Preferenze(), ancheSeGiaImportato: true);
        Assert.Equal(2, _db.Archivio.Sessioni(new FiltroSessioni()).Count);
    }

    [Fact]
    public void Riepilogo_UnaSeriePerCaricoConLeMisureDelVecchio()
    {
        string file = Riepilogo("riepilogo.csv", Riga(10, 1, 1300), Riga(10, 2, 1200), Riga(20, 3, 1000), Riga(20, 4, 800));

        var esito = _importazione.ImportaRiepilogo(file, _atleta, 80, Squat, Quando, new Preferenze());

        Assert.Equal(4, esito.Ripetizioni);
        var serie = esito.Serie.Select(_db.Archivio.LeggiSerie).ToList();
        Assert.Equal(new[] { 10.0, 20.0 }, serie.Select(s => s.CaricoKg));
        Assert.All(serie, s =>
        {
            Assert.Equal((OrigineSerie.ImportataRiepilogo, "importato", MetricaPrincipale.VelocitaMedia),
                (s.Origine, s.Riferimento, s.Metrica));
            Assert.Empty(s.Campioni);
        });
        Assert.Equal(new[] { 1.3, 1.2 }, serie[0].Ripetizioni.Select(r => r.Misure.Concentrica.VelocitaMediaMs));
        Assert.Equal(0, serie[1].Ripetizioni[0].Perdita!.Value, 9);
        Assert.Equal(0.2, serie[1].Ripetizioni[1].Perdita!.Value, 9);
        Assert.Equal(new[] { 1, 2 }, _db.Archivio.SerieDellaSessione(esito.SessioneId).Select(s => s.Ordine));
    }

    [Fact]
    public void FileSconosciutoOVuotoOCaricoNonValido_NienteSalvato()
    {
        string altro = Path.Combine(_db.Cartella, "vecchi", "altro.csv");
        File.WriteAllText(altro, "Nome;Cognome\n");

        Assert.Throws<FormatException>(() => _importazione.ImportaGrezzo(altro, _atleta, 80, Squat, 10, Quando, new Preferenze()));
        Assert.Throws<FormatException>(() => _importazione.ImportaRiepilogo(altro, _atleta, 80, Squat, Quando, new Preferenze()));
        Assert.Throws<ArgumentException>(() => _importazione.ImportaGrezzo(_file, _atleta, 80, Squat, -5, Quando, new Preferenze()));
        Assert.Throws<ArgumentException>(() => _importazione.ImportaGrezzo(_file, _atleta, 0, Squat, 10, Quando, new Preferenze()));
        Assert.Empty(_db.Archivio.Sessioni(new FiltroSessioni()));
    }

    [Fact]
    public void GrezzoSenzaRipetizioniConQuestiParametri_ErroreENienteSalvato()
    {
        // ampiezza minima più grande del movimento: nessuna fase valida
        var enorme = Squat with { AmpiezzaMinimaMm = 2000 };

        var errore = Assert.Throws<InvalidOperationException>(
            () => _importazione.ImportaGrezzo(_file, _atleta, 80, enorme, 10, Quando, new Preferenze()));

        Assert.StartsWith("Nessuna ripetizione trovata", errore.Message);
        Assert.Empty(_db.Archivio.Sessioni(new FiltroSessioni()));
    }

    [Fact]
    public void ErroreDelDatabaseDopoLaSessione_SessioneTolta()
    {
        var inesistente = Squat with { Id = 999 };

        Assert.ThrowsAny<Exception>(() => _importazione.ImportaGrezzo(_file, _atleta, 80, inesistente, 10, Quando, new Preferenze()));

        Assert.Empty(_db.Archivio.Sessioni(new FiltroSessioni()));
    }
}
```

Aggiungere in fondo alla classe `SessioneAllenamentoTest`:

```csharp
    [Fact]
    public async Task SoglieDiRilevamento_PreseDalleImpostazioni()
    {
        _db.Archivio.SalvaRilevamento(new ImpostazioniRilevamento(0.3, 0.07, 0.2));
        var sessione = Crea();

        var serie = await sessione.AvviaSerieAsync(_db.Esercizio("Stacco da terra"), 100, new Preferenze());

        var p = serie.Impostazioni.Parametri;
        Assert.Equal((0.3, 0.07, 0.2, false), (p.DurataMinimaS, p.SogliaVelocitaMs, p.FermoFineFaseS, p.IniziaConEccentrica));
    }
```

- [ ] **Passo 2: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~FormatoRiepilogoTest|FullyQualifiedName~ImportazioneTest|FullyQualifiedName~SessioneAllenamentoTest"`
Atteso: la compilazione fallisce, perché `FormatoRiepilogo`, `TipoFileVecchio` e `Importazione` non esistono.

- [ ] **Passo 3: scrivere l'implementazione**

`src/ErgoSpeed.Analysis/Formati/FormatoRiepilogo.cs`:

```csharp
using System.Globalization;
using System.Text;
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Analysis.Formati;

public enum TipoFileVecchio { Sconosciuto, Grezzo, Riepilogo }

/// <summary>Una riga del riepilogo: misure del vecchio programma, propulsive non disponibili (NaN).</summary>
public sealed record RigaRiepilogo(string Nome, string Esercizio, double CaricoKg, Ripetizione Misure, string? Nota);

public sealed record RiepilogoVecchio(DateTime? DataOra, IReadOnlyList<RigaRiepilogo> Righe);

/// <summary>
/// File di riepilogo del vecchio ErgoSpeed (Windows-1252): riga "gg mm aaaa;hh:mm:ss;", intestazioni, poi una riga per
/// ripetizione con concentrica ed eccentrica (Durata, Spost mm, Vmedia e Vmax in mm/s, TdiVmax s, SdiVmax mm).
/// </summary>
public static class FormatoRiepilogo
{
    private const string InizioIntestazioni = "Nome;Esercizio;Carico";

    /// <summary>Guarda le prime due righe, senza modificare il file.</summary>
    public static TipoFileVecchio Riconosci(string percorso)
    {
        using var lettore = Apri(percorso);
        string? prima = lettore.ReadLine();
        if (prima is null) return TipoFileVecchio.Sconosciuto;
        if (prima.TrimStart().StartsWith(FormatoErgoSpeed.Intestazione, StringComparison.Ordinal)) return TipoFileVecchio.Grezzo;
        string? seconda = lettore.ReadLine();
        return seconda is not null && seconda.TrimStart().StartsWith(InizioIntestazioni, StringComparison.OrdinalIgnoreCase)
            ? TipoFileVecchio.Riepilogo
            : TipoFileVecchio.Sconosciuto;
    }

    public static RiepilogoVecchio LeggiFile(string percorso)
    {
        using var lettore = Apri(percorso);
        return Leggi(lettore);
    }

    public static RiepilogoVecchio Leggi(TextReader lettore)
    {
        string? prima = lettore.ReadLine();
        string? seconda = lettore.ReadLine();
        if (seconda is null || !seconda.TrimStart().StartsWith(InizioIntestazioni, StringComparison.OrdinalIgnoreCase))
            throw new FormatException("File non compatibile: non è un riepilogo di ErgoSpeed.");

        DateTime? dataOra = null;
        var testata = (prima ?? "").Split(';');
        if (testata.Length >= 2 && DateTime.TryParseExact($"{testata[0].Trim()} {testata[1].Trim()}", "dd MM yyyy HH:mm:ss",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            dataOra = d;

        var righe = new List<RigaRiepilogo>();
        string? riga;
        while ((riga = lettore.ReadLine()) is not null)
        {
            if (Leggi(riga) is { } letta) righe.Add(letta);
        }
        if (righe.Count == 0) throw new FormatException("File non compatibile: nessuna ripetizione nel riepilogo.");
        return new RiepilogoVecchio(dataOra, righe);
    }

    private static RigaRiepilogo? Leggi(string riga)
    {
        var p = riga.Split(';');
        if (p.Length < 17) return null;
        var v = new double[17];
        for (int i = 2; i < 17; i++)
        {
            if (i == 3) continue;
            if (!double.TryParse(p[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]) || !double.IsFinite(v[i]))
                return null;
        }
        if (!int.TryParse(p[3].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int numero)) return null;

        var concentrica = new MisureFase(VersoFase.Concentrica, v[4], Math.Abs(v[6]), v[5], Math.Abs(v[7]) / 1000,
            Math.Abs(v[8]) / 1000, v[9], Math.Abs(v[10]));
        var eccentrica = new MisureFase(VersoFase.Eccentrica, double.NaN, Math.Abs(v[12]), v[11], Math.Abs(v[13]) / 1000,
            Math.Abs(v[14]) / 1000, v[15], Math.Abs(v[16]));
        var propulsive = new MisurePropulsive(double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN);
        string? nota = p.Length > 17 && !string.IsNullOrWhiteSpace(p[17]) ? p[17].Trim() : null;
        return new RigaRiepilogo(p[0].Trim(), p[1].Trim(), v[2], new Ripetizione(numero, concentrica, propulsive, eccentrica), nota);
    }

    private static StreamReader Apri(string percorso)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var flusso = new FileStream(percorso, FileMode.Open, FileAccess.Read, FileShare.Read);
        return new StreamReader(flusso, Encoding.GetEncoding(1252));
    }
}
```

`src/ErgoSpeed.Live/ParametriEsercizio.cs`:

```csharp
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;

namespace ErgoSpeed.Live;

public static class ParametriEsercizio
{
    /// <summary>Parametri del rilevamento: verso e ampiezza dall'esercizio, soglie del §7 dalle impostazioni.</summary>
    public static ParametriRilevamento Da(Esercizio esercizio, ImpostazioniRilevamento rilevamento) => new()
    {
        AmpiezzaMinimaMm = esercizio.AmpiezzaMinimaMm,
        ConcentricaVersoAlto = esercizio.ConcentricaVersoAlto,
        IniziaConEccentrica = esercizio.IniziaConEccentrica,
        DurataMinimaS = rilevamento.DurataMinimaS,
        SogliaVelocitaMs = rilevamento.SogliaVelocitaMs,
        FermoFineFaseS = rilevamento.FermoFineFaseS,
    };
}
```

`src/ErgoSpeed.Live/ValutazionePerdita.cs`:

```csharp
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Live;

public static class ValutazionePerdita
{
    /// <summary>
    /// Perdita di velocità di ogni ripetizione rispetto alle precedenti non escluse (o al profilo, se valido).
    /// Le escluse hanno Perdita null e non entrano nel riferimento.
    /// </summary>
    public static IReadOnlyList<RipetizioneDalVivo> Valuta(IReadOnlyList<Ripetizione> misure, IReadOnlySet<int> escluse,
        ImpostazioniSerie impostazioni)
    {
        var valori = new List<double>();
        var risultato = new List<RipetizioneDalVivo>(misure.Count);
        foreach (var m in misure)
        {
            if (escluse.Contains(m.Numero))
            {
                risultato.Add(new RipetizioneDalVivo(m, true, null));
                continue;
            }
            valori.Add(m.Valore(impostazioni.Metrica));
            var perdita = PerditaVelocita.Valuta(valori, impostazioni.Profilo, impostazioni.CaricoKg, impostazioni.Metrica,
                impostazioni.Perdita, impostazioni.ZonaObiettivo);
            risultato.Add(new RipetizioneDalVivo(m, false, perdita));
        }
        return risultato;
    }
}
```

In `src/ErgoSpeed.Live/SerieDalVivo.cs` sostituire tutto il metodo privato `Valuta(IReadOnlyList<Ripetizione> misure)` con:

```csharp
    private IReadOnlyList<RipetizioneDalVivo> Valuta(IReadOnlyList<Ripetizione> misure) =>
        ValutazionePerdita.Valuta(misure, _escluse, impostazioni);
```

In `src/ErgoSpeed.Live/SessioneAllenamento.cs`, in `AvviaSerieAsync`, sostituire:

```csharp
        var parametri = new ParametriRilevamento
        {
            AmpiezzaMinimaMm = esercizio.AmpiezzaMinimaMm,
            ConcentricaVersoAlto = esercizio.ConcentricaVersoAlto,
            IniziaConEccentrica = esercizio.IniziaConEccentrica,
        };
```

con:

```csharp
        var parametri = ParametriEsercizio.Da(esercizio, _archivio.LeggiRilevamento());
```

Se poi `using ErgoSpeed.Analysis.Ripetizioni;` resta inutilizzato, il compilatore non avvisa: si lascia com'è.

`src/ErgoSpeed.Live/Importazione.cs`:

```csharp
using System.Globalization;
using System.Text.RegularExpressions;
using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Formati;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;

namespace ErgoSpeed.Live;

public sealed record EsitoImportazione(long SessioneId, IReadOnlyList<long> Serie, int Ripetizioni);

/// <summary>
/// Importazione dei file del vecchio ErgoSpeed (§14). I file si aprono solo in lettura. Il grezzo viene rianalizzato
/// con il nuovo algoritmo; il riepilogo si copia così com'è (velocità media, nessuna MPV) e resta marcato come importato.
/// Se qualcosa non riesce l'archivio resta com'era.
/// </summary>
public sealed partial class Importazione(Archivio archivio)
{
    public const string GiaImportatoMessaggio = "Questo file è già stato importato.";

    [GeneratedRegex(@"(\d{4})[ _-](\d{2})[ _-](\d{2})(?:[ _-](\d{2})[ _-](\d{2})[ _-](\d{2}))?")]
    private static partial Regex DataNelNome();

    /// <summary>Data e ora scritte nel nome del file dal vecchio programma ("squat 2024 11 02 13 14 31.csv").</summary>
    public static DateTime? DataDalNome(string percorso)
    {
        var m = DataNelNome().Match(Path.GetFileNameWithoutExtension(percorso));
        if (!m.Success) return null;
        int N(int g) => m.Groups[g].Success ? int.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture) : 0;
        try
        {
            return new DateTime(N(1), N(2), N(3), N(4), N(5), N(6));
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    public EsitoImportazione ImportaGrezzo(string percorso, Atleta atleta, double massaCorporeaKg, Esercizio esercizio,
        double caricoKg, DateTime dataOra, Preferenze preferenze, bool ancheSeGiaImportato = false)
    {
        Archivio.ValidaMassa(massaCorporeaKg);
        if (!(caricoKg >= 0 && caricoKg <= 1000)) throw new ArgumentException("Carico non valido: inserire un valore tra 0 e 1000 kg.");
        string completo = ControllaFile(percorso, ancheSeGiaImportato);

        var campioni = FormatoErgoSpeed.LeggiFileGrezzo(completo);
        var parametri = ParametriEsercizio.Da(esercizio, archivio.LeggiRilevamento());
        double massaSistema = caricoKg + esercizio.QuotaMassaCorporea * massaCorporeaKg;
        var misure = AnalisiSerie.Analizza(campioni, parametri, massaSistema);
        if (misure.Count == 0)
            throw new InvalidOperationException("Nessuna ripetizione trovata nel file: controlla esercizio e verso del movimento.");

        double soglia = archivio.SogliaPerdita(atleta.Id, esercizio, preferenze.SogliaPerdita);
        var impostazioni = new ImpostazioniSerie(parametri, caricoKg, massaSistema, preferenze.Metrica, new ImpostazioniPerdita(soglia));
        var valutate = ValutazionePerdita.Valuta(misure, new HashSet<int>(), impostazioni);
        var serie = new SerieDaSalvare(0, esercizio.Id, caricoKg, StatoSerie.Completa, "serie", soglia, preferenze.Metrica,
            campioni, Archiviate(valutate), OrigineSerie.ImportataGrezza, completo);
        return Salva(completo, atleta, massaCorporeaKg, dataOra, [serie]);
    }

    public EsitoImportazione ImportaRiepilogo(string percorso, Atleta atleta, double massaCorporeaKg, Esercizio esercizio,
        DateTime dataOra, Preferenze preferenze, bool ancheSeGiaImportato = false)
    {
        Archivio.ValidaMassa(massaCorporeaKg);
        string completo = ControllaFile(percorso, ancheSeGiaImportato);
        var riepilogo = FormatoRiepilogo.LeggiFile(completo);

        double soglia = archivio.SogliaPerdita(atleta.Id, esercizio, preferenze.SogliaPerdita);
        const MetricaPrincipale metrica = MetricaPrincipale.VelocitaMedia;
        var elenco = new List<SerieDaSalvare>();
        foreach (var gruppo in riepilogo.Righe.GroupBy(r => r.CaricoKg))
        {
            double massaSistema = gruppo.Key + esercizio.QuotaMassaCorporea * massaCorporeaKg;
            var impostazioni = new ImpostazioniSerie(new ParametriRilevamento(), gruppo.Key, massaSistema, metrica,
                new ImpostazioniPerdita(soglia));
            var valutate = ValutazionePerdita.Valuta(gruppo.Select(r => r.Misure).ToList(), new HashSet<int>(), impostazioni);
            elenco.Add(new SerieDaSalvare(0, esercizio.Id, gruppo.Key, StatoSerie.Completa, "importato", soglia, metrica,
                [], Archiviate(valutate), OrigineSerie.ImportataRiepilogo, completo));
        }
        return Salva(completo, atleta, massaCorporeaKg, dataOra, elenco);
    }

    private string ControllaFile(string percorso, bool ancheSeGiaImportato)
    {
        string completo = Path.GetFullPath(percorso);
        if (!ancheSeGiaImportato && archivio.GiaImportato(completo)) throw new InvalidOperationException(GiaImportatoMessaggio);
        return completo;
    }

    /// <summary>Sessione e serie; se una serie non si salva, la sessione appena creata viene tolta.</summary>
    private EsitoImportazione Salva(string file, Atleta atleta, double massa, DateTime dataOra, IReadOnlyList<SerieDaSalvare> elenco)
    {
        long sessione = archivio.CreaSessione(atleta.Id, dataOra, massa, TipoSessione.Allenamento,
            $"Importata da {Path.GetFileName(file)}");
        try
        {
            var id = elenco.Select(s => archivio.SalvaSerie(s with { SessioneId = sessione })).ToList();
            return new EsitoImportazione(sessione, id, elenco.Sum(s => s.Ripetizioni.Count));
        }
        catch
        {
            archivio.EliminaSessione(sessione);
            throw;
        }
    }

    private static List<RipetizioneArchiviata> Archiviate(IEnumerable<RipetizioneDalVivo> ripetizioni) =>
        ripetizioni.Select(r => new RipetizioneArchiviata(r.Misure, r.Esclusa, r.Perdita?.Perdita)).ToList();
}
```

Nota: `CreaSessione` registra anche la massa corporea. Quando la sessione viene tolta per un errore, quella misura di massa resta nello storico. È accettabile: la massa è stata davvero inserita dall'utente.

- [ ] **Passo 4: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~FormatoRiepilogoTest|FullyQualifiedName~ImportazioneTest|FullyQualifiedName~SessioneAllenamentoTest|FullyQualifiedName~SerieDalVivoTest"`, poi `dotnet test`.
Atteso:
- 4 test in `FormatoRiepilogoTest`;
- 9 in `ImportazioneTest` (3 della `Theory` più 6 `Fact`);
- 1 in più in `SessioneAllenamentoTest`;
- tutti verdi, compresi i test di `SerieDalVivo` dopo il refactoring;
- suite completa verde.

- [ ] **Passo 5: commit**

```powershell
git add -A
git commit -m "Importazione dei file del vecchio ErgoSpeed (grezzo rianalizzato, riepilogo come storico); parametri e perdita in comune" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 3: `ErgoSpeed.Live`: correzioni minori rimaste dal piano 3

**File:**
- Modificare: `src/ErgoSpeed.Live/SerieDalVivo.cs`, `src/ErgoSpeed.Live/SessioneAllenamento.cs`, `tests/ErgoSpeed.Tests/Supporto/SensoreFinto.cs`.
- Test: `tests/ErgoSpeed.Tests/SerieDalVivoTest.cs`, `tests/ErgoSpeed.Tests/SessioneAllenamentoTest.cs` (una aggiunta e una modifica).

**Interfacce:**
- Produce:
  - `SensoreFinto.ScollegaDuranteAvvio` (bool, init);
  - `SessioneAllenamento.AttendiSalvataggiAsync() : Task`, che termina quando i salvataggi delle serie interrotte sono conclusi.
- **Comportamento:**
  - **scollegamento durante l'avvio:** `SerieDalVivo` ignora un `NonCollegato` che arriva prima che `ISensore.AvviaAsync` sia terminato. L'errore lo comunica già `AvviaAsync`, quindi non nasce nessuna serie interrotta vuota;
  - **salvataggio delle interrotte:** avviene su un thread del pool, non sul thread del sensore, che tiene il suo lock. `Scollega()` ritorna subito anche con il database bloccato;
  - **lettura fuori lock:** `SessioneId` e `SerieSalvate` si leggono sotto lock.

- [ ] **Passo 1: scrivere i test che devono fallire**

In `tests/ErgoSpeed.Tests/Supporto/SensoreFinto.cs`:
- aggiungere la proprietà:

```csharp
    /// <summary>Simula il cavo staccato durante l'avvio: NonCollegato, poi l'errore di AvviaAsync.</summary>
    public bool ScollegaDuranteAvvio { get; init; }
```

- e all'inizio di `AvviaAsync`, dopo il controllo di `ErroreAvvio`:

```csharp
        if (ScollegaDuranteAvvio)
        {
            Cambia(StatoSensore.NonCollegato);
            throw new InvalidOperationException("Sensore non collegato: scollegato durante l'avvio.");
        }
```

`_sensore` in `SerieDalVivoTest` è un campo `readonly` creato con `new()`. Il nuovo test usa quindi un sensore suo. Aggiungere in fondo alla classe `SerieDalVivoTest`:

```csharp
    [Fact]
    public async Task ScollegamentoDuranteLAvvio_SoloLErroreNessunaSerieInterrotta()
    {
        var sensore = new SensoreFinto { ScollegaDuranteAvvio = true };
        var serie = new SerieDalVivo(sensore, Impostazioni, () => _adesso);
        EsitoSerie? interrotta = null;
        serie.Interrotta += (_, e) => interrotta = e;

        await Assert.ThrowsAsync<InvalidOperationException>(() => serie.AvviaAsync());

        Assert.Null(interrotta);
        Assert.False(serie.InCorso);
        Assert.Equal(0, sensore.Iscritti);
    }
```

In `tests/ErgoSpeed.Tests/SessioneAllenamentoTest.cs`, sostituire tutto il test `Scollegamento_SerieInterrottaSalvataDaSola` con:

```csharp
    [Fact]
    public async Task Scollegamento_SerieInterrottaSalvataDaSola()
    {
        var sessione = Crea();
        SerieRegistrata? notificata = null;
        sessione.SerieSalvata += (_, r) => notificata = r;
        await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze());
        _sensore.EmettiFinoA(Traiettoria.Squat(3).Campioni(), 2.68);

        _sensore.Scollega();
        await sessione.AttendiSalvataggiAsync();

        Assert.NotNull(notificata);
        Assert.Equal(StatoSerie.Interrotta, notificata.Stato);
        Assert.Equal(StatoSerie.Interrotta, _db.Archivio.LeggiSerie(notificata.SerieId).Stato);
        Assert.Single(_db.Archivio.LeggiSerie(notificata.SerieId).Ripetizioni);
        Assert.False(sessione.SerieCorrente!.InCorso);
        Assert.Equal(1, sessione.SerieSalvate);
    }

    [Fact]
    public async Task ScollegamentoConDatabaseBloccato_IlSensoreNonAspettaIlSalvataggio()
    {
        var sessione = Crea();
        ErroreSalvataggio? errore = null;
        sessione.ErroreSalvataggio += (_, e) => errore = e;
        await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze());
        _sensore.EmettiFinoA(Traiettoria.Squat(2).Campioni(), double.MaxValue);
        using var blocco = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_db.Archivio.PercorsoDb};Pooling=False");
        blocco.Open();
        using (var cmd = blocco.CreateCommand())
        {
            cmd.CommandText = "BEGIN EXCLUSIVE";
            cmd.ExecuteNonQuery();
        }

        var cronometro = System.Diagnostics.Stopwatch.StartNew();
        _sensore.Scollega();
        cronometro.Stop();
        await sessione.AttendiSalvataggiAsync();

        Assert.True(cronometro.Elapsed < TimeSpan.FromSeconds(1), $"Scollega ha aspettato {cronometro.Elapsed.TotalSeconds:0.0} s");
        Assert.NotNull(errore?.PercorsoEmergenza);
    }
```

- [ ] **Passo 2: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~SerieDalVivoTest|FullyQualifiedName~SessioneAllenamentoTest"`
Atteso: la compilazione fallisce, perché manca `AttendiSalvataggiAsync`.

Per vedere il RED sul comportamento, aggiungere prima solo un `AttendiSalvataggiAsync` minimo che restituisce `Task.CompletedTask`. Così risultano rossi:
- `ScollegamentoDuranteLAvvio`, perché `interrotta` non è null;
- `ScollegamentoConDatabaseBloccato`, perché l'attesa è di circa 3 s.

- [ ] **Passo 3: scrivere l'implementazione**

In `src/ErgoSpeed.Live/SerieDalVivo.cs`:
- aggiungere il campo `private bool _partita;`;
- in `AvviaAsync`, dopo `await sensore.AvviaAsync();` e prima di `_cronometro.Start();`, aggiungere:

```csharp
        lock (_lock) _partita = true;
```

- sostituire l'inizio di `AlCambioStato`:

```csharp
        if (stato != StatoSensore.NonCollegato || !InCorso) return;
```

  con:

```csharp
        if (stato != StatoSensore.NonCollegato) return;
        lock (_lock)
        {
            // uno scollegamento durante l'avvio lo segnala già AvviaAsync con un errore: niente serie interrotta vuota
            if (!_inCorso || !_partita) return;
        }
```

In `src/ErgoSpeed.Live/SessioneAllenamento.cs`:
- sostituire:

```csharp
    public long? SessioneId { get; private set; }
    public int SerieSalvate { get; private set; }
```

  con:

```csharp
    private long? _sessioneId;
    private int _serieSalvate;
    private Task _salvataggi = Task.CompletedTask;

    public long? SessioneId
    {
        get { lock (_lock) return _sessioneId; }
    }

    public int SerieSalvate
    {
        get { lock (_lock) return _serieSalvate; }
    }

    /// <summary>Termina quando i salvataggi delle serie interrotte (fatti in background) sono conclusi.</summary>
    public Task AttendiSalvataggiAsync()
    {
        lock (_lock) return _salvataggi;
    }
```

- in `Salva` sostituire:
  - `SessioneId ??= ` con `_sessioneId ??= `;
  - `SessioneId.Value` con `_sessioneId.Value`;
  - `SerieSalvate++;` con `_serieSalvate++;`;
  - `new SerieRegistrata(id, SerieSalvate, ` con `new SerieRegistrata(id, _serieSalvate, `.
- in `AvviaSerieAsync` sostituire:

```csharp
        serie.Interrotta += (_, esito) => Salva(serie, esercizio, esito);
```

  con:

```csharp
        // dal thread del sensore, che tiene il suo lock: il salvataggio (anche 3 s con il database bloccato) va altrove
        serie.Interrotta += (_, esito) =>
        {
            lock (_lock) _salvataggi = _salvataggi.ContinueWith(_ => Salva(serie, esercizio, esito), TaskScheduler.Default);
        };
```

- [ ] **Passo 4: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~SerieDalVivoTest|FullyQualifiedName~SessioneAllenamentoTest"`, poi `dotnet test`.
Atteso: tutti verdi. Ripetere 3 volte il filtro, perché i test dipendono dai tempi.

- [ ] **Passo 5: commit**

```powershell
git add -A
git commit -m "Live: niente serie interrotta vuota se il cavo si stacca all'avvio; salvataggio delle interrotte fuori dal thread del sensore" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 4: App: attivazione delle sezioni, correzioni della schermata Allenamento, schermata Atleti

**File:**
- Creare:
  - `src/ErgoSpeed.App/Formato.cs`, `ViewModels/ISezioneAttivabile.cs`, `ViewModels/AtletiViewModel.cs`;
  - `Views/AtletiView.xaml`, `Views/AtletiView.xaml.cs`.
- Sostituire: `ViewModels/MainViewModel.cs`.
- Modificare: `Tema.xaml`, `ViewModels/LiveViewModel.cs`, `MainWindow.xaml`.
- Intanto `StoricoViewModel` è un segnaposto minimo, completato nel Task 5.

**Interfacce:**
- Usa: Task 1 (`AggiornaAtleta`, `EliminaAtleta`, `Squadre`, `StoricoMassa`, `Sessioni`, `SogliaAtletaEsercizio`); Task 3 (`AttendiSalvataggiAsync`).
- Produce:
  - `interface ISezioneAttivabile { void Attivata(); }`, chiamato da `MainViewModel` ogni volta che si apre la sezione;
  - `Formato.Num(double, string)`, che restituisce "–" per NaN o infinito;
  - `Formato.Data(DateTime)` (`dd/MM/yyyy HH:mm`) e `Formato.Kg(double)`;
  - `AtletiViewModel(Servizi)`, `StoricoViewModel(Servizi)`.
- **Schermata Atleti** (§13, punto 1):
  - **a sinistra:** ricerca (nome, cognome o squadra), filtro squadra, elenco, pulsante "Nuovo atleta";
  - **a destra, la scheda:**
    - dati modificabili, con data di nascita da calendario;
    - "Salva" ed "Elimina atleta", con conferma che dice quante sessioni si perdono;
    - massa corporea: storico e aggiunta di una misura;
    - ultime 10 sessioni;
    - soglie di perdita personali per esercizio (§9): imposta o rimuovi;
    - riquadro "1RM e profili", che rimanda al piano 5.
- **Correzioni alla schermata Allenamento** (minori del piano 3):
  - `FermaAsync` rimette sempre la schermata in stato "pronta" (`try`/`finally`);
  - gli errori del database (`SqliteException`) diventano un messaggio rosso e non finiscono nel gestore globale;
  - all'apertura della sezione si ricaricano atleti ed esercizi, e la sessione si rifà se l'atleta è stato modificato o eliminato;
  - alla chiusura si aspettano anche i salvataggi in background.

- [ ] **Passo 1: scrivere il codice**

In `src/ErgoSpeed.App/Tema.xaml`, prima di `</ResourceDictionary>`, aggiungere:

```xml
    <BooleanToVisibilityConverter x:Key="Visibile" />
```

`src/ErgoSpeed.App/Formato.cs`:

```csharp
using System.Globalization;

namespace ErgoSpeed.App;

/// <summary>Numeri e date per l'interfaccia; un valore mancante (NaN) diventa "–".</summary>
public static class Formato
{
    public static string Num(double valore, string formato) =>
        double.IsFinite(valore) ? valore.ToString(formato, CultureInfo.CurrentCulture) : "–";

    public static string Data(DateTime d) => d.ToString("dd/MM/yyyy HH:mm", CultureInfo.CurrentCulture);

    public static string Kg(double kg) => $"{Num(kg, "0.#")} kg";
}
```

`src/ErgoSpeed.App/ViewModels/ISezioneAttivabile.cs`:

```csharp
namespace ErgoSpeed.App.ViewModels;

/// <summary>Sezione che ricarica i dati quando viene aperta (altre sezioni possono averli cambiati).</summary>
public interface ISezioneAttivabile
{
    void Attivata();
}
```

`src/ErgoSpeed.App/ViewModels/StoricoViewModel.cs` (segnaposto, sostituito nel Task 5):

```csharp
using CommunityToolkit.Mvvm.ComponentModel;

namespace ErgoSpeed.App.ViewModels;

public sealed partial class StoricoViewModel(Servizi servizi) : ObservableObject
{
    public Servizi Servizi { get; } = servizi;
}
```

`src/ErgoSpeed.App/ViewModels/MainViewModel.cs` (contenuto completo):

```csharp
using System.IO;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using ErgoSpeed.Device;
using ErgoSpeed.Device.Usb;

namespace ErgoSpeed.App.ViewModels;

public sealed record Sezione(string Nome, object Contenuto);

public sealed partial class MainViewModel : ObservableObject
{
    private readonly Servizi _servizi;

    [ObservableProperty]
    private Sezione _sezioneSelezionata;

    [ObservableProperty]
    private string _testoStato = "";

    [ObservableProperty]
    private Brush _coloreStato = Brushes.Gray;

    public MainViewModel(Servizi servizi)
    {
        _servizi = servizi;
        Live = new LiveViewModel(servizi);
        Impostazioni = new ImpostazioniViewModel(servizi);
        Sezioni =
        [
            new Sezione("Allenamento", Live),
            new Sezione("Atleti", new AtletiViewModel(servizi)),
            new Sezione("Profili", new SegnapostoViewModel("Profili",
                "Profili carico-velocità e forza-velocità, 1RM stimato e zone: arrivano con il prossimo aggiornamento.")),
            new Sezione("Storico e report", new StoricoViewModel(servizi)),
            new Sezione("Impostazioni", Impostazioni),
        ];
        _sezioneSelezionata = Sezioni[0];
        servizi.Sensore.StatoCambiato += (_, stato) => Application.Current.Dispatcher.InvokeAsync(() => AggiornaStato(stato));
        AggiornaStato(servizi.Sensore.Stato);
    }

    public IReadOnlyList<Sezione> Sezioni { get; }
    public LiveViewModel Live { get; }
    public ImpostazioniViewModel Impostazioni { get; }

    partial void OnSezioneSelezionataChanged(Sezione value)
    {
        if (value.Contenuto is ISezioneAttivabile sezione) sezione.Attivata();
    }

    private void AggiornaStato(StatoSensore stato)
    {
        string prefisso = _servizi.FileSimulatore is { } f ? $"Simulatore ({Path.GetFileName(f)}): " : "";
        string scheda = _servizi.Sensore is SensoreUsb { TipoScheda: { } tipo } ? $" (scheda tipo {tipo})" : "";
        (TestoStato, ColoreStato) = stato switch
        {
            StatoSensore.Collegato => (prefisso + "Sensore collegato" + scheda, Colori.Verde),
            StatoSensore.Acquisizione => (prefisso + "Acquisizione in corso", Colori.Accento),
            StatoSensore.Errore => (prefisso + "Errore del sensore", Colori.Rosso),
            _ => (prefisso + "Sensore non collegato – ricerca in corso…", Colori.Rosso),
        };
    }
}
```

In `src/ErgoSpeed.App/ViewModels/LiveViewModel.cs`:

1. Aggiungere `using Microsoft.Data.Sqlite;`. Cambiare la dichiarazione della classe in `public sealed partial class LiveViewModel : ObservableObject, ISezioneAttivabile`.
2. Sostituire `public IReadOnlyList<Esercizio> Esercizi { get; }` con `public ObservableCollection<Esercizio> Esercizi { get; } = [];`. Nel costruttore, sostituire `Esercizi = servizi.Archivio.Esercizi();` con `foreach (var e in servizi.Archivio.Esercizi()) Esercizi.Add(e);`.
3. Dopo il metodo `FermaSeInCorsoAsync` aggiungere:

```csharp
    /// <summary>All'apertura della sezione: atleti ed esercizi possono essere cambiati nelle altre schermate.</summary>
    public void Attivata()
    {
        if (SerieInCorso) return;
        try
        {
            long? atleta = AtletaSelezionato?.Id, esercizio = EsercizioSelezionato?.Id;
            string massa = MassaCorporeaTesto;
            Atleti.Clear();
            foreach (var a in _servizi.Archivio.Atleti()) Atleti.Add(a);
            Esercizi.Clear();
            foreach (var e in _servizi.Archivio.Esercizi()) Esercizi.Add(e);
            AtletaSelezionato = Atleti.FirstOrDefault(a => a.Id == atleta);
            EsercizioSelezionato = Esercizi.FirstOrDefault(e => e.Id == esercizio) ?? Esercizi.FirstOrDefault();
            if (AtletaSelezionato is not null) MassaCorporeaTesto = massa;
            // atleta modificato o eliminato: la prossima serie apre una sessione nuova con i dati aggiornati
            if (_sessione is not null && _sessione.Atleta != AtletaSelezionato) _sessione = null;
        }
        catch (SqliteException e)
        {
            MostraMessaggio($"Archivio non disponibile: {e.Message}", errore: true);
        }
    }
```

4. In `FermaSeInCorsoAsync`, dopo `await FermaAsync();`, aggiungere la riga:

```csharp
        if (_sessione is not null) await _sessione.AttendiSalvataggiAsync();
```

5. In `CreaAtleta` sostituire `catch (ArgumentException e)` con `catch (Exception e) when (e is ArgumentException or SqliteException)`.
6. In `AvviaAsync` sostituire `catch (Exception e) when (e is ArgumentException or InvalidOperationException)` con `catch (Exception e) when (e is ArgumentException or InvalidOperationException or SqliteException)`.
7. Sostituire tutto il metodo `FermaAsync` con:

```csharp
    private async Task FermaAsync()
    {
        if (_sessione is null) return;
        _timer.Stop();
        try
        {
            await _sessione.FermaSerieAsync();
        }
        catch (Exception e) when (e is InvalidOperationException or SqliteException)
        {
            MostraMessaggio(e.Message, errore: true);
        }
        finally
        {
            // qualunque cosa succeda la schermata torna pronta per la serie successiva
            SerieInCorso = false;
        }
    }
```

`src/ErgoSpeed.App/ViewModels/AtletiViewModel.cs`:

```csharp
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.App.ViewModels;

public sealed record RigaMassa(string Data, string Kg);

public sealed record RigaSessioneAtleta(string Data, string Esercizi, string Serie, string Note);

public sealed partial class AtletiViewModel : ObservableObject, ISezioneAttivabile
{
    public const string TutteLeSquadre = "Tutte le squadre";

    private readonly Servizi _servizi;
    private List<Atleta> _tutti = [];
    private bool _nuovo;

    [ObservableProperty] private string _ricerca = "";
    [ObservableProperty] private string _squadraFiltro = TutteLeSquadre;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SchedaVisibile), nameof(TitoloScheda), nameof(AtletaEsistente))]
    private Atleta? _atletaSelezionato;

    [ObservableProperty] private string _nome = "";
    [ObservableProperty] private string _cognome = "";
    [ObservableProperty] private string _squadra = "";
    [ObservableProperty] private DateTime? _dataNascita;
    [ObservableProperty] private string _note = "";
    [ObservableProperty] private string _nuovaMassaTesto = "";
    [ObservableProperty] private Esercizio? _esercizioSoglia;
    [ObservableProperty] private string _sogliaPersonaleTesto = "";
    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio;

    public AtletiViewModel(Servizi servizi)
    {
        _servizi = servizi;
        _coloreMessaggio = Colori.TestoSecondario;
    }

    public ObservableCollection<Atleta> Atleti { get; } = [];
    public ObservableCollection<string> Squadre { get; } = [];
    public ObservableCollection<RigaMassa> StoricoMassa { get; } = [];
    public ObservableCollection<RigaSessioneAtleta> UltimeSessioni { get; } = [];
    public ObservableCollection<Esercizio> Esercizi { get; } = [];

    public bool SchedaVisibile => AtletaSelezionato is not null || _nuovo;
    public bool AtletaEsistente => AtletaSelezionato is not null;
    public string TitoloScheda => AtletaSelezionato?.NomeCompleto ?? "Nuovo atleta";

    public void Attivata()
    {
        long? selezionato = AtletaSelezionato?.Id;
        try
        {
            _tutti = _servizi.Archivio.Atleti().ToList();
            string squadra = SquadraFiltro;
            Squadre.Clear();
            Squadre.Add(TutteLeSquadre);
            foreach (var s in _servizi.Archivio.Squadre()) Squadre.Add(s);
            SquadraFiltro = Squadre.Contains(squadra) ? squadra : TutteLeSquadre;
            Esercizi.Clear();
            foreach (var e in _servizi.Archivio.Esercizi()) Esercizi.Add(e);
            EsercizioSoglia ??= Esercizi.FirstOrDefault();
            Filtra();
            AtletaSelezionato = Atleti.FirstOrDefault(a => a.Id == selezionato);
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
        }
    }

    partial void OnRicercaChanged(string value) => Filtra();

    partial void OnSquadraFiltroChanged(string value) => Filtra();

    partial void OnAtletaSelezionatoChanged(Atleta? value)
    {
        if (value is not null) _nuovo = false;
        OnPropertyChanged(nameof(SchedaVisibile));
        Nome = value?.Nome ?? "";
        Cognome = value?.Cognome ?? "";
        Squadra = value?.Squadra ?? "";
        DataNascita = value?.DataNascita?.ToDateTime(TimeOnly.MinValue);
        Note = value?.Note ?? "";
        CaricaDettagli();
    }

    partial void OnEsercizioSogliaChanged(Esercizio? value) => CaricaSogliaPersonale();

    [RelayCommand]
    private void Nuovo()
    {
        AtletaSelezionato = null;
        _nuovo = true;
        OnPropertyChanged(nameof(SchedaVisibile));
        Mostra("Scrivi i dati del nuovo atleta e premi Salva.", errore: false);
    }

    [RelayCommand]
    private void Salva()
    {
        try
        {
            DateOnly? nascita = DataNascita is { } d ? DateOnly.FromDateTime(d) : null;
            long id;
            if (AtletaSelezionato is { } atleta)
            {
                id = atleta.Id;
                _servizi.Archivio.AggiornaAtleta(new Atleta(id, Nome, Cognome, Squadra, nascita, Note));
            }
            else
            {
                id = _servizi.Archivio.CreaAtleta(Nome, Cognome, Squadra, nascita, Note);
            }
            _nuovo = false;
            AtletaSelezionato = null;
            Attivata();
            AtletaSelezionato = Atleti.FirstOrDefault(a => a.Id == id) ?? _tutti.FirstOrDefault(a => a.Id == id);
            Mostra("Dati dell'atleta salvati.", errore: false);
        }
        catch (Exception e) when (e is ArgumentException or SqliteException)
        {
            Mostra(e.Message, errore: true);
        }
    }

    [RelayCommand]
    private void Elimina()
    {
        if (AtletaSelezionato is not { } atleta) return;
        try
        {
            int sessioni = _servizi.Archivio.Sessioni(new FiltroSessioni(AtletaId: atleta.Id)).Count;
            var risposta = MessageBox.Show(
                $"Eliminare {atleta.NomeCompleto}?\n\nVerranno cancellate anche le sue {sessioni} sessioni con tutte le serie, " +
                "lo storico della massa corporea e le soglie personali. L'operazione non si può annullare.",
                "Elimina atleta", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (risposta != MessageBoxResult.Yes) return;
            _servizi.Archivio.EliminaAtleta(atleta.Id);
            AtletaSelezionato = null;
            Attivata();
            Mostra($"{atleta.NomeCompleto} eliminato.", errore: false);
        }
        catch (SqliteException e)
        {
            Mostra(e.Message, errore: true);
        }
    }

    [RelayCommand]
    private void AggiungiMassa()
    {
        if (AtletaSelezionato is not { } atleta) return;
        if (!Numeri.ProvaLeggi(NuovaMassaTesto, out double kg))
        {
            Mostra("Inserisci la massa in kg, ad esempio 78,5.", errore: true);
            return;
        }
        try
        {
            _servizi.Archivio.RegistraMassaCorporea(atleta.Id, DateTime.Now, kg);
            NuovaMassaTesto = "";
            CaricaDettagli();
            Mostra("Massa corporea registrata.", errore: false);
        }
        catch (Exception e) when (e is ArgumentException or SqliteException)
        {
            Mostra(e.Message, errore: true);
        }
    }

    [RelayCommand]
    private void SalvaSoglia()
    {
        if (AtletaSelezionato is not { } atleta || EsercizioSoglia is not { } esercizio) return;
        if (!Numeri.ProvaLeggi(SogliaPersonaleTesto, out double percentuale))
        {
            Mostra("Inserisci la soglia in %, ad esempio 15.", errore: true);
            return;
        }
        try
        {
            _servizi.Archivio.ImpostaSogliaAtletaEsercizio(atleta.Id, esercizio.Id, percentuale / 100);
            Mostra($"Soglia personale per {esercizio.Nome}: {Formato.Num(percentuale, "0.#")}%.", errore: false);
        }
        catch (Exception e) when (e is ArgumentException or SqliteException)
        {
            Mostra(e.Message, errore: true);
        }
    }

    [RelayCommand]
    private void RimuoviSoglia()
    {
        if (AtletaSelezionato is not { } atleta || EsercizioSoglia is not { } esercizio) return;
        try
        {
            _servizi.Archivio.ImpostaSogliaAtletaEsercizio(atleta.Id, esercizio.Id, null);
            CaricaSogliaPersonale();
            Mostra($"Per {esercizio.Nome} vale di nuovo la soglia dell'esercizio o quella generale.", errore: false);
        }
        catch (SqliteException e)
        {
            Mostra(e.Message, errore: true);
        }
    }

    private void Filtra()
    {
        string testo = Ricerca.Trim();
        var visibili = _tutti.Where(a =>
            (SquadraFiltro == TutteLeSquadre || string.Equals(a.Squadra, SquadraFiltro, StringComparison.OrdinalIgnoreCase)) &&
            (testo.Length == 0 || a.NomeCompleto.Contains(testo, StringComparison.CurrentCultureIgnoreCase) ||
             (a.Squadra?.Contains(testo, StringComparison.CurrentCultureIgnoreCase) ?? false)));
        long? selezionato = AtletaSelezionato?.Id;
        Atleti.Clear();
        foreach (var a in visibili) Atleti.Add(a);
        if (selezionato is not null) AtletaSelezionato = Atleti.FirstOrDefault(a => a.Id == selezionato);
    }

    private void CaricaDettagli()
    {
        StoricoMassa.Clear();
        UltimeSessioni.Clear();
        if (AtletaSelezionato is not { } atleta) return;
        try
        {
            foreach (var m in _servizi.Archivio.StoricoMassa(atleta.Id))
                StoricoMassa.Add(new RigaMassa(m.Data.ToString("dd/MM/yyyy", CultureInfo.CurrentCulture), Formato.Kg(m.Kg)));
            foreach (var s in _servizi.Archivio.Sessioni(new FiltroSessioni(AtletaId: atleta.Id), limite: 10))
                UltimeSessioni.Add(new RigaSessioneAtleta(Formato.Data(s.DataOra), s.Esercizi, $"{s.NumeroSerie} serie", s.Note ?? ""));
            CaricaSogliaPersonale();
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
        }
    }

    private void CaricaSogliaPersonale()
    {
        if (AtletaSelezionato is not { } atleta || EsercizioSoglia is not { } esercizio)
        {
            SogliaPersonaleTesto = "";
            return;
        }
        double? soglia = _servizi.Archivio.SogliaAtletaEsercizio(atleta.Id, esercizio.Id);
        SogliaPersonaleTesto = soglia is { } s ? Formato.Num(s * 100, "0.#") : "";
    }

    private void Mostra(string testo, bool errore)
    {
        Messaggio = testo;
        ColoreMessaggio = errore ? Colori.Rosso : Colori.TestoSecondario;
    }
}
```

`src/ErgoSpeed.App/Views/AtletiView.xaml`:

```xml
<UserControl x:Class="ErgoSpeed.App.Views.AtletiView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
    <UserControl.Resources>
        <Style TargetType="Button" BasedOn="{StaticResource {x:Type Button}}">
            <Setter Property="MinHeight" Value="48" />
            <Setter Property="Padding" Value="18,6" />
            <Setter Property="FontSize" Value="16" />
            <Setter Property="Margin" Value="0,0,8,0" />
        </Style>
        <Style TargetType="TextBox" BasedOn="{StaticResource {x:Type TextBox}}">
            <Setter Property="MinHeight" Value="44" />
            <Setter Property="FontSize" Value="17" />
            <Setter Property="VerticalContentAlignment" Value="Center" />
        </Style>
        <Style x:Key="Etichetta" TargetType="TextBlock">
            <Setter Property="Foreground" Value="{StaticResource TestoSecondario}" />
            <Setter Property="FontSize" Value="13" />
            <Setter Property="Margin" Value="0,10,0,4" />
        </Style>
        <Style x:Key="Titolo" TargetType="TextBlock">
            <Setter Property="FontSize" Value="20" />
            <Setter Property="FontWeight" Value="SemiBold" />
            <Setter Property="Margin" Value="0,22,0,6" />
        </Style>
    </UserControl.Resources>
    <Grid>
        <Grid.ColumnDefinitions>
            <ColumnDefinition Width="340" />
            <ColumnDefinition Width="*" />
        </Grid.ColumnDefinitions>
        <Grid.RowDefinitions>
            <RowDefinition Height="*" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>

        <DockPanel Grid.Column="0" Margin="0,0,24,0">
            <TextBlock DockPanel.Dock="Top" Text="Atleti" FontSize="32" FontWeight="SemiBold" />
            <TextBlock DockPanel.Dock="Top" Style="{StaticResource Etichetta}" Text="Cerca per nome, cognome o squadra" />
            <TextBox DockPanel.Dock="Top" Text="{Binding Ricerca, UpdateSourceTrigger=PropertyChanged}" />
            <ComboBox DockPanel.Dock="Top" Margin="0,8,0,8" MinHeight="44" FontSize="17"
                      ItemsSource="{Binding Squadre}" SelectedItem="{Binding SquadraFiltro}" />
            <Button DockPanel.Dock="Bottom" Content="Nuovo atleta" Margin="0,8,0,0" Command="{Binding NuovoCommand}" />
            <ListBox ItemsSource="{Binding Atleti}" SelectedItem="{Binding AtletaSelezionato}" FontSize="18">
                <ListBox.ItemTemplate>
                    <DataTemplate>
                        <StackPanel Margin="4,6">
                            <TextBlock Text="{Binding NomeCompleto}" />
                            <TextBlock Text="{Binding Squadra}" FontSize="13" Foreground="{StaticResource TestoSecondario}" />
                        </StackPanel>
                    </DataTemplate>
                </ListBox.ItemTemplate>
            </ListBox>
        </DockPanel>

        <ScrollViewer Grid.Column="1" VerticalScrollBarVisibility="Auto"
                      Visibility="{Binding SchedaVisibile, Converter={StaticResource Visibile}}">
            <StackPanel MaxWidth="900" HorizontalAlignment="Left">
                <TextBlock Text="{Binding TitoloScheda}" FontSize="28" FontWeight="SemiBold" />

                <WrapPanel>
                    <StackPanel Margin="0,0,16,0">
                        <TextBlock Style="{StaticResource Etichetta}" Text="Nome" />
                        <TextBox Width="200" Text="{Binding Nome, UpdateSourceTrigger=PropertyChanged}" />
                    </StackPanel>
                    <StackPanel Margin="0,0,16,0">
                        <TextBlock Style="{StaticResource Etichetta}" Text="Cognome" />
                        <TextBox Width="220" Text="{Binding Cognome, UpdateSourceTrigger=PropertyChanged}" />
                    </StackPanel>
                    <StackPanel Margin="0,0,16,0">
                        <TextBlock Style="{StaticResource Etichetta}" Text="Squadra" />
                        <TextBox Width="200" Text="{Binding Squadra, UpdateSourceTrigger=PropertyChanged}" />
                    </StackPanel>
                    <StackPanel>
                        <TextBlock Style="{StaticResource Etichetta}" Text="Data di nascita (facoltativa)" />
                        <DatePicker Width="200" MinHeight="44" FontSize="17" SelectedDate="{Binding DataNascita}" />
                    </StackPanel>
                </WrapPanel>
                <TextBlock Style="{StaticResource Etichetta}" Text="Note" />
                <TextBox Text="{Binding Note, UpdateSourceTrigger=PropertyChanged}" MinHeight="70" TextWrapping="Wrap"
                         AcceptsReturn="True" VerticalContentAlignment="Top" />
                <StackPanel Orientation="Horizontal" Margin="0,12,0,0">
                    <Button Content="Salva" MinWidth="160" Background="{StaticResource Accento}"
                            Foreground="{StaticResource TestoSuColore}" Command="{Binding SalvaCommand}" />
                    <Button Content="Elimina atleta" Command="{Binding EliminaCommand}"
                            Visibility="{Binding AtletaEsistente, Converter={StaticResource Visibile}}" />
                </StackPanel>

                <StackPanel Visibility="{Binding AtletaEsistente, Converter={StaticResource Visibile}}">
                    <TextBlock Style="{StaticResource Titolo}" Text="Massa corporea" />
                    <StackPanel Orientation="Horizontal">
                        <TextBox Width="120" Text="{Binding NuovaMassaTesto, UpdateSourceTrigger=PropertyChanged}" />
                        <Button Content="Registra (kg)" Margin="8,0,0,0" Command="{Binding AggiungiMassaCommand}" />
                    </StackPanel>
                    <DataGrid ItemsSource="{Binding StoricoMassa}" IsReadOnly="True" AutoGenerateColumns="False" FontSize="16"
                              HeadersVisibility="Column" MaxHeight="200" Margin="0,8,0,0" HorizontalAlignment="Left">
                        <DataGrid.Columns>
                            <DataGridTextColumn Header="Data" Binding="{Binding Data}" />
                            <DataGridTextColumn Header="Massa" Binding="{Binding Kg}" />
                        </DataGrid.Columns>
                    </DataGrid>

                    <TextBlock Style="{StaticResource Titolo}" Text="Ultime sessioni" />
                    <DataGrid ItemsSource="{Binding UltimeSessioni}" IsReadOnly="True" AutoGenerateColumns="False" FontSize="16"
                              HeadersVisibility="Column" MaxHeight="320">
                        <DataGrid.Columns>
                            <DataGridTextColumn Header="Data" Binding="{Binding Data}" />
                            <DataGridTextColumn Header="Esercizi" Binding="{Binding Esercizi}" />
                            <DataGridTextColumn Header="Serie" Binding="{Binding Serie}" />
                            <DataGridTextColumn Header="Note" Binding="{Binding Note}" Width="*" />
                        </DataGrid.Columns>
                    </DataGrid>

                    <TextBlock Style="{StaticResource Titolo}" Text="Soglia di perdita personale" />
                    <TextBlock Style="{StaticResource Etichetta}"
                               Text="Vale solo per questo atleta e questo esercizio; vuota = soglia dell'esercizio o generale." />
                    <StackPanel Orientation="Horizontal">
                        <ComboBox Width="240" MinHeight="44" FontSize="17" ItemsSource="{Binding Esercizi}"
                                  SelectedItem="{Binding EsercizioSoglia}" DisplayMemberPath="Nome" />
                        <TextBox Width="90" Margin="8,0,0,0" Text="{Binding SogliaPersonaleTesto, UpdateSourceTrigger=PropertyChanged}" />
                        <TextBlock Text="%" FontSize="17" VerticalAlignment="Center" Margin="6,0,12,0" />
                        <Button Content="Imposta" Command="{Binding SalvaSogliaCommand}" />
                        <Button Content="Rimuovi" Command="{Binding RimuoviSogliaCommand}" />
                    </StackPanel>

                    <TextBlock Style="{StaticResource Titolo}" Text="1RM e profili" />
                    <TextBlock FontSize="16" Foreground="{StaticResource TestoSecondario}" TextWrapping="Wrap"
                               Text="1RM stimato e indicatori forza-velocità per esercizio, con l'andamento nel tempo, arrivano con i profili nel prossimo aggiornamento." />
                </StackPanel>
            </StackPanel>
        </ScrollViewer>

        <TextBlock Grid.Row="1" Grid.ColumnSpan="2" Text="{Binding Messaggio}" Foreground="{Binding ColoreMessaggio}"
                   FontSize="16" TextWrapping="Wrap" Margin="0,10,0,0" />
    </Grid>
</UserControl>
```

`src/ErgoSpeed.App/Views/AtletiView.xaml.cs`:

```csharp
using System.Windows.Controls;

namespace ErgoSpeed.App.Views;

public partial class AtletiView : UserControl
{
    public AtletiView() => InitializeComponent();
}
```

In `src/ErgoSpeed.App/MainWindow.xaml`, dentro `<Window.Resources>`, aggiungere:

```xml
        <DataTemplate DataType="{x:Type vm:AtletiViewModel}">
            <v:AtletiView />
        </DataTemplate>
```

- [ ] **Passo 2: compilare e provare**

Comandi: `dotnet build`, poi `dotnet test`.
Atteso: 0 avvisi, suite verde.

Poi avviare l'app con il simulatore e provare velocemente queste cose:
1. Creare un atleta dalla scheda.
2. Modificargli la squadra: compare nel filtro.
3. Registrare una massa corporea.
4. Impostare una soglia personale del 15% per lo squat, poi rimuoverla.
5. Tornare su Allenamento: l'atleta è nell'elenco con il nome aggiornato.

Il programma va chiuso con la X prima di compilare di nuovo.

- [ ] **Passo 3: commit**

```powershell
git add -A
git commit -m "Schermata Atleti con scheda, massa corporea, sessioni e soglie personali; sezioni che si ricaricano; correzioni della schermata Allenamento" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 5: Schermata Storico e finestra di importazione

**File:**
- Sostituire: `src/ErgoSpeed.App/ViewModels/StoricoViewModel.cs`.
- Creare:
  - `ViewModels/ImportaViewModel.cs`;
  - `Views/StoricoView.xaml(.cs)`, `Views/ImportaWindow.xaml(.cs)`.
- Modificare: `MainWindow.xaml`, per il template.

**Interfacce:**
- Usa: Task 1 (`Sessioni`, `SerieDellaSessione`, `LeggiSerie`, `AggiornaNoteSessione`, `EliminaSessione`, `GiaImportato`); Task 2 (`FormatoRiepilogo`, `Importazione`, `TipoFileVecchio`); `Formato`, `Colori`.
- Produce:
  - `StoricoViewModel : ISezioneAttivabile`, con l'evento `SerieCaricata(SerieSalvata?)` per i grafici;
  - `ImportaViewModel(Servizi, string percorso)`, con `Esito` e l'evento `Chiudi(bool)`.
- **Schermata Storico** (§13, punto 4):
  - **filtri:** atleta, esercizio, dal giorno, al giorno; ogni cambio ricarica l'elenco;
  - **elenco:** al massimo 500 sessioni, con un avviso se ce ne sono di più;
  - **dettaglio della sessione:** note modificabili, elenco delle serie;
  - **serie selezionata:** tabella delle ripetizioni, barre della metrica e traccia della posizione nel tempo. La traccia manca per i riepiloghi importati, che non hanno campioni;
  - **pulsanti:** "Importa file del vecchio ErgoSpeed…" ed "Elimina sessione", con conferma.
- **Confronto tra due sessioni ed esportazioni:** piano 6.
- **Finestra di importazione:**
  - riconosce il tipo di file e spiega cosa succederà;
  - chiede atleta, massa (proposta l'ultima), esercizio (per il riepilogo proposto dal nome nel file), carico (solo per il grezzo) e data e ora (dal nome del file, dal riepilogo o dalla data del file);
  - se il file risulta già importato, mostra un avviso e una casella di conferma.

- [ ] **Passo 1: scrivere il codice**

`src/ErgoSpeed.App/ViewModels/StoricoViewModel.cs` (contenuto completo):

```csharp
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace ErgoSpeed.App.ViewModels;

/// <summary>Voce di un filtro: Id null = tutti.</summary>
public sealed record Voce(string Nome, long? Id);

public sealed class RigaSessione(RiepilogoSessione s)
{
    public long Id => s.Id;
    public RiepilogoSessione Dati => s;
    public string Data => Formato.Data(s.DataOra);
    public string Atleta => s.NomeAtleta;
    public string Tipo => s.Tipo == TipoSessione.Profilo ? "Profilo" : "Allenamento";
    public string Esercizi => s.Esercizi;
    public int Serie => s.NumeroSerie;
    public string Massa => Formato.Kg(s.MassaCorporeaKg);
    public string Importata => s.Importata ? "importata" : "";
    public string Note => s.Note ?? "";
}

public sealed class RigaSerie(RiepilogoSerie s)
{
    public long Id => s.Id;
    public int Ordine => s.Ordine;
    public string Esercizio => s.NomeEsercizio;
    public string Carico => Formato.Kg(s.CaricoKg);
    public string Stato => s.Stato == StatoSerie.Interrotta ? "interrotta" : "completa";
    public string Origine => s.Origine switch
    {
        OrigineSerie.ImportataGrezza => "da file grezzo",
        OrigineSerie.ImportataRiepilogo => "da riepilogo (misure del vecchio programma)",
        _ => "acquisita",
    };
    public int Ripetizioni => s.RipetizioniValide;
    public string Migliore => s.Migliore is { } v
        ? $"{Formato.Num(v, "0.00")} m/s ({(s.Metrica == MetricaPrincipale.Mpv ? "MPV" : "V media")})" : "–";
}

public sealed class RigaRipetizioneStorico(RipetizioneArchiviata r, MetricaPrincipale metrica)
{
    public int Numero => r.Misure.Numero;
    public string Metrica => Formato.Num(r.Misure.Valore(metrica), "0.00");
    public string Mpv => Formato.Num(r.Misure.Propulsiva.MpvMs, "0.00");
    public string VelocitaMedia => Formato.Num(r.Misure.Concentrica.VelocitaMediaMs, "0.00");
    public string VelocitaPicco => Formato.Num(r.Misure.Concentrica.VelocitaPiccoMs, "0.00");
    public string Ampiezza => Formato.Num(r.Misure.Concentrica.AmpiezzaMm, "0");
    public string Durata => Formato.Num(r.Misure.Concentrica.DurataS, "0.00");
    public string DurataPropulsiva => Formato.Num(r.Misure.Propulsiva.DurataPropulsivaS, "0.00");
    public string Potenza => Formato.Num(r.Misure.Propulsiva.PotenzaMediaW, "0");
    public string Perdita => r.Esclusa ? "esclusa" : r.Perdita is { } p ? Formato.Num(Math.Max(0, p) * 100, "0") + "%" : "";
    public Brush Colore => r.Esclusa ? Colori.TestoSecondario : Colori.Testo;
}

public sealed partial class StoricoViewModel : ObservableObject, ISezioneAttivabile
{
    public const int Limite = 500;

    private readonly Servizi _servizi;
    private bool _caricamento;

    [ObservableProperty] private Voce? _atletaFiltro;
    [ObservableProperty] private Voce? _esercizioFiltro;
    [ObservableProperty] private DateTime? _da;
    [ObservableProperty] private DateTime? _a;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SessioneAperta))]
    private RigaSessione? _sessioneSelezionata;

    [ObservableProperty] private RigaSerie? _serieSelezionata;
    [ObservableProperty] private string _noteSessione = "";
    [ObservableProperty] private string _riepilogoElenco = "";
    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio;

    public StoricoViewModel(Servizi servizi)
    {
        _servizi = servizi;
        _coloreMessaggio = Colori.TestoSecondario;
    }

    public ObservableCollection<Voce> FiltriAtleta { get; } = [];
    public ObservableCollection<Voce> FiltriEsercizio { get; } = [];
    public ObservableCollection<RigaSessione> Sessioni { get; } = [];
    public ObservableCollection<RigaSerie> Serie { get; } = [];
    public ObservableCollection<RigaRipetizioneStorico> Ripetizioni { get; } = [];

    public bool SessioneAperta => SessioneSelezionata is not null;

    /// <summary>Per i grafici della vista; null = nessuna serie selezionata.</summary>
    public event EventHandler<SerieSalvata?>? SerieCaricata;

    public void Attivata()
    {
        try
        {
            _caricamento = true;
            long? atleta = AtletaFiltro?.Id, esercizio = EsercizioFiltro?.Id;
            FiltriAtleta.Clear();
            FiltriAtleta.Add(new Voce("Tutti gli atleti", null));
            foreach (var a in _servizi.Archivio.Atleti()) FiltriAtleta.Add(new Voce(a.NomeCompleto, a.Id));
            FiltriEsercizio.Clear();
            FiltriEsercizio.Add(new Voce("Tutti gli esercizi", null));
            foreach (var e in _servizi.Archivio.Esercizi()) FiltriEsercizio.Add(new Voce(e.Nome, e.Id));
            AtletaFiltro = FiltriAtleta.FirstOrDefault(v => v.Id == atleta) ?? FiltriAtleta[0];
            EsercizioFiltro = FiltriEsercizio.FirstOrDefault(v => v.Id == esercizio) ?? FiltriEsercizio[0];
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
        }
        finally
        {
            _caricamento = false;
        }
        CaricaSessioni();
    }

    partial void OnAtletaFiltroChanged(Voce? value) => CaricaSessioni();
    partial void OnEsercizioFiltroChanged(Voce? value) => CaricaSessioni();
    partial void OnDaChanged(DateTime? value) => CaricaSessioni();
    partial void OnAChanged(DateTime? value) => CaricaSessioni();

    partial void OnSessioneSelezionataChanged(RigaSessione? value)
    {
        Serie.Clear();
        Ripetizioni.Clear();
        SerieCaricata?.Invoke(this, null);
        NoteSessione = value?.Note ?? "";
        if (value is null) return;
        try
        {
            foreach (var s in _servizi.Archivio.SerieDellaSessione(value.Id)) Serie.Add(new RigaSerie(s));
            SerieSelezionata = Serie.FirstOrDefault();
        }
        catch (SqliteException e)
        {
            Mostra(e.Message, errore: true);
        }
    }

    partial void OnSerieSelezionataChanged(RigaSerie? value)
    {
        Ripetizioni.Clear();
        if (value is null)
        {
            SerieCaricata?.Invoke(this, null);
            return;
        }
        try
        {
            var serie = _servizi.Archivio.LeggiSerie(value.Id);
            foreach (var r in serie.Ripetizioni) Ripetizioni.Add(new RigaRipetizioneStorico(r, serie.Metrica));
            SerieCaricata?.Invoke(this, serie);
        }
        catch (Exception e) when (e is SqliteException or KeyNotFoundException or NotSupportedException)
        {
            Mostra($"Serie non leggibile: {e.Message}", errore: true);
        }
    }

    [RelayCommand]
    private void AzzeraFiltri()
    {
        _caricamento = true;
        AtletaFiltro = FiltriAtleta.FirstOrDefault();
        EsercizioFiltro = FiltriEsercizio.FirstOrDefault();
        Da = A = null;
        _caricamento = false;
        CaricaSessioni();
    }

    [RelayCommand]
    private void SalvaNote()
    {
        if (SessioneSelezionata is not { } s) return;
        try
        {
            _servizi.Archivio.AggiornaNoteSessione(s.Id, NoteSessione);
            CaricaSessioni();
            Mostra("Note salvate.", errore: false);
        }
        catch (SqliteException e)
        {
            Mostra(e.Message, errore: true);
        }
    }

    [RelayCommand]
    private void EliminaSessione()
    {
        if (SessioneSelezionata is not { } s) return;
        var risposta = MessageBox.Show(
            $"Eliminare la sessione di {s.Atleta} del {s.Data}?\n\nVerranno cancellate le sue {s.Serie} serie con ripetizioni " +
            "e campioni. L'operazione non si può annullare.",
            "Elimina sessione", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (risposta != MessageBoxResult.Yes) return;
        try
        {
            _servizi.Archivio.EliminaSessione(s.Id);
            SessioneSelezionata = null;
            CaricaSessioni();
            Mostra("Sessione eliminata.", errore: false);
        }
        catch (SqliteException e)
        {
            Mostra(e.Message, errore: true);
        }
    }

    [RelayCommand]
    private void Importa()
    {
        var dialogo = new OpenFileDialog
        {
            Title = "File del vecchio ErgoSpeed da importare",
            Filter = "File di ErgoSpeed (*.csv)|*.csv|Tutti i file (*.*)|*.*",
        };
        if (dialogo.ShowDialog() != true) return;
        var vm = new ImportaViewModel(_servizi, dialogo.FileName);
        var finestra = new Views.ImportaWindow(vm) { Owner = Application.Current.MainWindow };
        if (finestra.ShowDialog() != true || vm.Esito is not { } esito) return;
        Attivata();
        SessioneSelezionata = Sessioni.FirstOrDefault(r => r.Id == esito.SessioneId);
        Mostra(vm.Messaggio, errore: false);
    }

    private void CaricaSessioni()
    {
        if (_caricamento) return;
        try
        {
            var filtro = new FiltroSessioni(AtletaFiltro?.Id, EsercizioFiltro?.Id, Da, A);
            var elenco = _servizi.Archivio.Sessioni(filtro, Limite + 1);
            long? selezionata = SessioneSelezionata?.Id;
            Sessioni.Clear();
            foreach (var s in elenco.Take(Limite)) Sessioni.Add(new RigaSessione(s));
            RiepilogoElenco = elenco.Count > Limite
                ? $"Mostrate le ultime {Limite} sessioni: restringi i filtri per vedere le altre."
                : $"{Sessioni.Count} sessioni";
            SessioneSelezionata = Sessioni.FirstOrDefault(r => r.Id == selezionata);
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
        }
    }

    private void Mostra(string testo, bool errore)
    {
        Messaggio = testo;
        ColoreMessaggio = errore ? Colori.Rosso : Colori.TestoSecondario;
    }
}
```

`src/ErgoSpeed.App/ViewModels/ImportaViewModel.cs`:

```csharp
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Analysis.Formati;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.App.ViewModels;

public sealed partial class ImportaViewModel : ObservableObject
{
    private static readonly string[] FormatiData = ["dd/MM/yyyy HH:mm", "d/M/yyyy H:mm", "dd/MM/yyyy", "d/M/yyyy"];
    private static readonly CultureInfo Italiano = CultureInfo.GetCultureInfo("it-IT");

    private readonly Servizi _servizi;

    [ObservableProperty] private Atleta? _atletaSelezionato;
    [ObservableProperty] private Esercizio? _esercizioSelezionato;
    [ObservableProperty] private string _massaTesto = "";
    [ObservableProperty] private string _caricoTesto = "";
    [ObservableProperty] private string _dataOraTesto = "";
    [ObservableProperty] private bool _ancheSeGiaImportato;
    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio;

    public ImportaViewModel(Servizi servizi, string percorso)
    {
        _servizi = servizi;
        _coloreMessaggio = Colori.TestoSecondario;
        Percorso = percorso;
        foreach (var a in servizi.Archivio.Atleti()) Atleti.Add(a);
        Esercizi = servizi.Archivio.Esercizi();
        DateTime? data = null;
        try
        {
            Tipo = FormatoRiepilogo.Riconosci(percorso);
            if (Tipo == TipoFileVecchio.Riepilogo)
            {
                var riepilogo = FormatoRiepilogo.LeggiFile(percorso);
                data = riepilogo.DataOra;
                var prima = riepilogo.Righe[0];
                _esercizioSelezionato = Esercizi.FirstOrDefault(e =>
                    e.Nome.StartsWith(prima.Esercizio, StringComparison.CurrentCultureIgnoreCase));
                string carichi = string.Join(", ", riepilogo.Righe.Select(r => r.CaricoKg).Distinct()
                    .Select(c => Formato.Num(c, "0.#")));
                Descrizione = $"Riepilogo del vecchio programma: atleta «{prima.Nome}», esercizio «{prima.Esercizio}», " +
                              $"{riepilogo.Righe.Count} ripetizioni, carichi {carichi} kg. Le misure si importano come sono " +
                              "(velocità media, senza MPV né fase propulsiva) e restano marcate come importate.";
            }
            else if (Tipo == TipoFileVecchio.Grezzo)
            {
                data = Importazione.DataDalNome(percorso);
                Descrizione = "Registrazione grezza del vecchio programma: le ripetizioni vengono ricalcolate con il nuovo " +
                              "algoritmo. Indica esercizio e carico.";
            }
            else
            {
                Descrizione = "Il file non è né una registrazione né un riepilogo del vecchio ErgoSpeed: non si può importare.";
            }
            data ??= File.GetLastWriteTime(percorso);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException)
        {
            Tipo = TipoFileVecchio.Sconosciuto;
            Descrizione = $"Il file non si può leggere: {e.Message}";
        }
        _dataOraTesto = data?.ToString("dd/MM/yyyy HH:mm", Italiano) ?? "";
        _esercizioSelezionato ??= Esercizi.FirstOrDefault();
        GiaImportato = Tipo != TipoFileVecchio.Sconosciuto && servizi.Archivio.GiaImportato(Path.GetFullPath(percorso));
    }

    public string Percorso { get; }
    public string NomeFile => Path.GetFileName(Percorso);
    public TipoFileVecchio Tipo { get; }
    public string Descrizione { get; } = "";
    public bool Importabile => Tipo != TipoFileVecchio.Sconosciuto;
    public bool CaricoVisibile => Tipo == TipoFileVecchio.Grezzo;
    public bool GiaImportato { get; }
    public ObservableCollection<Atleta> Atleti { get; } = [];
    public IReadOnlyList<Esercizio> Esercizi { get; }
    public EsitoImportazione? Esito { get; private set; }

    /// <summary>true = importazione riuscita, la finestra si chiude.</summary>
    public event EventHandler<bool>? Chiudi;

    partial void OnAtletaSelezionatoChanged(Atleta? value)
    {
        if (value is not null && _servizi.Archivio.UltimaMassaCorporea(value.Id) is { } kg)
            MassaTesto = Formato.Num(kg, "0.#");
    }

    [RelayCommand]
    private void Importa()
    {
        if (!Importabile) return;
        if (AtletaSelezionato is not { } atleta)
        {
            Errore("Scegli l'atleta a cui appartiene il file.");
            return;
        }
        if (EsercizioSelezionato is not { } esercizio)
        {
            Errore("Scegli l'esercizio.");
            return;
        }
        if (!Numeri.ProvaLeggi(MassaTesto, out double massa))
        {
            Errore("Inserisci la massa corporea in kg, ad esempio 78,5.");
            return;
        }
        double carico = 0;
        if (CaricoVisibile && !Numeri.ProvaLeggi(CaricoTesto, out carico))
        {
            Errore("Inserisci il carico in kg (0 se a corpo libero).");
            return;
        }
        if (!DateTime.TryParseExact(DataOraTesto.Trim(), FormatiData, Italiano, DateTimeStyles.None, out var dataOra))
        {
            Errore("Data non valida: scrivila come 02/11/2024 13:14.");
            return;
        }
        if (GiaImportato && !AncheSeGiaImportato)
        {
            Errore("Questo file è già stato importato: spunta la casella per importarlo di nuovo.");
            return;
        }
        try
        {
            var importazione = new Importazione(_servizi.Archivio);
            var preferenze = _servizi.Archivio.LeggiPreferenze();
            Esito = Tipo == TipoFileVecchio.Grezzo
                ? importazione.ImportaGrezzo(Percorso, atleta, massa, esercizio, carico, dataOra, preferenze, AncheSeGiaImportato)
                : importazione.ImportaRiepilogo(Percorso, atleta, massa, esercizio, dataOra, preferenze, AncheSeGiaImportato);
            Messaggio = $"Importate da {NomeFile}: {Esito.Serie.Count} serie con {Esito.Ripetizioni} ripetizioni.";
            Chiudi?.Invoke(this, true);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or FormatException or IOException
                                      or UnauthorizedAccessException or SqliteException)
        {
            Errore(e.Message);
        }
    }

    [RelayCommand]
    private void Annulla() => Chiudi?.Invoke(this, false);

    private void Errore(string testo)
    {
        Messaggio = testo;
        ColoreMessaggio = Colori.Rosso;
    }
}
```

`src/ErgoSpeed.App/Views/ImportaWindow.xaml`:

```xml
<Window x:Class="ErgoSpeed.App.Views.ImportaWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Importa file del vecchio ErgoSpeed" Width="720" SizeToContent="Height"
        WindowStartupLocation="CenterOwner" ResizeMode="NoResize" ShowInTaskbar="False"
        Background="{StaticResource Sfondo}">
    <Window.Resources>
        <Style TargetType="Button" BasedOn="{StaticResource {x:Type Button}}">
            <Setter Property="MinHeight" Value="48" />
            <Setter Property="MinWidth" Value="140" />
            <Setter Property="FontSize" Value="16" />
            <Setter Property="Margin" Value="8,0,0,0" />
        </Style>
        <Style TargetType="TextBox" BasedOn="{StaticResource {x:Type TextBox}}">
            <Setter Property="MinHeight" Value="44" />
            <Setter Property="FontSize" Value="17" />
            <Setter Property="VerticalContentAlignment" Value="Center" />
        </Style>
        <Style TargetType="ComboBox" BasedOn="{StaticResource {x:Type ComboBox}}">
            <Setter Property="MinHeight" Value="44" />
            <Setter Property="FontSize" Value="17" />
        </Style>
        <Style x:Key="Etichetta" TargetType="TextBlock">
            <Setter Property="Foreground" Value="{StaticResource TestoSecondario}" />
            <Setter Property="FontSize" Value="13" />
            <Setter Property="Margin" Value="0,12,0,4" />
        </Style>
    </Window.Resources>
    <StackPanel Margin="24">
        <TextBlock Text="{Binding NomeFile}" FontSize="22" FontWeight="SemiBold" TextTrimming="CharacterEllipsis" />
        <TextBlock Text="{Binding Descrizione}" FontSize="16" TextWrapping="Wrap" Margin="0,8,0,0" />

        <StackPanel IsEnabled="{Binding Importabile}">
            <TextBlock Style="{StaticResource Etichetta}" Text="Atleta" />
            <ComboBox ItemsSource="{Binding Atleti}" SelectedItem="{Binding AtletaSelezionato}" DisplayMemberPath="NomeCompleto" />
            <TextBlock Style="{StaticResource Etichetta}" Text="Esercizio" />
            <ComboBox ItemsSource="{Binding Esercizi}" SelectedItem="{Binding EsercizioSelezionato}" DisplayMemberPath="Nome" />
            <WrapPanel>
                <StackPanel Margin="0,0,16,0">
                    <TextBlock Style="{StaticResource Etichetta}" Text="Massa corporea (kg)" />
                    <TextBox Width="140" Text="{Binding MassaTesto, UpdateSourceTrigger=PropertyChanged}" />
                </StackPanel>
                <StackPanel Margin="0,0,16,0" Visibility="{Binding CaricoVisibile, Converter={StaticResource Visibile}}">
                    <TextBlock Style="{StaticResource Etichetta}" Text="Carico (kg)" />
                    <TextBox Width="140" Text="{Binding CaricoTesto, UpdateSourceTrigger=PropertyChanged}" />
                </StackPanel>
                <StackPanel>
                    <TextBlock Style="{StaticResource Etichetta}" Text="Data e ora della sessione" />
                    <TextBox Width="220" Text="{Binding DataOraTesto, UpdateSourceTrigger=PropertyChanged}" />
                </StackPanel>
            </WrapPanel>
            <CheckBox Margin="0,16,0,0" FontSize="16" IsChecked="{Binding AncheSeGiaImportato}"
                      Visibility="{Binding GiaImportato, Converter={StaticResource Visibile}}"
                      Content="Questo file risulta già importato: importalo di nuovo comunque" />
        </StackPanel>

        <TextBlock Text="{Binding Messaggio}" Foreground="{Binding ColoreMessaggio}" FontSize="16" TextWrapping="Wrap"
                   Margin="0,16,0,0" />
        <StackPanel Orientation="Horizontal" HorizontalAlignment="Right" Margin="0,16,0,0">
            <Button Content="Annulla" Command="{Binding AnnullaCommand}" IsCancel="True" />
            <Button Content="Importa" Command="{Binding ImportaCommand}" IsEnabled="{Binding Importabile}"
                    Background="{StaticResource Accento}" Foreground="{StaticResource TestoSuColore}" />
        </StackPanel>
    </StackPanel>
</Window>
```

`src/ErgoSpeed.App/Views/ImportaWindow.xaml.cs`:

```csharp
using System.Windows;
using ErgoSpeed.App.ViewModels;

namespace ErgoSpeed.App.Views;

public partial class ImportaWindow : Window
{
    public ImportaWindow(ImportaViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        vm.Chiudi += (_, riuscita) => DialogResult = riuscita;
    }
}
```

`src/ErgoSpeed.App/Views/StoricoView.xaml`:

```xml
<UserControl x:Class="ErgoSpeed.App.Views.StoricoView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:sp="clr-namespace:ScottPlot.WPF;assembly=ScottPlot.WPF">
    <UserControl.Resources>
        <Style TargetType="Button" BasedOn="{StaticResource {x:Type Button}}">
            <Setter Property="MinHeight" Value="48" />
            <Setter Property="Padding" Value="16,6" />
            <Setter Property="FontSize" Value="16" />
            <Setter Property="Margin" Value="0,0,8,0" />
        </Style>
        <Style TargetType="ComboBox" BasedOn="{StaticResource {x:Type ComboBox}}">
            <Setter Property="MinHeight" Value="44" />
            <Setter Property="FontSize" Value="16" />
            <Setter Property="Margin" Value="0,0,12,0" />
        </Style>
        <Style TargetType="DataGrid" BasedOn="{StaticResource {x:Type DataGrid}}">
            <Setter Property="IsReadOnly" Value="True" />
            <Setter Property="AutoGenerateColumns" Value="False" />
            <Setter Property="FontSize" Value="15" />
            <Setter Property="HeadersVisibility" Value="Column" />
            <Setter Property="SelectionMode" Value="Single" />
        </Style>
    </UserControl.Resources>
    <Grid>
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="Auto" />
            <RowDefinition Height="2*" />
            <RowDefinition Height="3*" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>

        <DockPanel Grid.Row="0">
            <Button DockPanel.Dock="Right" Content="Importa file del vecchio ErgoSpeed…" Command="{Binding ImportaCommand}"
                    Background="{StaticResource Accento}" Foreground="{StaticResource TestoSuColore}" Margin="0" />
            <TextBlock Text="Storico e report" FontSize="32" FontWeight="SemiBold" />
        </DockPanel>

        <WrapPanel Grid.Row="1" Margin="0,12,0,8">
            <ComboBox Width="240" ItemsSource="{Binding FiltriAtleta}" SelectedItem="{Binding AtletaFiltro}" DisplayMemberPath="Nome" />
            <ComboBox Width="220" ItemsSource="{Binding FiltriEsercizio}" SelectedItem="{Binding EsercizioFiltro}" DisplayMemberPath="Nome" />
            <TextBlock Text="dal" FontSize="16" VerticalAlignment="Center" Margin="0,0,6,0" />
            <DatePicker Width="160" MinHeight="44" FontSize="16" SelectedDate="{Binding Da}" />
            <TextBlock Text="al" FontSize="16" VerticalAlignment="Center" Margin="12,0,6,0" />
            <DatePicker Width="160" MinHeight="44" FontSize="16" SelectedDate="{Binding A}" Margin="0,0,12,0" />
            <Button Content="Azzera filtri" Command="{Binding AzzeraFiltriCommand}" />
            <TextBlock Text="{Binding RiepilogoElenco}" FontSize="14" VerticalAlignment="Center"
                       Foreground="{StaticResource TestoSecondario}" />
        </WrapPanel>

        <DataGrid Grid.Row="2" ItemsSource="{Binding Sessioni}" SelectedItem="{Binding SessioneSelezionata}">
            <DataGrid.Columns>
                <DataGridTextColumn Header="Data" Binding="{Binding Data}" />
                <DataGridTextColumn Header="Atleta" Binding="{Binding Atleta}" />
                <DataGridTextColumn Header="Tipo" Binding="{Binding Tipo}" />
                <DataGridTextColumn Header="Esercizi" Binding="{Binding Esercizi}" />
                <DataGridTextColumn Header="Serie" Binding="{Binding Serie}" />
                <DataGridTextColumn Header="Massa" Binding="{Binding Massa}" />
                <DataGridTextColumn Header="" Binding="{Binding Importata}" />
                <DataGridTextColumn Header="Note" Binding="{Binding Note}" Width="*" />
            </DataGrid.Columns>
        </DataGrid>

        <Grid Grid.Row="3" Margin="0,12,0,0" Visibility="{Binding SessioneAperta, Converter={StaticResource Visibile}}">
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="*" />
                <ColumnDefinition Width="*" />
            </Grid.ColumnDefinitions>
            <DockPanel Grid.Column="0" Margin="0,0,12,0">
                <DockPanel DockPanel.Dock="Top" Margin="0,0,0,8">
                    <Button DockPanel.Dock="Right" Content="Elimina sessione" Command="{Binding EliminaSessioneCommand}" />
                    <Button DockPanel.Dock="Right" Content="Salva note" Command="{Binding SalvaNoteCommand}" />
                    <TextBox Text="{Binding NoteSessione, UpdateSourceTrigger=PropertyChanged}" MinHeight="44" FontSize="16"
                             VerticalContentAlignment="Center" Margin="0,0,8,0" />
                </DockPanel>
                <DataGrid DockPanel.Dock="Top" ItemsSource="{Binding Serie}" SelectedItem="{Binding SerieSelezionata}" MaxHeight="180">
                    <DataGrid.Columns>
                        <DataGridTextColumn Header="N°" Binding="{Binding Ordine}" />
                        <DataGridTextColumn Header="Esercizio" Binding="{Binding Esercizio}" />
                        <DataGridTextColumn Header="Carico" Binding="{Binding Carico}" />
                        <DataGridTextColumn Header="Rip." Binding="{Binding Ripetizioni}" />
                        <DataGridTextColumn Header="Migliore" Binding="{Binding Migliore}" />
                        <DataGridTextColumn Header="Stato" Binding="{Binding Stato}" />
                        <DataGridTextColumn Header="Origine" Binding="{Binding Origine}" />
                    </DataGrid.Columns>
                </DataGrid>
                <DataGrid ItemsSource="{Binding Ripetizioni}" Margin="0,8,0,0">
                    <DataGrid.RowStyle>
                        <Style TargetType="DataGridRow" BasedOn="{StaticResource {x:Type DataGridRow}}">
                            <Setter Property="Foreground" Value="{Binding Colore}" />
                        </Style>
                    </DataGrid.RowStyle>
                    <DataGrid.Columns>
                        <DataGridTextColumn Header="N°" Binding="{Binding Numero}" />
                        <DataGridTextColumn Header="Metrica" Binding="{Binding Metrica}" />
                        <DataGridTextColumn Header="MPV" Binding="{Binding Mpv}" />
                        <DataGridTextColumn Header="V media" Binding="{Binding VelocitaMedia}" />
                        <DataGridTextColumn Header="V picco" Binding="{Binding VelocitaPicco}" />
                        <DataGridTextColumn Header="Ampiezza" Binding="{Binding Ampiezza}" />
                        <DataGridTextColumn Header="Durata" Binding="{Binding Durata}" />
                        <DataGridTextColumn Header="Propulsiva" Binding="{Binding DurataPropulsiva}" />
                        <DataGridTextColumn Header="Potenza" Binding="{Binding Potenza}" />
                        <DataGridTextColumn Header="Perdita" Binding="{Binding Perdita}" />
                    </DataGrid.Columns>
                </DataGrid>
            </DockPanel>
            <Grid Grid.Column="1">
                <Grid.RowDefinitions>
                    <RowDefinition Height="*" />
                    <RowDefinition Height="*" />
                </Grid.RowDefinitions>
                <sp:WpfPlot x:Name="GraficoBarre" Grid.Row="0" Margin="0,0,0,8" />
                <sp:WpfPlot x:Name="GraficoTraccia" Grid.Row="1" />
            </Grid>
        </Grid>

        <TextBlock Grid.Row="4" Text="{Binding Messaggio}" Foreground="{Binding ColoreMessaggio}" FontSize="16"
                   TextWrapping="Wrap" Margin="0,10,0,0" />
    </Grid>
</UserControl>
```

`src/ErgoSpeed.App/Views/StoricoView.xaml.cs`:

```csharp
using System.Windows.Controls;
using ErgoSpeed.App.ViewModels;
using ErgoSpeed.Data;

namespace ErgoSpeed.App.Views;

public partial class StoricoView : UserControl
{
    private static readonly ScottPlot.Color Accento = ScottPlot.Color.FromHex("#2D9CDB");
    private static readonly ScottPlot.Color Grigio = ScottPlot.Color.FromHex("#5F6368");

    private StoricoViewModel? _vm;

    public StoricoView()
    {
        InitializeComponent();
        Stile(GraficoBarre.Plot, "Ripetizioni", "m/s");
        Stile(GraficoTraccia.Plot, "Posizione", "mm");
        Loaded += (_, _) => Attacca(DataContext as StoricoViewModel);
        Unloaded += (_, _) => Attacca(null);
        DataContextChanged += (_, e) => { if (IsLoaded) Attacca(e.NewValue as StoricoViewModel); };
    }

    private void Attacca(StoricoViewModel? vm)
    {
        if (_vm is not null) _vm.SerieCaricata -= Disegna;
        _vm = vm;
        if (_vm is not null) _vm.SerieCaricata += Disegna;
    }

    private static void Stile(ScottPlot.Plot plot, string titolo, string asseY)
    {
        plot.FigureBackground.Color = ScottPlot.Color.FromHex("#1F2227");
        plot.DataBackground.Color = ScottPlot.Color.FromHex("#15171A");
        plot.Axes.Color(ScottPlot.Color.FromHex("#9AA0A6"));
        plot.Grid.MajorLineColor = ScottPlot.Color.FromHex("#2C3036");
        plot.Title(titolo);
        plot.YLabel(asseY);
    }

    private void Disegna(object? sender, SerieSalvata? serie)
    {
        var barre = GraficoBarre.Plot;
        var traccia = GraficoTraccia.Plot;
        barre.Clear();
        traccia.Clear();
        if (serie is not null && serie.Ripetizioni.Count > 0)
        {
            var valori = serie.Ripetizioni.Select(r => r.Misure.Valore(serie.Metrica)).ToArray();
            var grafico = barre.Add.Bars(valori.Select(v => double.IsFinite(v) ? v : 0).ToArray());
            for (int i = 0; i < grafico.Bars.Count; i++)
            {
                grafico.Bars[i].Position = i + 1;
                grafico.Bars[i].FillColor = serie.Ripetizioni[i].Esclusa ? Grigio : Accento;
            }
            double massimo = valori.Where(double.IsFinite).DefaultIfEmpty(0).Max();
            barre.Axes.SetLimits(0.4, valori.Length + 0.6, 0, massimo * 1.15 + 0.05);
        }
        if (serie is { Campioni.Count: > 1 })
        {
            var linea = traccia.Add.Scatter(serie.Campioni.Select(c => c.TempoS).ToArray(),
                serie.Campioni.Select(c => c.PosizioneMm).ToArray());
            linea.MarkerSize = 0;
            linea.LineWidth = 2;
            linea.Color = Accento;
            traccia.Axes.AutoScale();
        }
        GraficoBarre.Refresh();
        GraficoTraccia.Refresh();
    }
}
```

In `src/ErgoSpeed.App/MainWindow.xaml`, dentro `<Window.Resources>`, aggiungere:

```xml
        <DataTemplate DataType="{x:Type vm:StoricoViewModel}">
            <v:StoricoView />
        </DataTemplate>
```

- [ ] **Passo 2: compilare e provare con l'utente (simulatore)**

Comandi: `dotnet build`, poi `dotnet test`. Atteso: 0 avvisi, suite verde.

Prova con l'utente:
1. Copiare i due file di prova in `probe-log\import-prova\`:

   ```powershell
   New-Item -ItemType Directory -Force probe-log/import-prova | Out-Null; Copy-Item tests/ErgoSpeed.Tests/Dati/*.csv probe-log/import-prova/
   ```

2. Aprire Storico e importare `registrazione_2024-11-02.csv` (grezzo, Squat, 10 kg). Atteso: 1 serie, 5 ripetizioni, barre e traccia.
3. Importare `riepilogo_2024-11-02.csv`. Atteso: 1 serie da riepilogo, 5 ripetizioni con MPV "–" e nessuna traccia.
4. Importare di nuovo il grezzo. Atteso: avviso "già importato" con la casella di conferma.
5. Provare i filtri e salvare una nota.
6. Eliminare la sessione del riepilogo. Atteso: conferma, poi la sessione sparisce.

- [ ] **Passo 3: commit**

```powershell
git add -A
git commit -m "Schermata Storico con filtri, dettaglio delle serie, note, eliminazione e importazione dei vecchi file" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 6: Impostazioni complete: libreria esercizi, soglie di rilevamento, backup

**File:**
- Sostituire: `src/ErgoSpeed.App/ViewModels/ImpostazioniViewModel.cs`, `src/ErgoSpeed.App/Views/ImpostazioniView.xaml`.

**Interfacce:**
- Usa: Task 1 (`CreaEsercizio`, `AggiornaEsercizio`, `LeggiRilevamento`, `SalvaRilevamento`, `Backup.Crea`, `Backup.Cartella`); piano 3 (`LeggiPreferenze`, `SalvaPreferenze`).
- Produce: `ImpostazioniViewModel : ISezioneAttivabile`.
- **Schermata** (§13, punto 5):
  - **misure:** metrica, soglia di perdita, segnale acustico;
  - **rilevamento delle ripetizioni:** durata minima, soglia di velocità, fermo per fine fase. Valgono dalla prossima serie;
  - **libreria esercizi:** elenco più modulo con nome, "concentrica = filo che esce", "inizia con eccentrica", quota di massa corporea in %, MVT, ampiezza minima e soglia di perdita in % (vuota = generale). Pulsanti "Salva esercizio" e "Nuovo esercizio". Non si eliminano esercizi, perché le serie salvate li usano;
  - **sensore:** sensore in uso e simulatore;
  - **dati:** cartella dei dati, "Crea un backup adesso", "Apri la cartella dei backup".
- **Salvataggio:** "Salva le impostazioni" salva insieme preferenze e rilevamento, e controlla tutti i valori prima di scrivere.

- [ ] **Passo 1: scrivere il codice**

`src/ErgoSpeed.App/ViewModels/ImpostazioniViewModel.cs` (contenuto completo):

```csharp
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace ErgoSpeed.App.ViewModels;

public sealed record OpzioneMetrica(MetricaPrincipale Valore, string Nome);

public sealed partial class ImpostazioniViewModel : ObservableObject, ISezioneAttivabile
{
    private readonly Servizi _servizi;

    [ObservableProperty] private OpzioneMetrica _metrica;
    [ObservableProperty] private string _sogliaPercentuale = "";
    [ObservableProperty] private bool _segnaleAcustico;
    [ObservableProperty] private string _fileSimulatore = "";
    [ObservableProperty] private string _durataMinimaTesto = "";
    [ObservableProperty] private string _sogliaVelocitaTesto = "";
    [ObservableProperty] private string _fermoTesto = "";

    [ObservableProperty] private Esercizio? _esercizioSelezionato;
    [ObservableProperty] private string _nomeEsercizio = "";
    [ObservableProperty] private bool _concentricaVersoAlto = true;
    [ObservableProperty] private bool _iniziaConEccentrica = true;
    [ObservableProperty] private string _quotaTesto = "";
    [ObservableProperty] private string _mvtTesto = "";
    [ObservableProperty] private string _ampiezzaTesto = "";
    [ObservableProperty] private string _sogliaEsercizioTesto = "";

    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio;

    public ImpostazioniViewModel(Servizi servizi)
    {
        _servizi = servizi;
        _coloreMessaggio = Colori.TestoSecondario;
        _metrica = Metriche[0];
        Attivata();
    }

    public IReadOnlyList<OpzioneMetrica> Metriche { get; } =
    [
        new(MetricaPrincipale.Mpv, "MPV – velocità media propulsiva"),
        new(MetricaPrincipale.VelocitaMedia, "Velocità media concentrica"),
    ];

    public ObservableCollection<Esercizio> Esercizi { get; } = [];
    public string SensoreInUso => _servizi.FileSimulatore is { } f ? $"Simulatore: {f}" : "Sensore USB ErgoSpeed";
    public string CartellaDati => Archivio.CartellaPredefinita;

    public void Attivata()
    {
        try
        {
            var p = _servizi.Archivio.LeggiPreferenze();
            Metrica = Metriche.Single(m => m.Valore == p.Metrica);
            SogliaPercentuale = Formato.Num(p.SogliaPerdita * 100, "0.#");
            SegnaleAcustico = p.SegnaleAcustico;
            FileSimulatore = p.SimulatoreFile ?? "";
            var r = _servizi.Archivio.LeggiRilevamento();
            DurataMinimaTesto = Formato.Num(r.DurataMinimaS, "0.###");
            SogliaVelocitaTesto = Formato.Num(r.SogliaVelocitaMs, "0.###");
            FermoTesto = Formato.Num(r.FermoFineFaseS, "0.###");
            CaricaEsercizi(EsercizioSelezionato?.Id);
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
        }
    }

    partial void OnEsercizioSelezionatoChanged(Esercizio? value)
    {
        if (value is null) return;
        NomeEsercizio = value.Nome;
        ConcentricaVersoAlto = value.ConcentricaVersoAlto;
        IniziaConEccentrica = value.IniziaConEccentrica;
        QuotaTesto = Formato.Num(value.QuotaMassaCorporea * 100, "0.#");
        MvtTesto = Formato.Num(value.MvtMs, "0.00");
        AmpiezzaTesto = Formato.Num(value.AmpiezzaMinimaMm, "0");
        SogliaEsercizioTesto = value.SogliaPerdita is { } s ? Formato.Num(s * 100, "0.#") : "";
    }

    [RelayCommand]
    private void Salva()
    {
        if (!Numeri.ProvaLeggi(SogliaPercentuale, out double percentuale) || percentuale < 1 || percentuale > 99)
        {
            Mostra("Soglia di perdita non valida: inserire un valore tra 1 e 99 (%).", errore: true);
            return;
        }
        if (!Numeri.ProvaLeggi(DurataMinimaTesto, out double durata) || !Numeri.ProvaLeggi(SogliaVelocitaTesto, out double velocita)
            || !Numeri.ProvaLeggi(FermoTesto, out double fermo))
        {
            Mostra("Soglie di rilevamento: scrivi dei numeri, ad esempio 0,15.", errore: true);
            return;
        }
        string? file = string.IsNullOrWhiteSpace(FileSimulatore) ? null : FileSimulatore.Trim();
        if (file is not null && !File.Exists(file))
        {
            Mostra($"Il file del simulatore non esiste: {file}", errore: true);
            return;
        }
        try
        {
            var rilevamento = new ImpostazioniRilevamento(durata, velocita, fermo);
            var prima = _servizi.Archivio.LeggiPreferenze();
            // prima il rilevamento, che controlla i suoi valori: se sono sbagliati non si scrive niente
            _servizi.Archivio.SalvaRilevamento(rilevamento);
            _servizi.Archivio.SalvaPreferenze(new Preferenze(Metrica.Valore, percentuale / 100, SegnaleAcustico, file));
            Mostra(prima.SimulatoreFile == file
                ? "Impostazioni salvate: valgono dalla prossima serie."
                : "Impostazioni salvate. Il cambio di sensore vale dal prossimo avvio del programma.", errore: false);
        }
        catch (Exception e) when (e is ArgumentException or SqliteException)
        {
            Mostra(e.Message, errore: true);
        }
    }

    [RelayCommand]
    private void NuovoEsercizio()
    {
        EsercizioSelezionato = null;
        NomeEsercizio = "";
        ConcentricaVersoAlto = true;
        IniziaConEccentrica = true;
        QuotaTesto = "100";
        MvtTesto = "0,30";
        AmpiezzaTesto = "100";
        SogliaEsercizioTesto = "";
        Mostra("Compila i dati del nuovo esercizio e premi Salva esercizio.", errore: false);
    }

    [RelayCommand]
    private void SalvaEsercizio()
    {
        if (!Numeri.ProvaLeggi(QuotaTesto, out double quota) || !Numeri.ProvaLeggi(MvtTesto, out double mvt)
            || !Numeri.ProvaLeggi(AmpiezzaTesto, out double ampiezza))
        {
            Mostra("Quota, MVT e ampiezza minima devono essere numeri.", errore: true);
            return;
        }
        double? soglia = null;
        if (!string.IsNullOrWhiteSpace(SogliaEsercizioTesto))
        {
            if (!Numeri.ProvaLeggi(SogliaEsercizioTesto, out double s))
            {
                Mostra("Soglia dell'esercizio non valida: scrivi un numero in % oppure lasciala vuota.", errore: true);
                return;
            }
            soglia = s / 100;
        }
        try
        {
            var esercizio = new Esercizio(EsercizioSelezionato?.Id ?? 0, NomeEsercizio, ConcentricaVersoAlto, IniziaConEccentrica,
                quota / 100, mvt, ampiezza, soglia);
            long id = esercizio.Id;
            if (EsercizioSelezionato is null) id = _servizi.Archivio.CreaEsercizio(esercizio);
            else _servizi.Archivio.AggiornaEsercizio(esercizio);
            CaricaEsercizi(id);
            Mostra($"Esercizio {esercizio.Nome.Trim()} salvato: vale dalla prossima serie.", errore: false);
        }
        catch (Exception e) when (e is ArgumentException or SqliteException)
        {
            Mostra(e.Message, errore: true);
        }
    }

    [RelayCommand]
    private void CreaBackup()
    {
        try
        {
            string file = Backup.Crea(_servizi.Archivio, DateTime.Now);
            _servizi.Log.Scrivi($"Backup manuale: {file}");
            Mostra($"Backup creato: {file}", errore: false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SqliteException)
        {
            Mostra($"Backup non riuscito: {e.Message}", errore: true);
        }
    }

    [RelayCommand]
    private void ApriCartellaBackup() => ApriCartella(Backup.Cartella(_servizi.Archivio));

    [RelayCommand]
    private void ApriCartellaDati() => ApriCartella(CartellaDati);

    [RelayCommand]
    private void SfogliaSimulatore()
    {
        var dialogo = new OpenFileDialog
        {
            Title = "Registrazione da usare come simulatore",
            Filter = "Registrazioni ErgoSpeed (*.csv)|*.csv|Tutti i file (*.*)|*.*",
        };
        if (dialogo.ShowDialog() == true) FileSimulatore = dialogo.FileName;
    }

    private void CaricaEsercizi(long? selezionato)
    {
        Esercizi.Clear();
        foreach (var e in _servizi.Archivio.Esercizi()) Esercizi.Add(e);
        EsercizioSelezionato = Esercizi.FirstOrDefault(e => e.Id == selezionato) ?? Esercizi.FirstOrDefault();
    }

    private static void ApriCartella(string cartella)
    {
        Directory.CreateDirectory(cartella);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{cartella}\"") { UseShellExecute = true });
    }

    private void Mostra(string testo, bool errore)
    {
        Messaggio = testo;
        ColoreMessaggio = errore ? Colori.Rosso : Colori.TestoSecondario;
    }
}
```

`src/ErgoSpeed.App/Views/ImpostazioniView.xaml` (contenuto completo):

```xml
<UserControl x:Class="ErgoSpeed.App.Views.ImpostazioniView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
    <UserControl.Resources>
        <Style TargetType="Button" BasedOn="{StaticResource {x:Type Button}}">
            <Setter Property="MinHeight" Value="48" />
            <Setter Property="Padding" Value="18,6" />
            <Setter Property="FontSize" Value="16" />
            <Setter Property="Margin" Value="0,0,8,0" />
        </Style>
        <Style TargetType="TextBox" BasedOn="{StaticResource {x:Type TextBox}}">
            <Setter Property="MinHeight" Value="44" />
            <Setter Property="FontSize" Value="17" />
            <Setter Property="VerticalContentAlignment" Value="Center" />
        </Style>
        <Style TargetType="CheckBox" BasedOn="{StaticResource {x:Type CheckBox}}">
            <Setter Property="FontSize" Value="17" />
            <Setter Property="Margin" Value="0,12,0,0" />
        </Style>
        <Style x:Key="Titolo" TargetType="TextBlock">
            <Setter Property="FontSize" Value="22" />
            <Setter Property="FontWeight" Value="SemiBold" />
            <Setter Property="Margin" Value="0,28,0,8" />
        </Style>
        <Style x:Key="Etichetta" TargetType="TextBlock">
            <Setter Property="Foreground" Value="{StaticResource TestoSecondario}" />
            <Setter Property="FontSize" Value="14" />
            <Setter Property="Margin" Value="0,10,0,4" />
        </Style>
        <Style x:Key="Campo" TargetType="StackPanel">
            <Setter Property="Margin" Value="0,0,18,0" />
        </Style>
    </UserControl.Resources>
    <DockPanel>
        <StackPanel DockPanel.Dock="Bottom">
            <TextBlock Text="{Binding Messaggio}" Foreground="{Binding ColoreMessaggio}" FontSize="16" TextWrapping="Wrap"
                       Margin="0,10,0,0" />
        </StackPanel>
        <ScrollViewer VerticalScrollBarVisibility="Auto">
            <StackPanel MaxWidth="980" HorizontalAlignment="Left">
                <TextBlock Text="Impostazioni" FontSize="32" FontWeight="SemiBold" />

                <TextBlock Style="{StaticResource Titolo}" Text="Misure" />
                <TextBlock Style="{StaticResource Etichetta}" Text="Metrica principale (numero grande, perdita di velocità)" />
                <ComboBox Width="420" HorizontalAlignment="Left" MinHeight="44" FontSize="17"
                          ItemsSource="{Binding Metriche}" SelectedItem="{Binding Metrica}" DisplayMemberPath="Nome" />
                <TextBlock Style="{StaticResource Etichetta}" Text="Soglia generale di perdita di velocità (%)" />
                <TextBox Width="120" HorizontalAlignment="Left" Text="{Binding SogliaPercentuale, UpdateSourceTrigger=PropertyChanged}" />
                <CheckBox Content="Segnale acustico quando la perdita raggiunge la soglia" IsChecked="{Binding SegnaleAcustico}" />

                <TextBlock Style="{StaticResource Titolo}" Text="Rilevamento delle ripetizioni" />
                <WrapPanel>
                    <StackPanel Style="{StaticResource Campo}">
                        <TextBlock Style="{StaticResource Etichetta}" Text="Durata minima di una fase (s)" />
                        <TextBox Width="140" Text="{Binding DurataMinimaTesto, UpdateSourceTrigger=PropertyChanged}" />
                    </StackPanel>
                    <StackPanel Style="{StaticResource Campo}">
                        <TextBlock Style="{StaticResource Etichetta}" Text="Soglia di velocità del movimento (m/s)" />
                        <TextBox Width="140" Text="{Binding SogliaVelocitaTesto, UpdateSourceTrigger=PropertyChanged}" />
                    </StackPanel>
                    <StackPanel Style="{StaticResource Campo}">
                        <TextBlock Style="{StaticResource Etichetta}" Text="Fermo per fine fase (s)" />
                        <TextBox Width="140" Text="{Binding FermoTesto, UpdateSourceTrigger=PropertyChanged}" />
                    </StackPanel>
                </WrapPanel>
                <TextBlock Style="{StaticResource Etichetta}"
                           Text="Valori consigliati: 0,15 s, 0,05 m/s, 0,10 s. L'ampiezza minima si imposta per esercizio." />

                <Button Content="Salva le impostazioni" HorizontalAlignment="Left" Margin="0,16,0,0" MinWidth="240"
                        Background="{StaticResource Accento}" Foreground="{StaticResource TestoSuColore}"
                        Command="{Binding SalvaCommand}" />

                <TextBlock Style="{StaticResource Titolo}" Text="Libreria esercizi" />
                <Grid>
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="260" />
                        <ColumnDefinition Width="*" />
                    </Grid.ColumnDefinitions>
                    <DockPanel Grid.Column="0" Margin="0,0,18,0">
                        <Button DockPanel.Dock="Bottom" Content="Nuovo esercizio" Margin="0,8,0,0" Command="{Binding NuovoEsercizioCommand}" />
                        <ListBox ItemsSource="{Binding Esercizi}" SelectedItem="{Binding EsercizioSelezionato}"
                                 DisplayMemberPath="Nome" FontSize="17" MinHeight="240" />
                    </DockPanel>
                    <StackPanel Grid.Column="1">
                        <TextBlock Style="{StaticResource Etichetta}" Text="Nome" />
                        <TextBox Text="{Binding NomeEsercizio, UpdateSourceTrigger=PropertyChanged}" />
                        <CheckBox Content="La fase concentrica fa uscire il filo (posizione che aumenta)"
                                  IsChecked="{Binding ConcentricaVersoAlto}" />
                        <CheckBox Content="Inizia con la fase eccentrica (come lo squat; no per stacco e trazioni)"
                                  IsChecked="{Binding IniziaConEccentrica}" />
                        <WrapPanel>
                            <StackPanel Style="{StaticResource Campo}">
                                <TextBlock Style="{StaticResource Etichetta}" Text="Massa corporea spostata (%)" />
                                <TextBox Width="120" Text="{Binding QuotaTesto, UpdateSourceTrigger=PropertyChanged}" />
                            </StackPanel>
                            <StackPanel Style="{StaticResource Campo}">
                                <TextBlock Style="{StaticResource Etichetta}" Text="MVT (m/s)" />
                                <TextBox Width="120" Text="{Binding MvtTesto, UpdateSourceTrigger=PropertyChanged}" />
                            </StackPanel>
                            <StackPanel Style="{StaticResource Campo}">
                                <TextBlock Style="{StaticResource Etichetta}" Text="Ampiezza minima (mm)" />
                                <TextBox Width="120" Text="{Binding AmpiezzaTesto, UpdateSourceTrigger=PropertyChanged}" />
                            </StackPanel>
                            <StackPanel Style="{StaticResource Campo}">
                                <TextBlock Style="{StaticResource Etichetta}" Text="Soglia di perdita (%, vuota = generale)" />
                                <TextBox Width="120" Text="{Binding SogliaEsercizioTesto, UpdateSourceTrigger=PropertyChanged}" />
                            </StackPanel>
                        </WrapPanel>
                        <Button Content="Salva esercizio" HorizontalAlignment="Left" Margin="0,14,0,0" Command="{Binding SalvaEsercizioCommand}" />
                    </StackPanel>
                </Grid>

                <TextBlock Style="{StaticResource Titolo}" Text="Sensore" />
                <TextBlock Text="{Binding SensoreInUso}" FontSize="17" />
                <TextBlock Style="{StaticResource Etichetta}"
                           Text="Simulatore: registrazione da rileggere al posto del sensore (vuoto = sensore USB). Vale dal prossimo avvio; si salva con Salva le impostazioni." />
                <DockPanel>
                    <Button DockPanel.Dock="Right" Content="Sfoglia…" Margin="8,0,0,0" Command="{Binding SfogliaSimulatoreCommand}" />
                    <TextBox Text="{Binding FileSimulatore, UpdateSourceTrigger=PropertyChanged}" />
                </DockPanel>

                <TextBlock Style="{StaticResource Titolo}" Text="Dati e backup" />
                <TextBlock Text="{Binding CartellaDati}" FontSize="17" TextWrapping="Wrap" />
                <TextBlock Style="{StaticResource Etichetta}"
                           Text="Database, backup giornalieri (si tengono gli ultimi 10), log e serie non salvate." />
                <StackPanel Orientation="Horizontal">
                    <Button Content="Crea un backup adesso" Command="{Binding CreaBackupCommand}" />
                    <Button Content="Apri la cartella dei backup" Command="{Binding ApriCartellaBackupCommand}" />
                    <Button Content="Apri la cartella dei dati" Command="{Binding ApriCartellaDatiCommand}" />
                </StackPanel>
            </StackPanel>
        </ScrollViewer>
    </DockPanel>
</UserControl>
```

- [ ] **Passo 2: compilare e provare**

Comandi: `dotnet build`, poi `dotnet test`. Atteso: 0 avvisi, suite verde.

Prova veloce con il simulatore:
1. Creare l'esercizio "Affondo" (MVT 0,35). Compare in Allenamento.
2. Mettere MVT 0 su Squat. Atteso: messaggio rosso, niente salvato.
3. Mettere la soglia di velocità "abc". Atteso: messaggio rosso.
4. Premere "Crea un backup adesso". Atteso: compare il percorso del file.

- [ ] **Passo 3: commit**

```powershell
git add -A
git commit -m "Impostazioni complete: libreria esercizi, soglie di rilevamento, backup manuale" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 7: Collaudo manuale

**File:** creare `docs/collaudi/2026-12-collaudo-piano-4.md`.

Programma avviato senza argomenti, con il sensore vero collegato e il vecchio ErgoSpeed chiuso.

- [ ] **Passo 1: preparare le copie dei file vecchi (sola lettura sull'originale)**

```powershell
New-Item -ItemType Directory -Force probe-log/import-originali | Out-Null
Copy-Item "..\ergospeed_2023\prova\matteo\*.csv" probe-log/import-originali/
Get-ChildItem "..\ergospeed_2023\prova\matteo" | Select-Object Name, Length, LastWriteTime
```

Annotare dimensioni e date dei file originali, da confrontare alla fine.

- [ ] **Passo 2: prova con l'utente**

1. **Atleti.** Creare due atleti in squadre diverse, provare ricerca e filtro, modificare un nome. Atteso: in Allenamento il nome è aggiornato.
2. **Allenamento.** Fare una serie di squat con il sensore vero. Atteso: in Storico la sessione compare con la traccia della posizione.
3. **Importazione.** Da `probe-log\import-originali` importare il grezzo "squat 2024 11 02 13 14 31.csv" e il riepilogo "2024 11 02 13 14 26.csv". Atteso:
   - date proposte dal file;
   - 5 ripetizioni in ciascuno;
   - una seconda importazione dello stesso file chiede conferma.
4. **Impostazioni.** Cambiare l'ampiezza minima dello squat a 300 mm e fare una serie con ripetizioni corte (circa 200 mm). Atteso: non vengono contate. Poi rimettere 100 mm.
5. **Soglia personale.** Impostare il 20% per un atleta sullo squat e fare una serie. Atteso: il colore rosso arriva più tardi. In Storico, la serie mostra la soglia usata nei dati.
6. **Eliminazione.** Eliminare un atleta di prova. Atteso: la conferma dice quante sessioni si perdono; dopo, in Allenamento e in Storico l'atleta non c'è più.
7. **Backup.** Premere "Crea un backup adesso". Atteso: il file compare nella cartella.

- [ ] **Passo 3: verificare che l'originale non sia cambiato**

```powershell
Get-ChildItem "..\ergospeed_2023\prova\matteo" | Select-Object Name, Length, LastWriteTime
```

Atteso: stessi file, dimensioni e date del passo 1.

- [ ] **Passo 4: annotare e fare il commit**

Scrivere in `docs/collaudi/2026-12-collaudo-piano-4.md` una tabella con prova ed esito, più i difetti trovati e come sono stati corretti.

```powershell
git add -A
git commit -m "Collaudo del piano 4" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

## Come il piano copre la specifica

| Specifica | Dove |
|---|---|
| §7 soglie di rilevamento modificabili | Task 1 (salvataggio), Task 2 (uso nelle serie e nell'importazione), Task 6 (schermata) |
| §9 soglia per atleta-esercizio modificabile | Task 1 (lettura), Task 4 (scheda atleta) |
| §12 migrazioni che conservano i dati | Task 1 (passo 2 e test da versione 1) |
| §13.1 Atleti: elenco, ricerca, filtro, scheda, massa, ultime sessioni | Task 4 (1RM e profili nel piano 5) |
| §13.4 Storico: filtri, dettaglio con serie, ripetizioni, tracce; importazione | Task 5 (confronto ed esportazioni nel piano 6) |
| §13.5 Impostazioni: soglie §7, libreria esercizi, backup e cartella dei dati | Task 6 |
| §14 importazione del grezzo (rianalizzato) e del riepilogo (importato, non ricalcolato), Windows-1252, file solo letti | Task 2, Task 5, Task 7 |
| §15 Dati: importazione con Windows-1252 | Task 2 (`RigheRovinateScartate_AccentiInWindows1252`) |
| Minori del piano 3: serie vuota allo scollegamento in avvio, salvataggio sul thread del sensore, `try`/`finally`, errori del database, lettura fuori lock | Task 3, Task 4 |

**Restano aperti:**
- **ritardo dal vivo** (§3: 200 ms) e costo di `Aggiorna` su serie lunghe: da misurare nel piano 5, quando la schermata mostrerà anche il riferimento del profilo;
- **minori dei piani 1 e 2:** `Elabora` con campioni non ordinati, `CaricoOttimaleKg` NaN, `PercentualePropulsiva` espressa come frazione, thread degli eventi di `SensoreSimulato`, `SegnaleFiltrato.Vuoto`. Si riguardano nel piano 5, dove si usano i profili.
