# Piano 7 bis — Grafici di profilo nei PDF — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Il PDF della sessione mostra la sezione completa del profilo creato da quella sessione, e la schermata Profili ha il pulsante "Report PDF del profilo".

**Architecture:** La sezione di un esercizio del PDF dell'atleta (`PdfAtleta.Esercizio`) diventa una classe riusabile `SezioneProfilo`: numeri chiave, quattro grafici, zone, andamento, nota sulla quota di massa corporea. `PdfSessione` aggiunge in fondo una pagina verticale con quella sezione per ogni profilo creato dalla sessione; il nuovo `PdfProfilo` stampa la sezione di un solo profilo. I dati arrivano da `LetturaReport`, che legge i profili dall'archivio con la loro storia fino a quel profilo.

**Tech Stack:** .NET 10, QuestPDF 2026.9.2 (Community), ScottPlot 5.1.59, Microsoft.Data.Sqlite, xUnit, WPF + CommunityToolkit.Mvvm 8.4.2.

**Spec:** `docs/specifiche/2026-12-07-ergospeed-next-design.md` §14, punto "Grafici di profilo (chiusura del piano 7)".

## Global Constraints

- Mai scrivere, spostare o cancellare nulla in `C:\Users\matte\Desktop\Spinitalia\ergospeed_2023`.
- Lavoro sul branch `piano-7` (si chiude prima del merge in main).
- `TreatWarningsAsErrors` è attivo: la build deve dare 0 avvisi.
- File `.cs` di Reports, Data e test: fine riga LF. File dell'App (`.cs` e `.xaml`): CRLF.
- Nei PDF i valori mancanti si scrivono "–".
- La sezione del profilo è la stessa del PDF dell'atleta: numeri chiave, quattro grafici (carico-velocità, forza-velocità, carico-potenza, potenza-velocità), zone e nota sulla quota di massa corporea.
- Nel PDF della sessione la sezione compare in fondo solo quando da quella sessione è stato creato un profilo.
- Commit con `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

- Sessione da cui sono stati creati profili di due esercizi diversi: il PDF deve contenere due sezioni, una per esercizio (test in Task 2).
- Profilo eliminato dopo la sessione: il PDF della sessione si genera senza la sezione e senza errori (test in Task 2).
- Profilo senza forza-velocità (esercizio a quota 0 o massa mancante): sezione con il solo grafico carico-velocità e la nota, senza eccezioni (test in Task 3).
- Due profili dello stesso esercizio con la stessa data: la storia del profilo scelto non deve includere quello creato dopo (ordine per Data poi Id; test in Task 2).
- Il PDF della sessione resta orizzontale per le tabelle; la pagina del profilo è verticale e non deve tagliare i grafici (verifica visiva in Task 4).

---

### Task 1: Sezione del profilo riusabile

**Files:**
- Create: `src/ErgoSpeed.Reports/SezioneProfilo.cs`
- Modify: `src/ErgoSpeed.Reports/PdfAtleta.cs` (togliere `Esercizio`, `Chiave` e `Termini`, usare `SezioneProfilo`)
- Test: `tests/ErgoSpeed.Tests/PdfAtletaTest.cs` (esistenti, devono restare verdi)

**Interfaces:**
- Produces:
  - `public static class SezioneProfilo`
  - `public static IReadOnlyList<(string, string)> Termini { get; }` — le sei voci di glossario oggi in `PdfAtleta.Termini`
  - `public static void Componi(IContainer contenitore, ProfiliEsercizio g, double r2Minimo)` — il corpo attuale di `PdfAtleta.Esercizio`, invariato

È un refactoring puro: i test esistenti del PDF dell'atleta sono la rete.

- [ ] **Step 1: Eseguire i test del PDF dell'atleta prima di toccare il codice**

Run: `dotnet test --filter PdfAtletaTest`
Expected: PASS (4 test)

- [ ] **Step 2: Creare `SezioneProfilo.cs` spostando il codice**

```csharp
using ErgoSpeed.Analysis.Ripetizioni;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using static ErgoSpeed.Reports.FormatoReport;

namespace ErgoSpeed.Reports;

/// <summary>
/// Sezione di un profilo (§14): numeri chiave, i quattro grafici, zone, andamento nel tempo e nota sulla quota di massa
/// corporea. È la stessa nel PDF dell'atleta, in quello della sessione e in quello del singolo profilo.
/// </summary>
public static class SezioneProfilo
{
    public static IReadOnlyList<(string, string)> Termini { get; } =
    [
        ("1RM stimato", "il carico massimo sollevabile una volta, calcolato dalla velocità ai carichi provati senza doverlo provare"),
        ("MVT", "la velocità a cui di solito arriva l'ultima ripetizione possibile; serve a stimare l'1RM"),
        ("R²", "quanto i punti stanno sulla retta, da 0 a 1; sotto 0,90 il profilo è poco affidabile"),
        ("F0 e V0", "la forza massima teorica a velocità zero e la velocità massima teorica senza carico"),
        ("Pmax e carico ottimale", "la potenza più alta che l'atleta può esprimere e il carico a cui la raggiunge"),
        ("Zone", "la velocità attesa a ogni percentuale dell'1RM: aiutano a scegliere il carico guardando la velocità"),
    ];

    public static void Componi(IContainer contenitore, ProfiliEsercizio g, double r2Minimo) => contenitore.Column(c =>
    {
        // corpo identico a PdfAtleta.Esercizio di oggi (da "var p = g.Ultimo;" fino alla nota finale compresa)
    });

    private static void Chiave(RowDescriptor riga, string etichetta, string valore) =>
        riga.RelativeItem().Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(6).Column(c =>
        {
            c.Item().Text(etichetta).FontSize(8.5f).FontColor(Colors.Grey.Darken1);
            c.Item().Text(valore).FontSize(15).SemiBold();
        });
}
```

Il commento nel corpo indica di **spostare tale e quale** le righe del metodo `Esercizio` di `PdfAtleta.cs` (oggi righe 60–137): non si riscrivono.

- [ ] **Step 3: Far usare la sezione a `PdfAtleta`**

In `PdfAtleta.cs`: eliminare `Termini`, `Esercizio` e `Chiave`; nel ciclo scrivere
`colonna.Item().Element(c => SezioneProfilo.Componi(c, gruppo, r2Minimo));` e nel glossario
`StilePdf.Glossario(c, SezioneProfilo.Termini)`. Togliere gli `using` che restano inutili (la build con avvisi come errori lo segnala).

- [ ] **Step 4: Build e test**

Run: `dotnet build` poi `dotnet test --filter PdfAtletaTest`
Expected: 0 avvisi, 0 errori; PASS (4 test)

- [ ] **Step 5: Commit**

```bash
git add src/ErgoSpeed.Reports
git commit -m "Sezione del profilo dei PDF in una classe riusabile"
```

---

### Task 2: Profili creati dalla sessione nei dati del report

**Files:**
- Modify: `src/ErgoSpeed.Data/Archivio.Profili.cs` (nuovo metodo)
- Modify: `src/ErgoSpeed.Reports/DatiReport.cs` (`DatiSessione`, `LetturaReport.Sessione`, nuovo `LetturaReport.Profilo`, nuovo record `DatiProfilo`)
- Modify: `tests/ErgoSpeed.Tests/Supporto/DatiReportProva.cs` (parametro `sessione` in `Profilo`)
- Test: `tests/ErgoSpeed.Tests/LetturaReportTest.cs`

**Interfaces:**
- Consumes: `ProfiliEsercizio(Esercizio Esercizio, IReadOnlyList<ProfiloSalvato> Storia)` (esistente).
- Produces:
  - `Archivio.ProfiliDellaSessione(long sessioneId) : IReadOnlyList<ProfiloSalvato>` — in ordine di Id.
  - `DatiSessione(RiepilogoSessione Sessione, IReadOnlyList<SerieReport> Serie, IReadOnlyList<ProfiliEsercizio> Profili)`.
  - `DatiProfilo(Atleta Atleta, ProfiliEsercizio Profilo, DateTime Generato)`.
  - `Archivio.LeggiProfilo(long id) : ProfiloSalvato?`.
  - `LetturaReport.Profilo(Archivio archivio, long profiloId, DateTime adesso) : DatiProfilo` — `KeyNotFoundException` se il profilo non c'è.

- [ ] **Step 1: Aggiungere la sessione al profilo di prova**

In `DatiReportProva.Profilo` aggiungere il parametro `long? sessione = null` e passarlo a `SalvaProfilo` al posto di `null`:

```csharp
public static long Profilo(Archivio archivio, long atleta, long esercizio, DateTime data, double spostamento = 0,
    long? sessione = null)
{
    // ... invariato ...
    return archivio.SalvaProfilo(atleta, esercizio, data, sessione, cv, fv);
}
```

- [ ] **Step 2: Scrivere i test che falliscono** (in `LetturaReportTest.cs`)

```csharp
[Fact]
public void Sessione_ProfiliCreatiDaQuellaSessione_ConLaStoriaFinoAlProfilo()
{
    var altra = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 11, 1, 18, 0, 0), 80, TipoSessione.Profilo);
    Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 11, 1), sessione: altra);
    long squat = Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 12, 1), 0.1, sessione: _sessione);
    long panca = Profilo(_db.Archivio, _atleta, Panca, new DateTime(2026, 12, 1), sessione: _sessione);
    Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 12, 1), 0.2); // creato dopo, stessa data: non entra

    var dati = LetturaReport.Sessione(_db.Archivio, _sessione);

    Assert.Equal(["Panca piana", "Squat"], dati.Profili.Select(p => p.Esercizio.Nome).Order().ToArray());
    var storiaSquat = dati.Profili.Single(p => p.Esercizio.Nome == "Squat").Storia;
    Assert.Equal(2, storiaSquat.Count);
    Assert.Equal(squat, storiaSquat[^1].Id);
    Assert.Equal(panca, dati.Profili.Single(p => p.Esercizio.Nome == "Panca piana").Ultimo.Id);
}

[Fact]
public void Sessione_SenzaProfiliOConProfiloEliminato_ElencoVuoto()
{
    long id = Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 12, 1), sessione: _sessione);
    _db.Archivio.EliminaProfilo(id);

    Assert.Empty(LetturaReport.Sessione(_db.Archivio, _sessione).Profili);
}

[Fact]
public void Sessione_FiltrataPerEsercizio_SoloIlSuoProfilo()
{
    Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 12, 1), sessione: _sessione);
    Profilo(_db.Archivio, _atleta, Panca, new DateTime(2026, 12, 1), sessione: _sessione);

    var dati = LetturaReport.Sessione(_db.Archivio, _sessione, Squat);

    Assert.Equal("Squat", dati.Profili.Single().Esercizio.Nome);
}

[Fact]
public void Profilo_StoriaFinoAQuelProfiloEAtleta()
{
    Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 11, 1));
    long scelto = Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 12, 1), 0.1);
    Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 12, 5), 0.2);

    var dati = LetturaReport.Profilo(_db.Archivio, scelto, new DateTime(2026, 12, 9));

    Assert.Equal("Mario Rossi", dati.Atleta.NomeCompleto);
    Assert.Equal(2, dati.Profilo.Storia.Count);
    Assert.Equal(scelto, dati.Profilo.Ultimo.Id);
    Assert.Throws<KeyNotFoundException>(() => LetturaReport.Profilo(_db.Archivio, 9999, DateTime.Now));
}
```

- [ ] **Step 3: Eseguirli per vederli fallire**

Run: `dotnet test --filter LetturaReportTest`
Expected: errore di compilazione (`DatiSessione` non ha `Profili`, `LetturaReport.Profilo` non esiste)

- [ ] **Step 4: Implementare**

In `Archivio.Profili.cs`:

```csharp
/// <summary>Profili creati da una sessione (uno per esercizio di solito), in ordine di creazione.</summary>
public IReadOnlyList<ProfiloSalvato> ProfiliDellaSessione(long sessioneId) =>
    LeggiProfili("WHERE p.SessioneId = $s ORDER BY p.Id", ("$s", sessioneId));
```

In `DatiReport.cs`:

```csharp
public sealed record DatiSessione(RiepilogoSessione Sessione, IReadOnlyList<SerieReport> Serie,
    IReadOnlyList<ProfiliEsercizio> Profili);

/// <summary>Un profilo con la storia dello stesso esercizio fino a lui (PDF del singolo profilo).</summary>
public sealed record DatiProfilo(Atleta Atleta, ProfiliEsercizio Profilo, DateTime Generato);
```

In `LetturaReport.Sessione`, prima del `return`:

```csharp
var esercizi = archivio.Esercizi().ToDictionary(e => e.Id);
var profili = archivio.ProfiliDellaSessione(sessioneId)
    .Where(p => esercizioId is null || p.EsercizioId == esercizioId)
    .Select(p => Storia(archivio, p, esercizi))
    .OfType<ProfiliEsercizio>()
    .ToList();
return new DatiSessione(archivio.LeggiSessione(sessioneId), serie, profili);
```

In `Archivio.Profili.cs` anche la lettura di un profilo per Id (overload pubblico: il `LeggiProfilo(SqliteDataReader)` privato resta):

```csharp
public ProfiloSalvato? LeggiProfilo(long id) =>
    LeggiProfili("WHERE p.Id = $id", ("$id", id)).SingleOrDefault();
```

E in `LetturaReport` i nuovi metodi:

```csharp
/// <summary>Il profilo con la storia dell'atleta per quell'esercizio fino a lui compreso; KeyNotFoundException se manca.</summary>
public static DatiProfilo Profilo(Archivio archivio, long profiloId, DateTime adesso)
{
    var profilo = archivio.LeggiProfilo(profiloId) ?? throw new KeyNotFoundException($"Profilo {profiloId} non trovato.");
    var atleta = archivio.Atleti().First(a => a.Id == profilo.AtletaId);
    var storia = Storia(archivio, profilo, archivio.Esercizi().ToDictionary(e => e.Id))
                 ?? throw new KeyNotFoundException("Esercizio del profilo non trovato.");
    return new DatiProfilo(atleta, storia, adesso);
}

/// <summary>Profili dello stesso atleta ed esercizio fino a p compreso (ordine Data, poi Id); null se l'esercizio non c'è.</summary>
private static ProfiliEsercizio? Storia(Archivio archivio, ProfiloSalvato p, IReadOnlyDictionary<long, Esercizio> esercizi) =>
    esercizi.TryGetValue(p.EsercizioId, out var esercizio)
        ? new ProfiliEsercizio(esercizio, archivio.Profili(p.AtletaId, p.EsercizioId)
            .Where(x => x.Data < p.Data || (x.Data == p.Data && x.Id <= p.Id))
            .OrderBy(x => x.Data).ThenBy(x => x.Id).ToList())
        : null;
```

- [ ] **Step 5: Eseguire i test**

Run: `dotnet test --filter LetturaReportTest`
Expected: PASS

- [ ] **Step 6: Suite completa e commit**

Run: `dotnet test`
Expected: tutti verdi

```bash
git add src/ErgoSpeed.Data src/ErgoSpeed.Reports tests
git commit -m "Profili creati dalla sessione e singolo profilo nei dati dei report"
```

---

### Task 3: PDF della sessione con il profilo e PDF del singolo profilo

**Files:**
- Modify: `src/ErgoSpeed.Reports/PdfSessione.cs`
- Create: `src/ErgoSpeed.Reports/PdfProfilo.cs`
- Modify: `src/ErgoSpeed.Reports/NomeFile.cs`
- Test: `tests/ErgoSpeed.Tests/PdfSessioneTest.cs`, `tests/ErgoSpeed.Tests/PdfProfiloTest.cs` (nuovo), `tests/ErgoSpeed.Tests/NomeFileTest.cs`

**Interfaces:**
- Consumes: `SezioneProfilo.Componi`, `SezioneProfilo.Termini` (Task 1); `DatiSessione.Profili`, `DatiProfilo`, `LetturaReport.Profilo` (Task 2).
- Produces:
  - `PdfSessione.Crea(DatiSessione dati, double r2Minimo) : byte[]` e `PdfSessione.Salva(DatiSessione dati, double r2Minimo, string percorso)` — il parametro `r2Minimo` è nuovo.
  - `PdfProfilo.Crea(DatiProfilo dati, double r2Minimo) : byte[]`, `PdfProfilo.Salva(DatiProfilo dati, double r2Minimo, string percorso)`.
  - `NomeFile.Profilo(Atleta a, string esercizio, DateTime data, string coda) : string` → `"{NomeCompleto} profilo {esercizio} {yyyy-MM-dd}" + coda`, ripulito.

- [ ] **Step 1: Test che falliscono**

In `PdfSessioneTest.cs` aggiungere (il file ha già `_db`, `_sessione`, `AssertPdf`; aggiornare le chiamate esistenti a `PdfSessione.Crea(x)` e `Salva(x, percorso)` aggiungendo `0.9`):

```csharp
[Fact]
public void SessioneDiProfilo_ConDueProfili_PiuPagineDiQuellaSenza()
{
    long atleta = _db.Archivio.Sessioni(new FiltroSessioni()).Single(s => s.Id == _sessione).AtletaId;
    Serie(_db.Archivio, _sessione, _db.Esercizio("Squat").Id, 60, (Rip(1, 1.0, 0.9), false, 0.0));
    byte[] senza = PdfSessione.Crea(LetturaReport.Sessione(_db.Archivio, _sessione), 0.9);
    Profilo(_db.Archivio, atleta, _db.Esercizio("Squat").Id, new DateTime(2026, 12, 1), sessione: _sessione);
    Profilo(_db.Archivio, atleta, _db.Esercizio("Panca piana").Id, new DateTime(2026, 12, 1), sessione: _sessione);

    byte[] con = PdfSessione.Crea(LetturaReport.Sessione(_db.Archivio, _sessione), 0.9);

    AssertPdf(con);
    Assert.True(Pagine(con) >= Pagine(senza) + 2, $"pagine con profili {Pagine(con)}, senza {Pagine(senza)}");
}

/// <summary>Conta gli oggetti pagina del PDF ("/Type /Page" non seguito da "s").</summary>
private static int Pagine(byte[] pdf) =>
    System.Text.RegularExpressions.Regex.Matches(System.Text.Encoding.Latin1.GetString(pdf), @"/Type\s*/Page(?!s)").Count;
```

Se `PdfSessioneTest` non importa già `ErgoSpeed.Tests.Supporto.DatiReportProva` con `using static`, aggiungerlo.

Nuovo `tests/ErgoSpeed.Tests/PdfProfiloTest.cs`:

```csharp
using ErgoSpeed.Data;
using ErgoSpeed.Reports;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class PdfProfiloTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();

    public void Dispose() => _db.Dispose();

    private static void AssertPdf(byte[] pdf) => Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));

    [Fact]
    public void ProfiloDallArchivio_SalvaScriveIlFile()
    {
        long atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        long id = DatiReportProva.Profilo(_db.Archivio, atleta, _db.Esercizio("Squat").Id, new DateTime(2026, 12, 1));
        string percorso = Path.Combine(_db.Cartella, "profilo.pdf");

        PdfProfilo.Salva(LetturaReport.Profilo(_db.Archivio, id, DateTime.Now), 0.9, percorso);

        AssertPdf(File.ReadAllBytes(percorso));
    }

    [Fact]
    public void ProfiloSenzaForzaVelocita_Pdf()
    {
        long atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        var cv = ErgoSpeed.Analysis.Profili.CalcoloProfili.CaricoVelocita(
            new[] { 60.0, 100, 140 }.Select(c => new ErgoSpeed.Analysis.Profili.PuntoCaricoVelocita(c, 1.3 - 0.005 * c)),
            0.3, ErgoSpeed.Analysis.Ripetizioni.MetricaPrincipale.Mpv);
        long id = _db.Archivio.SalvaProfilo(atleta, _db.Esercizio("Panca piana").Id, new DateTime(2026, 12, 1), null, cv, null);

        AssertPdf(PdfProfilo.Crea(LetturaReport.Profilo(_db.Archivio, id, DateTime.Now), 0.9));
    }
}
```

In `NomeFileTest.cs`:

```csharp
[Fact]
public void Profilo_NomeEsercizioEData() =>
    Assert.Equal("Mario Rossi profilo Squat 2026-12-01.pdf",
        NomeFile.Profilo(new Atleta(1, "Mario", "Rossi", null, null, null), "Squat", new DateTime(2026, 12, 1, 18, 30, 0), ".pdf"));
```

- [ ] **Step 2: Eseguirli per vederli fallire**

Run: `dotnet test --filter "PdfSessioneTest|PdfProfiloTest|NomeFileTest"`
Expected: errore di compilazione (`PdfProfilo`, `NomeFile.Profilo` e l'overload con `r2Minimo` non esistono)

- [ ] **Step 3: Implementare**

`NomeFile.cs`:

```csharp
public static string Profilo(Atleta a, string esercizio, DateTime data, string coda) =>
    Pulito($"{a.NomeCompleto} profilo {esercizio} {Giorno(data)}") + coda;
```

`PdfSessione.cs`: firma `Crea(DatiSessione dati, double r2Minimo)` e `Salva(DatiSessione dati, double r2Minimo, string percorso)`. Dentro `Document.Create`, dopo la pagina orizzontale esistente, una pagina verticale per ogni profilo:

```csharp
return Document.Create(documento =>
{
    documento.Page(pagina => { /* pagina orizzontale di oggi, invariata */ });
    foreach (var profilo in dati.Profili)
    {
        documento.Page(pagina =>
        {
            StilePdf.Pagina(pagina, PageSizes.A4);
            pagina.Header().Text($"Profilo creato da questa sessione · {dati.Sessione.NomeAtleta}").FontSize(14).SemiBold();
            pagina.Content().PaddingVertical(8).Column(colonna =>
            {
                colonna.Spacing(10);
                colonna.Item().Element(c => SezioneProfilo.Componi(c, profilo, r2Minimo));
                colonna.Item().EnsureSpace(130).Element(c => StilePdf.Glossario(c, SezioneProfilo.Termini));
            });
            StilePdf.PiePagina(pagina);
        });
    }
}).GeneratePdf();
```

Nuovo `PdfProfilo.cs`:

```csharp
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ErgoSpeed.Reports;

/// <summary>PDF di un solo profilo (pulsante della schermata Profili): la sezione del profilo e il glossario.</summary>
public static class PdfProfilo
{
    public static byte[] Crea(DatiProfilo dati, double r2Minimo)
    {
        Licenza.Imposta();
        return Document.Create(documento => documento.Page(pagina =>
        {
            StilePdf.Pagina(pagina, PageSizes.A4);
            pagina.Header().Column(c =>
            {
                c.Item().Text($"Profilo di {dati.Atleta.NomeCompleto}").FontSize(20).SemiBold();
                c.Item().Text($"report del {FormatoReport.Data(dati.Generato)}").FontSize(11);
            });
            pagina.Content().PaddingVertical(8).Column(colonna =>
            {
                colonna.Spacing(10);
                colonna.Item().Element(c => SezioneProfilo.Componi(c, dati.Profilo, r2Minimo));
                colonna.Item().EnsureSpace(130).Element(c => StilePdf.Glossario(c, SezioneProfilo.Termini));
            });
            StilePdf.PiePagina(pagina);
        })).GeneratePdf();
    }

    public static void Salva(DatiProfilo dati, double r2Minimo, string percorso) =>
        File.WriteAllBytes(percorso, Crea(dati, r2Minimo));
}
```

- [ ] **Step 4: Aggiornare l'unico chiamante dell'App e verificare**

In `src/ErgoSpeed.App/ViewModels/StoricoViewModel.cs` (comando `ReportPdf`) passare `_servizi.Archivio.LeggiPreferenze().R2Minimo` a `PdfSessione.Salva`. Il file è CRLF.

Run: `dotnet build` poi `dotnet test`
Expected: 0 avvisi; tutti verdi

- [ ] **Step 5: Commit**

```bash
git add src tests
git commit -m "PDF della sessione con la sezione del profilo creato e PDF del singolo profilo"
```

---

### Task 4: Pulsante "Report PDF del profilo" e verifica visiva

**Files:**
- Modify: `src/ErgoSpeed.App/ViewModels/ProfiliViewModel.cs` (CRLF)
- Modify: `src/ErgoSpeed.App/Views/ProfiliView.xaml` (CRLF)

**Interfaces:**
- Consumes: `LetturaReport.Profilo`, `PdfProfilo.Salva`, `NomeFile.Profilo` (Task 2–3); `Esportazione.Salva(string titolo, string filtro, string nome, Action<string> scrivi, bool apri)` e `Esportazione.FiltroPdf` (esistenti, vedi `AtletiViewModel.ReportPdfAtleta`).
- Produces: `ProfiliViewModel.ReportPdfProfiloCommand`.

L'App non ha test automatici sui ViewModel che aprono finestre di dialogo: la verifica è la build e il controllo visivo.

- [ ] **Step 1: Comando nel ViewModel**

Aggiungere `using ErgoSpeed.Reports;`, l'attributo `[NotifyCanExecuteChangedFor(nameof(ReportPdfProfiloCommand))]` su `_profiloSelezionato` e il metodo:

```csharp
[RelayCommand(CanExecute = nameof(ProfiloAperto))]
private void ReportPdfProfilo()
{
    if (ProfiloSelezionato is not { } riga || AtletaSelezionato is not { } atleta) return;
    var esito = Esportazione.Salva("Report PDF del profilo", Esportazione.FiltroPdf,
        NomeFile.Profilo(atleta, riga.Esercizio, riga.Dati.Data, ".pdf"),
        percorso => PdfProfilo.Salva(LetturaReport.Profilo(_servizi.Archivio, riga.Dati.Id, DateTime.Now), _r2Minimo, percorso),
        apri: true);
    if (esito is { } e) Mostra(e.Testo, e.Errore);
}
```

- [ ] **Step 2: Pulsante nella vista**

In `ProfiliView.xaml` sostituire il pulsante "Elimina profilo" con una riga di due pulsanti:

```xml
<WrapPanel Visibility="{Binding ProfiloAperto, Converter={StaticResource Visibile}}">
    <Button Content="Report PDF del profilo" Command="{Binding ReportPdfProfiloCommand}" Margin="0,0,8,0" />
    <Button Content="Elimina profilo" Command="{Binding EliminaProfiloCommand}" />
</WrapPanel>
```

- [ ] **Step 3: Build**

Run: `dotnet build` (se l'App è aperta e blocca `bin`, compilare in una cartella temporanea con `-o`)
Expected: 0 avvisi, 0 errori

- [ ] **Step 4: Verifica visiva dei PDF**

Generare con un piccolo test temporaneo o dall'App il PDF di una sessione di profilo reale e il PDF di un profilo; convertirli in immagini (`pdfpng.ps1` nello scratchpad, che usa Windows.Data.Pdf) e controllare: pagina verticale del profilo con i quattro grafici interi, zone, nota sulla quota; nel PDF della sessione la pagina del profilo dopo le tabelle.
Expected: grafici non tagliati, nessuna pagina vuota

- [ ] **Step 5: Commit**

```bash
git add src/ErgoSpeed.App
git commit -m "Pulsante Report PDF del profilo nella schermata Profili"
```
