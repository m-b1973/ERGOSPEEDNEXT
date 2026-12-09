# ErgoSpeed Next — Piano 7: report PDF, Excel e CSV

> **Per chi esegue (agenti):** SKILL RICHIESTA: superpowers:subagent-driven-development (consigliata) oppure superpowers:executing-plans per eseguire il piano un task alla volta. I passi usano le caselle (`- [ ]`) per tenere traccia dell'avanzamento.

**Obiettivo:** l'allenatore produce dal programma i report e i file da conservare o consegnare.
- **PDF della sessione:** dallo Storico.
- **PDF dei profili dell'atleta:** dalla scheda in Atleti.
- **Excel:** di una sessione, oppure di tutte le sessioni dei filtri dello Storico.
- **CSV:** delle ripetizioni di una sessione e dei campioni grezzi di una serie.

I PDF servono sia all'atleta sia all'allenatore. Si aprono con un riassunto leggibile (numeri chiave, grafici grandi), poi riportano le tabelle complete e alla fine una breve spiegazione dei termini. Le colonne della fase eccentrica e le curve della potenza del piano 6 entrano nei report.

**Architettura:**
- **Nuovo progetto `ErgoSpeed.Reports`** (dipende da Analysis e Data):
  - `LetturaReport` legge dall'archivio i dati di una sessione, di un periodo o di un atleta e li mette in record semplici;
  - `ColonneReport` definisce una sola volta le colonne comuni a CSV ed Excel;
  - `EsportazioneCsv` ed `EsportazioneExcel` scrivono i file;
  - `GraficiReport` disegna i grafici come PNG con ScottPlot;
  - `PdfSessione` e `PdfAtleta` impaginano i PDF con QuestPDF.
- **`ErgoSpeed.App`:** pulsanti nello Storico e nella scheda atleta, finestra "Salva con nome", messaggi di esito.
- **Database:** nessuna migrazione.

**Tecnologie:** .NET 10, QuestPDF 2026.9.2 (licenza Community), ClosedXML 0.105.1, ScottPlot 5.1.59 (la stessa versione già usata da ScottPlot.WPF), xUnit.

**Documenti di riferimento:** specifica `docs/specifiche/2026-12-07-ergospeed-next-design.md`, §14 con le decisioni del 9 dicembre 2026 (lettori, Excel per periodo, licenza, valori mancanti) e §4 (progetto `ErgoSpeed.Reports`).

Tutti i comandi si eseguono da `C:\Users\matte\Desktop\Spinitalia\ErgoSpeedNext`, sul branch `piano-7` creato da `main`.

## Vincoli globali

- **L'originale non si tocca.** Mai scrivere, spostare o cancellare nella cartella `C:\Users\matte\Desktop\Spinitalia\ergospeed_2023`.
- **Piattaforma:** .NET 10, Windows 10/11 a 64 bit, offline. `TreatWarningsAsErrors` resta attivo.
  - Se `dotnet build` segnala una vulnerabilità di un pacchetto indiretto (avvisi `NU1901`–`NU1904`), si aggiunge un `PackageReference` esplicito alla versione corretta. Non si spengono gli avvisi.
- **Database:** nessuna modifica allo schema.
- **Licenza PDF:** `QuestPDF.Settings.License = LicenseType.Community`, impostata in un solo punto (`Licenza.Imposta`).
- **Regole della specifica da rispettare alla lettera (§14):**
  - **PDF della sessione:** intestazione con atleta, data, massa corporea ed esercizi; per ogni serie la tabella delle ripetizioni con le colonne eccentriche e il grafico a barre; riassunto delle perdite di velocità;
  - **PDF dell'atleta:**
    - profili carico-velocità e forza-velocità più recenti per esercizio, con i grafici (comprese le curve carico-potenza e potenza-velocità);
    - andamento di 1RM, F0, V0 e Pmax nel tempo;
    - nota sulla quota di massa corporea usata;
  - **Excel:** un file per sessione o per periodo, con un foglio "Ripetizioni" (colonne concentriche ed eccentriche) e uno "Profili";
  - **CSV:** ripetizioni di una sessione con le colonne eccentriche, separatore `;` e virgola decimale; campioni grezzi di una serie;
  - **Excel per periodo:** le sessioni dei filtri dello Storico senza il limite di 500; con un esercizio scelto, solo le sue serie;
  - **Valori mancanti:** "–" nei PDF, cella vuota in CSV ed Excel.
- **Formati:**
  - numeri e date dei file sempre in italiano (`it-IT`), qualunque sia la lingua di Windows;
  - CSV in UTF-8 con BOM, così Excel legge bene le lettere accentate;
  - in Excel i numeri sono celle numeriche, non testo.
- **Interfaccia:**
  - testi in italiano e tema scuro;
  - pulsanti alti almeno 48 px;
  - un errore di salvataggio è un messaggio rosso, mai un crash;
  - dopo il salvataggio un PDF si apre da solo con il programma predefinito.
- **Fine riga dei file:** i file `.cs` di Analysis, Data, Live, Reports e dei test sono LF, quelli di App sono CRLF. Non usare `sed -i` sui file di App, perché toglie i CRLF. Dopo modifiche fatte con uno script controllare `git diff --stat`.
- **Commit:** ogni messaggio di commit termina con la riga `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Cosa controllare in revisione

1. **Sessione importata da un riepilogo:** MPV e discesa mancano e la serie non ha campioni. PDF, Excel e CSV mostrano "–" o celle vuote, senza crash. "CSV campioni" lo spiega senza aprire la finestra di salvataggio. Test nei Task 2 e 3; App nel Task 5.
2. **File di destinazione aperto in Excel, o cartella senza permesso di scrittura:** messaggio rosso "File non salvato…", nessun crash e nessun CSV vuoto lasciato a metà. Test nel Task 2; App nel Task 5.
3. **Nomi con caratteri non validi nei nomi di file (`/ : ? *`) o con `;` e virgolette:** il nome proposto per il file è pulito e nel CSV il campo va tra virgolette. Test nei Task 1 e 2.
4. **Atleta senza profili, profilo senza forza-velocità, carico ottimale negativo:** il PDF dell'atleta spiega cosa manca e non disegna il punto di Pmax fuori dal grafico. Test nei Task 3 e 4.
5. **Excel per periodo:** con filtri che non trovano sessioni c'è un messaggio e nessun file; con più di 500 sessioni le esporta tutte. Test nel Task 1; App nel Task 5.

---

## Struttura dei file

```
src/ErgoSpeed.Reports/ErgoSpeed.Reports.csproj        progetto nuovo (QuestPDF, ClosedXML, ScottPlot)
src/ErgoSpeed.Reports/Licenza.cs                       licenza Community di QuestPDF
src/ErgoSpeed.Reports/FormatoReport.cs                 numeri e date in italiano, "–" per i mancanti
src/ErgoSpeed.Reports/NomeFile.cs                      nomi di file proposti, ripuliti
src/ErgoSpeed.Reports/DatiReport.cs                    record dei report e LetturaReport
src/ErgoSpeed.Reports/ColonneReport.cs                 colonne comuni a CSV ed Excel
src/ErgoSpeed.Reports/EsportazioneCsv.cs               CSV delle ripetizioni e dei campioni
src/ErgoSpeed.Reports/EsportazioneExcel.cs             Excel con fogli Ripetizioni e Profili
src/ErgoSpeed.Reports/GraficiReport.cs                 grafici PNG per i PDF
src/ErgoSpeed.Reports/StilePdf.cs                      stile comune dei PDF (pagina, tabelle, glossario)
src/ErgoSpeed.Reports/PdfSessione.cs                   PDF della sessione
src/ErgoSpeed.Reports/PdfAtleta.cs                     PDF dei profili dell'atleta
src/ErgoSpeed.App/Esportazione.cs                      finestra "Salva con nome", apertura del PDF, messaggi
src/ErgoSpeed.App/ViewModels/StoricoViewModel.cs, Views/StoricoView.xaml    (modifica) pulsanti di esportazione
src/ErgoSpeed.App/ViewModels/AtletiViewModel.cs, Views/AtletiView.xaml      (modifica) PDF dei profili
tests/ErgoSpeed.Tests/Supporto/DatiReportProva.cs      ripetizioni, serie e profili di prova
tests/ErgoSpeed.Tests/LibrerieReportTest.cs, NomeFileTest.cs, LetturaReportTest.cs,
tests/ErgoSpeed.Tests/EsportazioneCsvTest.cs, EsportazioneExcelTest.cs, GraficiReportTest.cs,
tests/ErgoSpeed.Tests/PdfSessioneTest.cs, PdfAtletaTest.cs
docs/collaudi/2026-12-collaudo-piano-7.md
```

---

### Task 1: progetto `ErgoSpeed.Reports`, lettura dei dati e nomi dei file

**File:**
- Creare: `src/ErgoSpeed.Reports/ErgoSpeed.Reports.csproj`, `Licenza.cs`, `FormatoReport.cs`, `NomeFile.cs`, `DatiReport.cs`.
- Modificare: `ErgoSpeed.slnx`, `tests/ErgoSpeed.Tests/ErgoSpeed.Tests.csproj`.
- Test: `tests/ErgoSpeed.Tests/Supporto/DatiReportProva.cs`, `LibrerieReportTest.cs`, `NomeFileTest.cs`, `LetturaReportTest.cs`.

**Interfacce:**
- Usa (piani 1–6):
  - `Archivio`: `LeggiSessione(id) → RiepilogoSessione`, `SerieDellaSessione(id) → RiepilogoSerie[]`, `LeggiSerie(id) → SerieSalvata`, `Sessioni(FiltroSessioni, int? limite = null)`, `Atleti()`, `Esercizi()`, `UltimiProfili(atletaId)`, `Profili(atletaId, esercizioId)` (dal più recente), `UltimaMassaCorporea(atletaId) → double?`, `SalvaSerie`, `SalvaProfilo(atletaId, esercizioId, data, sessioneId?, cv, fv?)`;
  - `Ripetizione.Valore(MetricaPrincipale)`, `MisureEccentriche.VelocitaMedia`;
  - `CalcoloProfili.CaricoVelocita(punti, mvt, metrica)`, `CalcoloProfili.ForzaVelocita(punti, massa)`.
- Produce (namespace `ErgoSpeed.Reports`):
  - `FormatoReport.Italiano : CultureInfo`, `Num(double, string) : string`, `Data(DateTime)`, `DataOra(DateTime)`, `Kg(double)`;
  - `NomeFile`:
    - `Pulito(string) : string`;
    - `Sessione(RiepilogoSessione, string coda)`;
    - `Atleta(Atleta, DateTime giorno, string coda)`;
    - `Periodo(string? atleta, DateTime? da, DateTime? a, string coda)`;
  - `record SerieReport(SerieSalvata Serie, string Esercizio)` con `Valide`, `RipetizioniValide`, `Migliore`, `PerditaFinale`, `DiscesaMedia`;
  - `record DatiSessione(RiepilogoSessione Sessione, IReadOnlyList<SerieReport> Serie)`;
  - `record ProfiliEsercizio(Esercizio Esercizio, IReadOnlyList<ProfiloSalvato> Storia)` con `Ultimo`;
  - `record DatiAtleta(Atleta Atleta, double? MassaCorporeaKg, IReadOnlyList<ProfiliEsercizio> Esercizi, DateTime Generato)`;
  - `record RigaProfiloReport(string Atleta, string Esercizio, ProfiloSalvato Profilo)`;
  - `static class LetturaReport`:
    - `Sessione(Archivio, long sessioneId, long? esercizioId = null) : DatiSessione`;
    - `Sessioni(Archivio, FiltroSessioni) : IReadOnlyList<DatiSessione>`;
    - `Profili(Archivio, IEnumerable<DatiSessione>) : IReadOnlyList<RigaProfiloReport>`;
    - `Atleta(Archivio, long atletaId, DateTime adesso) : DatiAtleta`.
- **Regole:**
  - **migliore:** il valore più alto della metrica della serie tra le ripetizioni non escluse; NaN se nessuna lo ha;
  - **perdita finale:** quella dell'ultima ripetizione non esclusa, con i valori negativi portati a 0; NaN se manca;
  - **ordine:** serie per numero d'ordine, sessioni dalla più vecchia, profili dal più vecchio, esercizi in ordine alfabetico;
  - **periodo:** con `EsercizioId` nel filtro restano solo le serie di quell'esercizio; nessun limite al numero di sessioni.

- [ ] **Passo 1: creare il branch, il progetto e i riferimenti**

```powershell
git switch -c piano-7
```

`src/ErgoSpeed.Reports/ErgoSpeed.Reports.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <ItemGroup>
    <ProjectReference Include="..\ErgoSpeed.Analysis\ErgoSpeed.Analysis.csproj" />
    <ProjectReference Include="..\ErgoSpeed.Data\ErgoSpeed.Data.csproj" />
  </ItemGroup>

  <ItemGroup>
    <PackageReference Include="ClosedXML" Version="0.105.1" />
    <PackageReference Include="QuestPDF" Version="2026.9.2" />
    <PackageReference Include="ScottPlot" Version="5.1.59" />
  </ItemGroup>

  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>

</Project>
```

In `ErgoSpeed.slnx`, dentro `<Folder Name="/src/">` dopo la riga di `ErgoSpeed.ProtocolProbe`:

```xml
    <Project Path="src/ErgoSpeed.Reports/ErgoSpeed.Reports.csproj" />
```

In `tests/ErgoSpeed.Tests/ErgoSpeed.Tests.csproj`, nel gruppo dei `ProjectReference`:

```xml
    <ProjectReference Include="..\..\src\ErgoSpeed.Reports\ErgoSpeed.Reports.csproj" />
```

- [ ] **Passo 2: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/Supporto/DatiReportProva.cs`:

```csharp
using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;

namespace ErgoSpeed.Tests.Supporto;

/// <summary>Ripetizioni, serie e profili di prova per i test dei report.</summary>
public static class DatiReportProva
{
    /// <summary>
    /// Ripetizione con MPV e velocità media date, forza F = 2000 − 1000·MPV e una discesa di 0,8 s alla velocità
    /// discesaMs (null = senza fase eccentrica). La salita dura 0,5 s, quindi Ecc./Conc. = 1,6.
    /// </summary>
    public static Ripetizione Rip(int numero, double mpv, double vMedia, double? discesaMs = 0.6) =>
        new(numero,
            new MisureFase(VersoFase.Concentrica, 0, 500, 0.5, vMedia, vMedia * 1.8, 0.2, 300),
            new MisurePropulsive(0.4, 0.8, mpv, 2000 - 1000 * mpv, (2000 - 1000 * mpv) * mpv, 2000),
            discesaMs is { } v ? new MisureFase(VersoFase.Eccentrica, 1, 500, 0.8, v, v * 1.5, 0.3, 200) : null);

    /// <summary>Ripetizione importata da un riepilogo: niente MPV né forza, niente discesa.</summary>
    public static Ripetizione RipDaRiepilogo(int numero, double vMedia) =>
        new(numero,
            new MisureFase(VersoFase.Concentrica, 0, 600, 0.6, vMedia, vMedia * 1.8, 0.2, 300),
            new MisurePropulsive(double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN),
            null);

    public static long Serie(Archivio archivio, long sessione, long esercizio, double carico,
        params (Ripetizione Rip, bool Esclusa, double? Perdita)[] ripetizioni) =>
        archivio.SalvaSerie(new SerieDaSalvare(sessione, esercizio, carico, StatoSerie.Completa, "serie", 0.1,
            MetricaPrincipale.Mpv, [new Campione(0, 0), new Campione(0.5, 250)],
            ripetizioni.Select(r => new RipetizioneArchiviata(r.Rip, r.Esclusa, r.Perdita)).ToList()));

    /// <summary>
    /// Profilo da tre carichi con v = 1,3 + spostamento − 0,005·carico (1RM 200 kg senza spostamento, 220 kg con 0,1)
    /// e F = 2000 − 1000·v: F0 2000 N, V0 2 m/s, Pmax 1000 W, carico ottimale 60 kg.
    /// </summary>
    public static long Profilo(Archivio archivio, long atleta, long esercizio, DateTime data, double spostamento = 0)
    {
        double[] carichi = [60, 100, 140];
        var cv = CalcoloProfili.CaricoVelocita(
            carichi.Select(c => new PuntoCaricoVelocita(c, 1.3 + spostamento - 0.005 * c)), 0.30, MetricaPrincipale.Mpv);
        var fv = CalcoloProfili.ForzaVelocita(
            carichi.Select(c => 1.3 - 0.005 * c).Zip(carichi, (v, c) => new PuntoForzaVelocita(c, 2000 - 1000 * v, v)), 80);
        return archivio.SalvaProfilo(atleta, esercizio, data, null, cv, fv);
    }
}
```

`tests/ErgoSpeed.Tests/LibrerieReportTest.cs`:

```csharp
using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace ErgoSpeed.Tests;

public class LibrerieReportTest
{
    [Fact]
    public void PdfConGraficoScottPlotEFoglioExcel_SiGeneranoNelloStessoProgramma()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var grafico = new ScottPlot.Plot();
        grafico.Add.Scatter(new double[] { 0, 1, 2 }, new double[] { 1, 0.8, 0.6 });
        byte[] png = grafico.GetImageBytes(400, 300, ScottPlot.ImageFormat.Png);

        byte[] pdf = Document.Create(d => d.Page(p => p.Content().Column(c =>
        {
            c.Item().Text("Velocità media 0,82 m/s – R² 0,99 · perdita 10%");
            c.Item().Image(png);
        }))).GeneratePdf();

        using var cartella = new XLWorkbook();
        cartella.Worksheets.Add("Prova").Cell(1, 1).Value = 1.5;
        using var flusso = new MemoryStream();
        cartella.SaveAs(flusso);

        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png[..4]);
        Assert.True(flusso.Length > 0);
    }
}
```

`tests/ErgoSpeed.Tests/NomeFileTest.cs`:

```csharp
using ErgoSpeed.Data;
using ErgoSpeed.Reports;

namespace ErgoSpeed.Tests;

public class NomeFileTest
{
    private static readonly RiepilogoSessione Sessione = new(1, 2, "Mario Rossi/Bianchi", new DateTime(2026, 12, 9, 18, 5, 0),
        80, TipoSessione.Allenamento, null, 2, "Squat", false);

    [Theory]
    [InlineData("Rossi/Bianchi: prova?", "Rossi-Bianchi- prova-")]
    [InlineData("  Mario Rossi  ", "Mario Rossi")]
    [InlineData("...", "ErgoSpeed")]
    [InlineData("", "ErgoSpeed")]
    public void Pulito_SostituisceICaratteriNonValidi(string testo, string atteso) =>
        Assert.Equal(atteso, NomeFile.Pulito(testo));

    [Fact]
    public void Sessione_AtletaDataEOra()
    {
        Assert.Equal("Mario Rossi-Bianchi 2026-12-09 18.05.pdf", NomeFile.Sessione(Sessione, ".pdf"));
        Assert.Equal("Mario Rossi-Bianchi 2026-12-09 18.05 serie 2 campioni.csv",
            NomeFile.Sessione(Sessione, " serie 2 campioni.csv"));
    }

    [Fact]
    public void Atleta_NomeEGiorno() =>
        Assert.Equal("Mario Rossi profili 2026-12-09.pdf",
            NomeFile.Atleta(new Atleta(1, "Mario", "Rossi", null, null, null), new DateTime(2026, 12, 9), ".pdf"));

    [Fact]
    public void Periodo_ConESenzaFiltri()
    {
        Assert.Equal("sessioni tutti gli atleti.xlsx", NomeFile.Periodo(null, null, null, ".xlsx"));
        Assert.Equal("sessioni Mario Rossi dal 2026-11-01 al 2026-11-30.xlsx",
            NomeFile.Periodo("Mario Rossi", new DateTime(2026, 11, 1), new DateTime(2026, 11, 30), ".xlsx"));
    }
}
```

`tests/ErgoSpeed.Tests/LetturaReportTest.cs`:

```csharp
using ErgoSpeed.Data;
using ErgoSpeed.Reports;
using ErgoSpeed.Tests.Supporto;
using static ErgoSpeed.Tests.Supporto.DatiReportProva;

namespace ErgoSpeed.Tests;

public sealed class LetturaReportTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();
    private readonly long _atleta;
    private readonly long _sessione;

    public LetturaReportTest()
    {
        _atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        _sessione = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 12, 1, 18, 0, 0), 80, TipoSessione.Allenamento);
    }

    public void Dispose() => _db.Dispose();

    private long Squat => _db.Esercizio("Squat").Id;
    private long Panca => _db.Esercizio("Panca piana").Id;

    [Fact]
    public void Sessione_SerieInOrdineConMiglioreEPerditaSenzaLeEscluse()
    {
        Serie(_db.Archivio, _sessione, Squat, 60, (Rip(1, 1.0, 0.9), false, 0.0), (Rip(2, 1.2, 1.0), true, null),
            (Rip(3, 0.9, 0.8), false, 0.10));
        Serie(_db.Archivio, _sessione, Panca, 40, (Rip(1, 0.7, 0.6, discesaMs: null), false, -0.02));

        var dati = LetturaReport.Sessione(_db.Archivio, _sessione);

        Assert.Equal("Mario Rossi", dati.Sessione.NomeAtleta);
        Assert.Equal(new[] { "Squat", "Panca piana" }, dati.Serie.Select(s => s.Esercizio));
        var squat = dati.Serie[0];
        Assert.Equal(2, squat.RipetizioniValide);
        Assert.Equal(1.0, squat.Migliore, 9);
        Assert.Equal(0.10, squat.PerditaFinale, 9);
        Assert.Equal(0.6, squat.DiscesaMedia, 9);
        Assert.Equal(0, dati.Serie[1].PerditaFinale);
        Assert.True(double.IsNaN(dati.Serie[1].DiscesaMedia));
    }

    [Fact]
    public void Sessione_SenzaMpv_MiglioreNaN()
    {
        Serie(_db.Archivio, _sessione, Squat, 60, (RipDaRiepilogo(1, 0.9), false, null));

        var serie = LetturaReport.Sessione(_db.Archivio, _sessione).Serie.Single();

        Assert.True(double.IsNaN(serie.Migliore));
        Assert.True(double.IsNaN(serie.PerditaFinale));
    }

    [Fact]
    public void Sessioni_DallaPiuVecchiaConLeSoleSerieDellEsercizioFiltrato()
    {
        long seconda = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 12, 3, 18, 0, 0), 80, TipoSessione.Allenamento);
        Serie(_db.Archivio, seconda, Squat, 70, (Rip(1, 0.9, 0.8), false, 0.0));
        Serie(_db.Archivio, _sessione, Squat, 60, (Rip(1, 1.0, 0.9), false, 0.0));
        Serie(_db.Archivio, _sessione, Panca, 40, (Rip(1, 0.7, 0.6), false, 0.0));

        var dati = LetturaReport.Sessioni(_db.Archivio, new FiltroSessioni(AtletaId: _atleta, EsercizioId: Squat));

        Assert.Equal(new[] { _sessione, seconda }, dati.Select(d => d.Sessione.Id));
        Assert.All(dati, d => Assert.All(d.Serie, s => Assert.Equal("Squat", s.Esercizio)));
    }

    [Fact]
    public void Sessioni_PiuDiCinquecento_TutteEsportate()
    {
        for (int i = 0; i < 501; i++)
            _db.Archivio.CreaSessione(_atleta, new DateTime(2025, 1, 1).AddHours(i), 80, TipoSessione.Allenamento);

        var dati = LetturaReport.Sessioni(_db.Archivio, new FiltroSessioni(AtletaId: _atleta));

        Assert.Equal(502, dati.Count);
    }

    [Fact]
    public void Profili_DegliAtletiEdEserciziEsportatiDalPiuVecchio()
    {
        Serie(_db.Archivio, _sessione, Squat, 60, (Rip(1, 1.0, 0.9), false, 0.0));
        Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 12, 5), 0.1);
        Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 11, 1));
        Profilo(_db.Archivio, _atleta, Panca, new DateTime(2026, 11, 2));

        var righe = LetturaReport.Profili(_db.Archivio, [LetturaReport.Sessione(_db.Archivio, _sessione)]);

        Assert.Equal(new[] { new DateTime(2026, 11, 1), new DateTime(2026, 12, 5) }, righe.Select(r => r.Profilo.Data));
        Assert.All(righe, r => Assert.Equal(("Mario Rossi", "Squat"), (r.Atleta, r.Esercizio)));
    }

    [Fact]
    public void Atleta_ProfiliPerEsercizioInOrdineAlfabeticoEDalPiuVecchio()
    {
        _db.Archivio.RegistraMassaCorporea(_atleta, new DateTime(2026, 12, 1), 81.5);
        Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 12, 5), 0.1);
        Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 12, 1));
        Profilo(_db.Archivio, _atleta, Panca, new DateTime(2026, 12, 3));

        var dati = LetturaReport.Atleta(_db.Archivio, _atleta, new DateTime(2026, 12, 9, 10, 0, 0));

        Assert.Equal("Mario Rossi", dati.Atleta.NomeCompleto);
        Assert.Equal(81.5, dati.MassaCorporeaKg);
        Assert.Equal(new[] { "Panca piana", "Squat" }, dati.Esercizi.Select(e => e.Esercizio.Nome));
        var squat = dati.Esercizi[1];
        Assert.Equal(new[] { new DateTime(2026, 12, 1), new DateTime(2026, 12, 5) }, squat.Storia.Select(p => p.Data));
        Assert.Equal(220, squat.Ultimo.CaricoVelocita.UnoRmKg, 6);
    }

    [Fact]
    public void Atleta_SenzaProfili_NessunEsercizio()
    {
        var dati = LetturaReport.Atleta(_db.Archivio, _atleta, DateTime.Now);

        Assert.Empty(dati.Esercizi);
        Assert.Null(dati.MassaCorporeaKg);
    }
}
```

- [ ] **Passo 3: eseguire i test e vederli fallire**

Eseguire: `dotnet test --filter "FullyQualifiedName~LibrerieReportTest|FullyQualifiedName~NomeFileTest|FullyQualifiedName~LetturaReportTest"`
Atteso: la compilazione fallisce perché `NomeFile`, `LetturaReport` e i record dei report non esistono. Se fallisce già il ripristino dei pacchetti, si risolve prima quello (vedi Vincoli globali).

- [ ] **Passo 4: scrivere il codice**

`src/ErgoSpeed.Reports/Licenza.cs`:

```csharp
using QuestPDF.Infrastructure;

namespace ErgoSpeed.Reports;

internal static class Licenza
{
    /// <summary>QuestPDF Community: gratuita per uso personale (decisione del 9 dicembre 2026, §14).</summary>
    internal static void Imposta() => QuestPDF.Settings.License = LicenseType.Community;
}
```

`src/ErgoSpeed.Reports/FormatoReport.cs`:

```csharp
using System.Globalization;

namespace ErgoSpeed.Reports;

/// <summary>Numeri e date dei report sempre in italiano; un valore mancante (NaN) diventa "–".</summary>
public static class FormatoReport
{
    public static CultureInfo Italiano { get; } = CultureInfo.GetCultureInfo("it-IT");

    public static string Num(double valore, string formato) =>
        double.IsFinite(valore) ? valore.ToString(formato, Italiano) : "–";

    public static string Data(DateTime d) => d.ToString("dd/MM/yyyy", Italiano);

    public static string DataOra(DateTime d) => d.ToString("dd/MM/yyyy HH:mm", Italiano);

    public static string Kg(double kg) => double.IsFinite(kg) ? $"{Num(kg, "0.#")} kg" : "–";
}
```

`src/ErgoSpeed.Reports/NomeFile.cs`:

```csharp
using System.Globalization;
using ErgoSpeed.Data;

namespace ErgoSpeed.Reports;

/// <summary>Nomi proposti nella finestra "Salva con nome", senza caratteri vietati da Windows.</summary>
public static class NomeFile
{
    public static string Pulito(string testo)
    {
        var vietati = Path.GetInvalidFileNameChars();
        string pulito = new string(testo.Select(c => vietati.Contains(c) ? '-' : c).ToArray()).Trim().TrimEnd('.');
        return pulito.Length == 0 ? "ErgoSpeed" : pulito;
    }

    /// <summary>Atleta, data e ora della sessione, seguiti da coda (ad esempio ".pdf" o " serie 2 campioni.csv").</summary>
    public static string Sessione(RiepilogoSessione s, string coda) =>
        Pulito($"{s.NomeAtleta} {s.DataOra.ToString("yyyy-MM-dd HH.mm", CultureInfo.InvariantCulture)}") + coda;

    public static string Atleta(Atleta a, DateTime giorno, string coda) =>
        Pulito($"{a.NomeCompleto} profili {Giorno(giorno)}") + coda;

    public static string Periodo(string? atleta, DateTime? da, DateTime? a, string coda) =>
        Pulito($"sessioni {atleta ?? "tutti gli atleti"}" + (da is { } d ? $" dal {Giorno(d)}" : "") +
               (a is { } fine ? $" al {Giorno(fine)}" : "")) + coda;

    private static string Giorno(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
```

`src/ErgoSpeed.Reports/DatiReport.cs`:

```csharp
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;

namespace ErgoSpeed.Reports;

/// <summary>Una serie salvata con il nome dell'esercizio e i valori riassuntivi dei report.</summary>
public sealed record SerieReport(SerieSalvata Serie, string Esercizio)
{
    public IEnumerable<Ripetizione> Valide => Serie.Ripetizioni.Where(r => !r.Esclusa).Select(r => r.Misure);

    public int RipetizioniValide => Serie.Ripetizioni.Count(r => !r.Esclusa);

    /// <summary>Valore più alto della metrica della serie tra le ripetizioni valide; NaN se nessuna lo ha.</summary>
    public double Migliore =>
        Valide.Select(r => r.Valore(Serie.Metrica)).Where(double.IsFinite).DefaultIfEmpty(double.NaN).Max();

    /// <summary>Perdita dell'ultima ripetizione valida come frazione, 0 se più veloce del riferimento; NaN se manca.</summary>
    public double PerditaFinale =>
        Serie.Ripetizioni.LastOrDefault(r => !r.Esclusa)?.Perdita is { } p ? Math.Max(0, p) : double.NaN;

    /// <summary>Velocità media eccentrica delle ripetizioni valide; NaN se nessuna ha la discesa.</summary>
    public double DiscesaMedia => MisureEccentriche.VelocitaMedia(Valide);
}

public sealed record DatiSessione(RiepilogoSessione Sessione, IReadOnlyList<SerieReport> Serie);

/// <summary>Profili di un esercizio dal più vecchio al più recente (almeno uno).</summary>
public sealed record ProfiliEsercizio(Esercizio Esercizio, IReadOnlyList<ProfiloSalvato> Storia)
{
    public ProfiloSalvato Ultimo => Storia[^1];
}

public sealed record DatiAtleta(Atleta Atleta, double? MassaCorporeaKg, IReadOnlyList<ProfiliEsercizio> Esercizi,
    DateTime Generato);

/// <summary>Una riga del foglio Profili dell'Excel.</summary>
public sealed record RigaProfiloReport(string Atleta, string Esercizio, ProfiloSalvato Profilo);

/// <summary>Legge dall'archivio i dati dei report (§14).</summary>
public static class LetturaReport
{
    /// <summary>La sessione con le serie in ordine; con esercizioId solo le serie di quell'esercizio.</summary>
    public static DatiSessione Sessione(Archivio archivio, long sessioneId, long? esercizioId = null)
    {
        var serie = archivio.SerieDellaSessione(sessioneId)
            .Where(s => esercizioId is null || s.EsercizioId == esercizioId)
            .OrderBy(s => s.Ordine)
            .Select(s => new SerieReport(archivio.LeggiSerie(s.Id), s.NomeEsercizio))
            .ToList();
        return new DatiSessione(archivio.LeggiSessione(sessioneId), serie);
    }

    /// <summary>Le sessioni dei filtri dello Storico dalla più vecchia, senza limite di numero.</summary>
    public static IReadOnlyList<DatiSessione> Sessioni(Archivio archivio, FiltroSessioni filtro) =>
        archivio.Sessioni(filtro)
            .OrderBy(s => s.DataOra).ThenBy(s => s.Id)
            .Select(s => Sessione(archivio, s.Id, filtro.EsercizioId))
            .ToList();

    /// <summary>Tutti i profili degli atleti e degli esercizi presenti nelle sessioni, dal più vecchio.</summary>
    public static IReadOnlyList<RigaProfiloReport> Profili(Archivio archivio, IEnumerable<DatiSessione> sessioni)
    {
        var coppie = sessioni
            .SelectMany(s => s.Serie.Select(x => (s.Sessione.AtletaId, s.Sessione.NomeAtleta, x.Serie.EsercizioId, x.Esercizio)))
            .Distinct()
            .OrderBy(c => c.NomeAtleta, StringComparer.CurrentCulture)
            .ThenBy(c => c.Esercizio, StringComparer.CurrentCulture);
        return coppie
            .SelectMany(c => archivio.Profili(c.AtletaId, c.EsercizioId)
                .OrderBy(p => p.Data).ThenBy(p => p.Id)
                .Select(p => new RigaProfiloReport(c.NomeAtleta, c.Esercizio, p)))
            .ToList();
    }

    /// <summary>I profili dell'atleta raggruppati per esercizio, con l'ultima massa corporea registrata.</summary>
    public static DatiAtleta Atleta(Archivio archivio, long atletaId, DateTime adesso)
    {
        var atleta = archivio.Atleti().FirstOrDefault(a => a.Id == atletaId)
                     ?? throw new KeyNotFoundException($"Atleta {atletaId} non trovato.");
        var esercizi = archivio.Esercizi().ToDictionary(e => e.Id);
        var gruppi = archivio.UltimiProfili(atletaId)
            .Where(p => esercizi.ContainsKey(p.EsercizioId))
            .Select(p => new ProfiliEsercizio(esercizi[p.EsercizioId],
                archivio.Profili(atletaId, p.EsercizioId).OrderBy(x => x.Data).ThenBy(x => x.Id).ToList()))
            .OrderBy(g => g.Esercizio.Nome, StringComparer.CurrentCulture)
            .ToList();
        return new DatiAtleta(atleta, archivio.UltimaMassaCorporea(atletaId), gruppi, adesso);
    }
}
```

- [ ] **Passo 5: eseguire i test**

Eseguire: `dotnet test --filter "FullyQualifiedName~LibrerieReportTest|FullyQualifiedName~NomeFileTest|FullyQualifiedName~LetturaReportTest"`
Atteso: tutti superati.

Se il test delle librerie fallisce sui caratteri ("–", "²", "·"), si imposta un carattere di Windows nello stile di pagina (`DefaultTextStyle(t => t.FontFamily("Segoe UI"))`) e si annota la decisione nel registro.

- [ ] **Passo 6: tutta la suite e commit**

Eseguire: `dotnet test`
Atteso: tutti superati, 0 avvisi.

```powershell
git add ErgoSpeed.slnx src/ErgoSpeed.Reports tests/ErgoSpeed.Tests
git commit -m "Report: progetto ErgoSpeed.Reports, lettura dei dati e nomi dei file" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 2: CSV ed Excel

**File:**
- Creare: `src/ErgoSpeed.Reports/ColonneReport.cs`, `EsportazioneCsv.cs`, `EsportazioneExcel.cs`.
- Test: `tests/ErgoSpeed.Tests/EsportazioneCsvTest.cs`, `EsportazioneExcelTest.cs`.

**Interfacce:**
- Usa (Task 1): `DatiSessione`, `SerieReport`, `RigaProfiloReport`, `LetturaReport`, `FormatoReport.Italiano`, `DatiReportProva`.
- Produce:
  - `record Colonna<T>(string Intestazione, Func<T, object> Valore)`: il valore è `double` (NaN = vuoto), `string` o `DateTime`;
  - `record RigaEsportata(DatiSessione Sessione, SerieReport Serie, RipetizioneArchiviata Ripetizione)` con `Misure`;
  - `static class ColonneReport`:
    - `Ripetizioni : IReadOnlyList<Colonna<RigaEsportata>>` (21 colonne);
    - `Profili : IReadOnlyList<Colonna<RigaProfiloReport>>` (17 colonne);
    - `Righe(IEnumerable<DatiSessione>) : IEnumerable<RigaEsportata>`;
  - `static class EsportazioneCsv`:
    - `Ripetizioni(IEnumerable<DatiSessione>, TextWriter)`;
    - `Campioni(SerieSalvata, TextWriter)`: `ArgumentException` se la serie non ha campioni;
    - `Salva(string percorso, Action<TextWriter>)`;
    - `Campo(object?) : string`;
  - `static class EsportazioneExcel`: `Salva(IReadOnlyList<DatiSessione>, IReadOnlyList<RigaProfiloReport>, string percorso)`.
- **Regole:**
  - **CSV:**
    - separatore `;`, numeri con la virgola e fino a 6 decimali, data `dd/MM/yyyy HH:mm`;
    - NaN diventa un campo vuoto;
    - un testo con `;`, virgolette o a capo va tra virgolette, con le virgolette interne raddoppiate;
  - **`Salva`:** prepara tutto il testo in memoria e scrive il file solo alla fine. Se la preparazione fallisce non resta nessun file; il file è UTF-8 con BOM;
  - **Excel:** intestazioni in grassetto e prima riga bloccata; numeri come celle numeriche, NaN come cella vuota, date come celle data.

- [ ] **Passo 1: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/EsportazioneCsvTest.cs`:

```csharp
using ErgoSpeed.Data;
using ErgoSpeed.Reports;
using ErgoSpeed.Tests.Supporto;
using static ErgoSpeed.Tests.Supporto.DatiReportProva;

namespace ErgoSpeed.Tests;

public sealed class EsportazioneCsvTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();
    private readonly long _atleta;
    private readonly long _sessione;

    public EsportazioneCsvTest()
    {
        _atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        _sessione = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 12, 1, 18, 0, 0), 80, TipoSessione.Allenamento);
    }

    public void Dispose() => _db.Dispose();

    private long Squat => _db.Esercizio("Squat").Id;

    private static string[] Righe(string testo) => testo.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    [Fact]
    public void Ripetizioni_IntestazioneEValoriInItaliano()
    {
        Serie(_db.Archivio, _sessione, Squat, 62.5, (Rip(1, 0.95, 0.85), false, 0.1),
            (RipDaRiepilogo(2, 0.8), true, null));
        var testo = new StringWriter();

        EsportazioneCsv.Ripetizioni([LetturaReport.Sessione(_db.Archivio, _sessione)], testo);

        var righe = Righe(testo.ToString());
        Assert.Equal(3, righe.Length);
        Assert.Equal(string.Join(';', ColonneReport.Ripetizioni.Select(c => c.Intestazione)), righe[0]);
        Assert.StartsWith("Data;Atleta;Esercizio;Serie;Carico (kg);Rip.;Esclusa;MPV (m/s)", righe[0]);
        Assert.EndsWith("Ecc. durata (s);Ecc. V media (m/s);Ecc. V picco (m/s);Ecc./Conc.", righe[0]);
        var prima = righe[1].Split(';');
        Assert.Equal(new[] { "01/12/2026 18:00", "Mario Rossi", "Squat", "1", "62,5", "1", "no", "0,95" }, prima[..8]);
        Assert.Equal("10", prima[16]);
        Assert.Equal(new[] { "0,8", "0,6", "0,9", "1,6" }, prima[17..]);
        var seconda = righe[2].Split(';');
        Assert.Equal("sì", seconda[6]);
        Assert.Equal("", seconda[7]);
        Assert.Equal("", seconda[16]);
        Assert.Equal(new[] { "", "", "", "" }, seconda[17..]);
    }

    [Theory]
    [InlineData("Rossi; Mario", "\"Rossi; Mario\"")]
    [InlineData("detto \"Il Toro\"", "\"detto \"\"Il Toro\"\"\"")]
    [InlineData("Squat", "Squat")]
    public void Campo_TestoConSeparatoriTraVirgolette(string testo, string atteso) =>
        Assert.Equal(atteso, EsportazioneCsv.Campo(testo));

    [Fact]
    public void Campo_NumeriEMancanti()
    {
        Assert.Equal("1234,5", EsportazioneCsv.Campo(1234.5));
        Assert.Equal("0,333333", EsportazioneCsv.Campo(1.0 / 3));
        Assert.Equal("", EsportazioneCsv.Campo(double.NaN));
        Assert.Equal("", EsportazioneCsv.Campo(null));
    }

    [Fact]
    public void Campioni_TempoEPosizione()
    {
        long id = Serie(_db.Archivio, _sessione, Squat, 60, (Rip(1, 1.0, 0.9), false, 0.0));
        var testo = new StringWriter();

        EsportazioneCsv.Campioni(_db.Archivio.LeggiSerie(id), testo);

        Assert.Equal(new[] { "Tempo (s);Posizione (mm)", "0;0", "0,5;250" }, Righe(testo.ToString()));
    }

    [Fact]
    public void Campioni_SerieSenzaCampioni_ErroreChiaro()
    {
        long id = _db.Archivio.SalvaSerie(new SerieDaSalvare(_sessione, Squat, 60, StatoSerie.Completa, "importato", 0.1,
            ErgoSpeed.Analysis.Ripetizioni.MetricaPrincipale.VelocitaMedia, [],
            [new RipetizioneArchiviata(RipDaRiepilogo(1, 0.8), false, null)], OrigineSerie.ImportataRiepilogo));

        var errore = Assert.Throws<ArgumentException>(
            () => EsportazioneCsv.Campioni(_db.Archivio.LeggiSerie(id), new StringWriter()));

        Assert.Contains("campioni", errore.Message);
    }

    [Fact]
    public void Salva_Utf8ConBom()
    {
        string percorso = Path.Combine(_db.Cartella, "prova.csv");

        EsportazioneCsv.Salva(percorso, w => w.WriteLine("Velocità;sì"));

        var contenuto = File.ReadAllBytes(percorso);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, contenuto[..3]);
        Assert.Equal("Velocità;sì", File.ReadAllText(percorso).TrimEnd());
    }

    [Fact]
    public void Salva_SeLaPreparazioneFallisce_NessunFile()
    {
        string percorso = Path.Combine(_db.Cartella, "rotto.csv");

        Assert.Throws<ArgumentException>(() => EsportazioneCsv.Salva(percorso, w =>
        {
            w.WriteLine("inizio");
            throw new ArgumentException("errore di prova");
        }));

        Assert.False(File.Exists(percorso));
    }
}
```

`tests/ErgoSpeed.Tests/EsportazioneExcelTest.cs`:

```csharp
using ClosedXML.Excel;
using ErgoSpeed.Data;
using ErgoSpeed.Reports;
using ErgoSpeed.Tests.Supporto;
using static ErgoSpeed.Tests.Supporto.DatiReportProva;

namespace ErgoSpeed.Tests;

public sealed class EsportazioneExcelTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();
    private readonly long _atleta;
    private readonly long _sessione;

    public EsportazioneExcelTest()
    {
        _atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        _sessione = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 12, 1, 18, 0, 0), 80, TipoSessione.Allenamento);
    }

    public void Dispose() => _db.Dispose();

    private long Squat => _db.Esercizio("Squat").Id;

    private static int Indice<T>(IReadOnlyList<Colonna<T>> colonne, string intestazione) =>
        colonne.Select((c, i) => (c, i)).Single(x => x.c.Intestazione == intestazione).i + 1;

    private string Esporta()
    {
        string percorso = Path.Combine(_db.Cartella, "prova.xlsx");
        var sessioni = LetturaReport.Sessioni(_db.Archivio, new FiltroSessioni(AtletaId: _atleta));
        EsportazioneExcel.Salva(sessioni, LetturaReport.Profili(_db.Archivio, sessioni), percorso);
        return percorso;
    }

    [Fact]
    public void FoglioRipetizioni_NumeriComeNumeriEMancantiVuoti()
    {
        Serie(_db.Archivio, _sessione, Squat, 60, (Rip(1, 0.95, 0.85), false, 0.1), (Rip(2, 0.9, 0.8, discesaMs: null), false, 0.15));

        using var cartella = new XLWorkbook(Esporta());

        var foglio = cartella.Worksheet("Ripetizioni");
        var colonne = ColonneReport.Ripetizioni;
        Assert.Equal("MPV (m/s)", foglio.Cell(1, Indice(colonne, "MPV (m/s)")).GetString());
        Assert.True(foglio.Cell(1, 1).Style.Font.Bold);
        var mpv = foglio.Cell(2, Indice(colonne, "MPV (m/s)"));
        Assert.Equal(XLDataType.Number, mpv.DataType);
        Assert.Equal(0.95, mpv.GetDouble(), 9);
        Assert.Equal(XLDataType.DateTime, foglio.Cell(2, 1).DataType);
        Assert.Equal(new DateTime(2026, 12, 1, 18, 0, 0), foglio.Cell(2, 1).GetDateTime());
        Assert.Equal(1.6, foglio.Cell(2, Indice(colonne, "Ecc./Conc.")).GetDouble(), 9);
        Assert.True(foglio.Cell(3, Indice(colonne, "Ecc. durata (s)")).IsEmpty());
        Assert.Equal(15, foglio.Cell(3, Indice(colonne, "Perdita (%)")).GetDouble(), 9);
        Assert.True(foglio.Cell(4, 1).IsEmpty());
    }

    [Fact]
    public void FoglioProfili_UnaRigaPerProfilo()
    {
        Serie(_db.Archivio, _sessione, Squat, 60, (Rip(1, 0.95, 0.85), false, 0.0));
        Profilo(_db.Archivio, _atleta, Squat, new DateTime(2026, 11, 1));

        using var cartella = new XLWorkbook(Esporta());

        var foglio = cartella.Worksheet("Profili");
        var colonne = ColonneReport.Profili;
        Assert.Equal("Mario Rossi", foglio.Cell(2, Indice(colonne, "Atleta")).GetString());
        Assert.Equal("Squat", foglio.Cell(2, Indice(colonne, "Esercizio")).GetString());
        Assert.Equal(200, foglio.Cell(2, Indice(colonne, "1RM (kg)")).GetDouble(), 6);
        Assert.Equal(1000, foglio.Cell(2, Indice(colonne, "Pmax (W)")).GetDouble(), 6);
        Assert.Equal(60, foglio.Cell(2, Indice(colonne, "Carico ottimale (kg)")).GetDouble(), 6);
        Assert.True(foglio.Cell(3, 1).IsEmpty());
    }

    [Fact]
    public void FileApertoDaUnAltroProgramma_IOException()
    {
        string percorso = Esporta();
        using var bloccato = new FileStream(percorso, FileMode.Open, FileAccess.Read, FileShare.None);

        var sessioni = LetturaReport.Sessioni(_db.Archivio, new FiltroSessioni(AtletaId: _atleta));
        Assert.ThrowsAny<IOException>(() => EsportazioneExcel.Salva(sessioni, [], percorso));
    }
}
```

- [ ] **Passo 2: eseguire i test e vederli fallire**

Eseguire: `dotnet test --filter "FullyQualifiedName~EsportazioneCsvTest|FullyQualifiedName~EsportazioneExcelTest"`
Atteso: la compilazione fallisce perché `ColonneReport`, `EsportazioneCsv` ed `EsportazioneExcel` non esistono.

- [ ] **Passo 3: scrivere il codice**

`src/ErgoSpeed.Reports/ColonneReport.cs`:

```csharp
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;

namespace ErgoSpeed.Reports;

/// <summary>Colonna di un'esportazione: il valore è double (NaN = cella vuota), string o DateTime.</summary>
public sealed record Colonna<T>(string Intestazione, Func<T, object> Valore);

/// <summary>Una ripetizione con la sua serie e la sua sessione.</summary>
public sealed record RigaEsportata(DatiSessione Sessione, SerieReport Serie, RipetizioneArchiviata Ripetizione)
{
    public Ripetizione Misure => Ripetizione.Misure;
}

/// <summary>Colonne comuni a CSV ed Excel (§14): concentriche, propulsive ed eccentriche.</summary>
public static class ColonneReport
{
    public static IReadOnlyList<Colonna<RigaEsportata>> Ripetizioni { get; } =
    [
        new("Data", r => r.Sessione.Sessione.DataOra),
        new("Atleta", r => r.Sessione.Sessione.NomeAtleta),
        new("Esercizio", r => r.Serie.Esercizio),
        new("Serie", r => (double)r.Serie.Serie.Ordine),
        new("Carico (kg)", r => r.Serie.Serie.CaricoKg),
        new("Rip.", r => (double)r.Misure.Numero),
        new("Esclusa", r => r.Ripetizione.Esclusa ? "sì" : "no"),
        new("MPV (m/s)", r => r.Misure.Propulsiva.MpvMs),
        new("V media (m/s)", r => r.Misure.Concentrica.VelocitaMediaMs),
        new("V picco (m/s)", r => r.Misure.Concentrica.VelocitaPiccoMs),
        new("Ampiezza (mm)", r => r.Misure.Concentrica.AmpiezzaMm),
        new("Durata (s)", r => r.Misure.Concentrica.DurataS),
        new("Propulsiva (s)", r => r.Misure.Propulsiva.DurataPropulsivaS),
        new("Forza media (N)", r => r.Misure.Propulsiva.ForzaMediaN),
        new("Potenza media (W)", r => r.Misure.Propulsiva.PotenzaMediaW),
        new("Potenza picco (W)", r => r.Misure.Propulsiva.PotenzaPiccoW),
        new("Perdita (%)", r => r.Ripetizione.Perdita is { } p ? Math.Max(0, p) * 100 : double.NaN),
        new("Ecc. durata (s)", r => r.Misure.Eccentrica?.DurataS ?? double.NaN),
        new("Ecc. V media (m/s)", r => r.Misure.Eccentrica?.VelocitaMediaMs ?? double.NaN),
        new("Ecc. V picco (m/s)", r => r.Misure.Eccentrica?.VelocitaPiccoMs ?? double.NaN),
        new("Ecc./Conc.", r => MisureEccentriche.RapportoTempi(r.Misure)),
    ];

    public static IReadOnlyList<Colonna<RigaProfiloReport>> Profili { get; } =
    [
        new("Atleta", r => r.Atleta),
        new("Esercizio", r => r.Esercizio),
        new("Data", r => r.Profilo.Data),
        new("Metrica", r => r.Profilo.CaricoVelocita.Metrica == MetricaPrincipale.Mpv ? "MPV" : "V media"),
        new("1RM (kg)", r => r.Profilo.CaricoVelocita.UnoRmKg),
        new("R² carico-velocità", r => r.Profilo.CaricoVelocita.R2),
        new("MVT (m/s)", r => r.Profilo.CaricoVelocita.MvtMs),
        new("Carico min (kg)", r => r.Profilo.CaricoVelocita.CaricoMinKg),
        new("Carico max (kg)", r => r.Profilo.CaricoVelocita.CaricoMaxKg),
        new("F0 (N)", r => r.Profilo.ForzaVelocita?.F0N ?? double.NaN),
        new("F0 (N/kg)", r => r.Profilo.ForzaVelocita?.F0NKg ?? double.NaN),
        new("V0 (m/s)", r => r.Profilo.ForzaVelocita?.V0Ms ?? double.NaN),
        new("Pmax (W)", r => r.Profilo.ForzaVelocita?.PmaxW ?? double.NaN),
        new("Pmax (W/kg)", r => r.Profilo.ForzaVelocita?.PmaxWKg ?? double.NaN),
        new("Sfv (N·s/m)", r => r.Profilo.ForzaVelocita?.Sfv ?? double.NaN),
        new("Carico ottimale (kg)", r => r.Profilo.ForzaVelocita?.CaricoOttimaleKg ?? double.NaN),
        new("R² forza-velocità", r => r.Profilo.ForzaVelocita?.R2 ?? double.NaN),
    ];

    public static IEnumerable<RigaEsportata> Righe(IEnumerable<DatiSessione> sessioni) =>
        from s in sessioni
        from serie in s.Serie
        from r in serie.Serie.Ripetizioni
        select new RigaEsportata(s, serie, r);
}
```

`src/ErgoSpeed.Reports/EsportazioneCsv.cs`:

```csharp
using System.Text;
using ErgoSpeed.Data;

namespace ErgoSpeed.Reports;

/// <summary>CSV in formato italiano (§14): separatore ';', virgola decimale, UTF-8 con BOM.</summary>
public static class EsportazioneCsv
{
    public static void Ripetizioni(IEnumerable<DatiSessione> sessioni, TextWriter w)
    {
        Riga(w, ColonneReport.Ripetizioni.Select(c => (object?)c.Intestazione));
        foreach (var riga in ColonneReport.Righe(sessioni)) Riga(w, ColonneReport.Ripetizioni.Select(c => (object?)c.Valore(riga)));
    }

    /// <summary>Campioni grezzi (tempo, posizione) di una serie; ArgumentException se la serie non li ha.</summary>
    public static void Campioni(SerieSalvata serie, TextWriter w)
    {
        if (serie.Campioni.Count == 0)
            throw new ArgumentException("questa serie non ha i campioni grezzi: è stata importata da un riepilogo del " +
                                        "vecchio programma.");
        w.WriteLine("Tempo (s);Posizione (mm)");
        foreach (var c in serie.Campioni) Riga(w, [c.TempoS, c.PosizioneMm]);
    }

    /// <summary>Prepara il testo in memoria e scrive il file solo alla fine: se scrivi fallisce, nessun file a metà.</summary>
    public static void Salva(string percorso, Action<TextWriter> scrivi)
    {
        var testo = new StringWriter(FormatoReport.Italiano);
        scrivi(testo);
        File.WriteAllText(percorso, testo.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    public static string Campo(object? valore) => valore switch
    {
        null => "",
        double d => double.IsFinite(d) ? d.ToString("0.######", FormatoReport.Italiano) : "",
        DateTime t => t.ToString("dd/MM/yyyy HH:mm", FormatoReport.Italiano),
        string s => s.IndexOfAny([';', '"', '\r', '\n']) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s,
        _ => Campo(Convert.ToString(valore, FormatoReport.Italiano)),
    };

    private static void Riga(TextWriter w, IEnumerable<object?> valori) => w.WriteLine(string.Join(';', valori.Select(Campo)));
}
```

`src/ErgoSpeed.Reports/EsportazioneExcel.cs`:

```csharp
using ClosedXML.Excel;

namespace ErgoSpeed.Reports;

/// <summary>Excel di una sessione o di un periodo (§14): fogli "Ripetizioni" e "Profili".</summary>
public static class EsportazioneExcel
{
    public static void Salva(IReadOnlyList<DatiSessione> sessioni, IReadOnlyList<RigaProfiloReport> profili, string percorso)
    {
        using var cartella = new XLWorkbook();
        Foglio(cartella, "Ripetizioni", ColonneReport.Ripetizioni, ColonneReport.Righe(sessioni));
        Foglio(cartella, "Profili", ColonneReport.Profili, profili);
        cartella.SaveAs(percorso);
    }

    private static void Foglio<T>(XLWorkbook cartella, string nome, IReadOnlyList<Colonna<T>> colonne, IEnumerable<T> righe)
    {
        var foglio = cartella.Worksheets.Add(nome);
        for (int c = 0; c < colonne.Count; c++) foglio.Cell(1, c + 1).Value = colonne[c].Intestazione;
        foglio.Row(1).Style.Font.Bold = true;
        int r = 2;
        foreach (var riga in righe)
        {
            for (int c = 0; c < colonne.Count; c++) Scrivi(foglio.Cell(r, c + 1), colonne[c].Valore(riga));
            r++;
        }
        foglio.SheetView.FreezeRows(1);
        foglio.Columns(1, colonne.Count).AdjustToContents();
    }

    private static void Scrivi(IXLCell cella, object valore)
    {
        switch (valore)
        {
            case double d when double.IsFinite(d):
                cella.Value = d;
                break;
            case DateTime t:
                cella.Value = t;
                cella.Style.DateFormat.Format = "dd/mm/yyyy hh:mm";
                break;
            case string s:
                cella.Value = s;
                break;
        }
    }
}
```

- [ ] **Passo 4: eseguire i test**

Eseguire: `dotnet test --filter "FullyQualifiedName~EsportazioneCsvTest|FullyQualifiedName~EsportazioneExcelTest"`
Atteso: tutti superati.

- [ ] **Passo 5: tutta la suite e commit**

Eseguire: `dotnet test`
Atteso: tutti superati.

```powershell
git add src/ErgoSpeed.Reports tests/ErgoSpeed.Tests
git commit -m "Report: CSV delle ripetizioni e dei campioni, Excel con ripetizioni e profili" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 3: grafici e PDF della sessione

**File:**
- Creare: `src/ErgoSpeed.Reports/GraficiReport.cs`, `StilePdf.cs`, `PdfSessione.cs`.
- Test: `tests/ErgoSpeed.Tests/GraficiReportTest.cs`, `PdfSessioneTest.cs`.

**Interfacce:**
- Usa: `SerieReport`, `DatiSessione`, `FormatoReport`, `Licenza` (Task 1); `CurvePotenza` (piano 6); `ProfiloCaricoVelocita`, `ProfiloForzaVelocita`; `MisureEccentriche.RapportoTempi`.
- Produce:
  - `static class GraficiReport` (PNG a sfondo chiaro):
    - `Ripetizioni(SerieReport, int larghezza = 1000, int altezza = 320)`;
    - `CaricoVelocita(ProfiloCaricoVelocita, int l = 480, int a = 360)`;
    - `ForzaVelocita(ProfiloForzaVelocita, …)`;
    - `CaricoPotenza(ProfiloForzaVelocita, …)`;
    - `PotenzaVelocita(ProfiloForzaVelocita, …)`;
    - `Andamento(string titolo, string asseY, IReadOnlyList<(DateTime Data, double Valore)>, int l = 900, int a = 300)`;
  - `internal static class StilePdf`:
    - `Titolo`, `Sottotitolo`;
    - `Pagina(PageDescriptor, PageSize)`, `PiePagina(PageDescriptor)`;
    - `Tabella(IContainer, IReadOnlyList<string>, IEnumerable<(IReadOnlyList<string> Valori, bool Attenuata)>)`;
    - `Glossario(IContainer, IReadOnlyList<(string Termine, string Spiegazione)>)`;
  - `static class PdfSessione`: `Crea(DatiSessione) : byte[]`, `Salva(DatiSessione, string percorso)`.
- **Regole:**
  - **grafico delle ripetizioni:** come nello Storico. Barra blu per la metrica della salita, arancione per la velocità media della discesa, grigie le escluse. Un valore NaN non disegna la barra.
  - **punto di Pmax nel grafico carico-potenza:** solo se il carico ottimale è finito e ≥ 0.
  - **PDF della sessione** (A4 orizzontale):
    1. intestazione (atleta, data e ora, tipo, massa corporea, esercizi, note, "importata");
    2. "In breve": una riga grande per esercizio con la migliore e il carico, poi la tabella delle serie (Serie, Esercizio, Carico, Rip. valide, Migliore, Perdita finale, Discesa media);
    3. per ogni serie il grafico e la tabella delle ripetizioni, con le escluse in grigio e "(esclusa)";
    4. "Cosa significano i numeri";
    5. piè di pagina "ErgoSpeed Next · pagina N di M".

- [ ] **Passo 1: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/GraficiReportTest.cs`:

```csharp
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Reports;
using static ErgoSpeed.Tests.Supporto.DatiReportProva;

namespace ErgoSpeed.Tests;

public class GraficiReportTest
{
    private static readonly byte[] FirmaPng = [0x89, 0x50, 0x4E, 0x47];

    private static SerieReport SerieProva(params RipetizioneArchiviata[] ripetizioni) =>
        new(new SerieSalvata(1, 1, 1, 60, 1, StatoSerie.Completa, "serie", 0.1, MetricaPrincipale.Mpv, [], ripetizioni),
            "Squat");

    private static ProfiloForzaVelocita Fv(double caricoOttimale = 60) =>
        new(2000, 2, 1000, -1000, 1, 80, caricoOttimale,
            [new PuntoForzaVelocita(60, 1000, 1), new PuntoForzaVelocita(100, 1200, 0.8), new PuntoForzaVelocita(140, 1400, 0.6)]);

    [Fact]
    public void Ripetizioni_ConEscluseESenzaDiscesa_Png()
    {
        var serie = SerieProva(new RipetizioneArchiviata(Rip(1, 1.0, 0.9), false, 0),
            new RipetizioneArchiviata(Rip(2, 0.9, 0.8, discesaMs: null), true, null));

        Assert.Equal(FirmaPng, GraficiReport.Ripetizioni(serie)[..4]);
    }

    [Fact]
    public void Ripetizioni_TuttiValoriMancantiOSerieVuota_Png()
    {
        Assert.Equal(FirmaPng, GraficiReport.Ripetizioni(SerieProva(new RipetizioneArchiviata(RipDaRiepilogo(1, double.NaN), false, null)))[..4]);
        Assert.Equal(FirmaPng, GraficiReport.Ripetizioni(SerieProva())[..4]);
    }

    [Fact]
    public void Profili_QuattroGrafici_Png()
    {
        var cv = CalcoloProfili.CaricoVelocita(
            new[] { 60.0, 100, 140 }.Select(c => new PuntoCaricoVelocita(c, 1.3 - 0.005 * c)), 0.3, MetricaPrincipale.Mpv);

        Assert.Equal(FirmaPng, GraficiReport.CaricoVelocita(cv)[..4]);
        Assert.Equal(FirmaPng, GraficiReport.ForzaVelocita(Fv())[..4]);
        Assert.Equal(FirmaPng, GraficiReport.CaricoPotenza(Fv())[..4]);
        Assert.Equal(FirmaPng, GraficiReport.PotenzaVelocita(Fv())[..4]);
    }

    [Fact]
    public void CaricoPotenza_CaricoOttimaleNegativo_PngSenzaErrori() =>
        Assert.Equal(FirmaPng, GraficiReport.CaricoPotenza(Fv(caricoOttimale: -18.3))[..4]);

    [Fact]
    public void Andamento_UnoONessunPunto_Png()
    {
        Assert.Equal(FirmaPng, GraficiReport.Andamento("1RM stimato", "kg", [(new DateTime(2026, 12, 1), 200)])[..4]);
        Assert.Equal(FirmaPng, GraficiReport.Andamento("1RM stimato", "kg", [])[..4]);
    }
}
```

`tests/ErgoSpeed.Tests/PdfSessioneTest.cs`:

```csharp
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Reports;
using ErgoSpeed.Tests.Supporto;
using static ErgoSpeed.Tests.Supporto.DatiReportProva;

namespace ErgoSpeed.Tests;

public sealed class PdfSessioneTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();
    private readonly long _sessione;

    public PdfSessioneTest()
    {
        long atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        _sessione = _db.Archivio.CreaSessione(atleta, new DateTime(2026, 12, 1, 18, 0, 0), 80, TipoSessione.Allenamento);
    }

    public void Dispose() => _db.Dispose();

    private static void AssertPdf(byte[] pdf) => Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));

    [Fact]
    public void SessioneConPiuSerieEscluseESenzaDiscesa_Pdf()
    {
        Serie(_db.Archivio, _sessione, _db.Esercizio("Squat").Id, 60, (Rip(1, 1.0, 0.9), false, 0.0),
            (Rip(2, 1.2, 1.0), true, null), (Rip(3, 0.85, 0.8), false, 0.15));
        Serie(_db.Archivio, _sessione, _db.Esercizio("Stacco da terra").Id, 100, (Rip(1, 0.7, 0.6, discesaMs: null), false, 0.0));
        _db.Archivio.AggiornaNoteSessione(_sessione, "Buona sessione; gambe stanche");

        AssertPdf(PdfSessione.Crea(LetturaReport.Sessione(_db.Archivio, _sessione)));
    }

    [Fact]
    public void SessioneImportataDaRiepilogo_SenzaMpvNeDiscesa_Pdf()
    {
        _db.Archivio.SalvaSerie(new SerieDaSalvare(_sessione, _db.Esercizio("Squat").Id, 60, StatoSerie.Completa, "importato",
            0.1, MetricaPrincipale.VelocitaMedia, [],
            [new RipetizioneArchiviata(RipDaRiepilogo(1, 0.8), false, null), new RipetizioneArchiviata(RipDaRiepilogo(2, 0.75), false, null)],
            OrigineSerie.ImportataRiepilogo));

        AssertPdf(PdfSessione.Crea(LetturaReport.Sessione(_db.Archivio, _sessione)));
    }

    [Fact]
    public void SessioneSenzaSerie_Pdf() => AssertPdf(PdfSessione.Crea(LetturaReport.Sessione(_db.Archivio, _sessione)));

    [Fact]
    public void MolteSerie_PiuPagine_Pdf()
    {
        for (int i = 0; i < 12; i++)
            Serie(_db.Archivio, _sessione, _db.Esercizio("Squat").Id, 40 + 5 * i,
                Enumerable.Range(1, 8).Select(n => (Rip(n, 1.0 - 0.02 * n, 0.9), false, (double?)(0.02 * n))).ToArray());

        AssertPdf(PdfSessione.Crea(LetturaReport.Sessione(_db.Archivio, _sessione)));
    }

    [Fact]
    public void Salva_ScriveIlFile()
    {
        string percorso = Path.Combine(_db.Cartella, "sessione.pdf");

        PdfSessione.Salva(LetturaReport.Sessione(_db.Archivio, _sessione), percorso);

        AssertPdf(File.ReadAllBytes(percorso));
    }
}
```

- [ ] **Passo 2: eseguire i test e vederli fallire**

Eseguire: `dotnet test --filter "FullyQualifiedName~GraficiReportTest|FullyQualifiedName~PdfSessioneTest"`
Atteso: la compilazione fallisce perché `GraficiReport` e `PdfSessione` non esistono.

- [ ] **Passo 3: scrivere il codice**

`src/ErgoSpeed.Reports/GraficiReport.cs`:

```csharp
using System.Globalization;
using ErgoSpeed.Analysis.Profili;
using ScottPlot;

namespace ErgoSpeed.Reports;

/// <summary>Grafici dei report come PNG a sfondo chiaro, adatti alla stampa; testi grandi perché l'immagine si rimpicciolisce.</summary>
public static class GraficiReport
{
    private static readonly Color Blu = Color.FromHex("#2D9CDB");
    private static readonly Color Arancione = Color.FromHex("#F2994A");
    private static readonly Color Grigio = Color.FromHex("#B0B4B9");
    private static readonly Color Rosso = Color.FromHex("#EB5757");

    /// <summary>Per ogni ripetizione: metrica della salita (blu) e velocità media della discesa (arancione); escluse grigie.</summary>
    public static byte[] Ripetizioni(SerieReport serie, int larghezza = 1000, int altezza = 320)
    {
        var plot = Nuovo("Salita (blu) e discesa (arancione) per ripetizione", "Ripetizione", "m/s");
        var elenco = serie.Serie.Ripetizioni;
        var barre = new List<Bar>();
        var tacche = new ScottPlot.TickGenerators.NumericManual();
        double massimo = 0;
        for (int i = 0; i < elenco.Count; i++)
        {
            var r = elenco[i];
            tacche.AddMajor(i + 1, r.Misure.Numero.ToString(CultureInfo.InvariantCulture));
            double salita = r.Misure.Valore(serie.Serie.Metrica);
            double discesa = r.Misure.Eccentrica?.VelocitaMediaMs ?? double.NaN;
            if (double.IsFinite(salita))
            {
                barre.Add(new Bar { Position = i + 1 - 0.2, Value = salita, Size = 0.38, FillColor = r.Esclusa ? Grigio : Blu });
                massimo = Math.Max(massimo, salita);
            }
            if (double.IsFinite(discesa))
            {
                barre.Add(new Bar { Position = i + 1 + 0.2, Value = discesa, Size = 0.38, FillColor = r.Esclusa ? Grigio : Arancione });
                massimo = Math.Max(massimo, discesa);
            }
        }
        if (barre.Count > 0) plot.Add.Bars(barre);
        plot.Axes.Bottom.TickGenerator = tacche;
        plot.Axes.SetLimits(0.4, elenco.Count + 0.6, 0, massimo * 1.15 + 0.05);
        return Png(plot, larghezza, altezza);
    }

    public static byte[] CaricoVelocita(ProfiloCaricoVelocita c, int larghezza = 480, int altezza = 360)
    {
        var plot = Nuovo("Carico-velocità", "Carico (kg)", "Velocità (m/s)");
        var retta = plot.Add.Line(0, c.A, c.UnoRmKg, c.VelocitaPrevista(c.UnoRmKg));
        retta.Color = Blu;
        retta.LineWidth = 2;
        Punti(plot, c.Punti.Select(p => p.CaricoKg), c.Punti.Select(p => p.VelocitaMs), Blu, 9);
        var mvt = plot.Add.HorizontalLine(c.MvtMs);
        mvt.Color = Rosso;
        mvt.LinePattern = LinePattern.Dashed;
        var unoRm = plot.Add.VerticalLine(c.UnoRmKg);
        unoRm.Color = Rosso;
        unoRm.LinePattern = LinePattern.Dashed;
        double massimoV = Math.Max(c.A, c.Punti.Select(p => p.VelocitaMs).DefaultIfEmpty(0).Max());
        plot.Axes.SetLimits(0, c.UnoRmKg * 1.1, 0, massimoV * 1.1);
        return Png(plot, larghezza, altezza);
    }

    public static byte[] ForzaVelocita(ProfiloForzaVelocita f, int larghezza = 480, int altezza = 360)
    {
        var plot = Nuovo("Forza-velocità", "Velocità (m/s)", "Forza (N)");
        var retta = plot.Add.Line(0, f.F0N, f.V0Ms, 0);
        retta.Color = Blu;
        retta.LineWidth = 2;
        Punti(plot, f.Punti.Select(p => p.VelocitaMs), f.Punti.Select(p => p.ForzaN), Blu, 9);
        plot.Axes.SetLimits(0, f.V0Ms * 1.05, 0, f.F0N * 1.1);
        return Png(plot, larghezza, altezza);
    }

    /// <summary>Curva carico-potenza (§11) con i punti misurati; Pmax in rosso solo se il carico ottimale è ≥ 0.</summary>
    public static byte[] CaricoPotenza(ProfiloForzaVelocita f, int larghezza = 480, int altezza = 360)
    {
        var plot = Nuovo("Carico-potenza", "Carico (kg)", "Potenza (W)");
        var curva = CurvePotenza.CaricoPotenza(f);
        var misurati = CurvePotenza.PuntiMisurati(f);
        if (curva.Count > 0)
        {
            Curva(plot, curva.Select(p => p.X), curva.Select(p => p.PotenzaW));
            Punti(plot, misurati.Select(m => m.CaricoKg), misurati.Select(m => m.PotenzaW), Blu, 9);
            if (double.IsFinite(f.CaricoOttimaleKg) && f.CaricoOttimaleKg >= 0)
                Punti(plot, [f.CaricoOttimaleKg], [f.PmaxW], Rosso, 13);
            plot.Axes.SetLimits(0, curva[^1].X * 1.05, 0, MassimoPotenza(f, misurati) * 1.15);
        }
        return Png(plot, larghezza, altezza);
    }

    public static byte[] PotenzaVelocita(ProfiloForzaVelocita f, int larghezza = 480, int altezza = 360)
    {
        var plot = Nuovo("Potenza-velocità", "Velocità (m/s)", "Potenza (W)");
        var curva = CurvePotenza.PotenzaVelocita(f);
        var misurati = CurvePotenza.PuntiMisurati(f);
        Curva(plot, curva.Select(p => p.X), curva.Select(p => p.PotenzaW));
        Punti(plot, misurati.Select(m => m.VelocitaMs), misurati.Select(m => m.PotenzaW), Blu, 9);
        Punti(plot, [f.V0Ms / 2], [f.PmaxW], Rosso, 13);
        plot.Axes.SetLimits(0, f.V0Ms * 1.05, 0, MassimoPotenza(f, misurati) * 1.15);
        return Png(plot, larghezza, altezza);
    }

    /// <summary>Valore nel tempo (date sull'asse orizzontale); i NaN si saltano.</summary>
    public static byte[] Andamento(string titolo, string asseY, IReadOnlyList<(DateTime Data, double Valore)> punti,
        int larghezza = 900, int altezza = 300)
    {
        var plot = Nuovo(titolo, "", asseY);
        var validi = punti.Where(p => double.IsFinite(p.Valore)).ToList();
        if (validi.Count > 0)
        {
            var linea = plot.Add.Scatter(validi.Select(p => p.Data.ToOADate()).ToArray(), validi.Select(p => p.Valore).ToArray());
            linea.Color = Blu;
            linea.LineWidth = 2;
            linea.MarkerSize = 9;
        }
        plot.Axes.DateTimeTicksBottom();
        return Png(plot, larghezza, altezza);
    }

    private static double MassimoPotenza(ProfiloForzaVelocita f, IReadOnlyList<PuntoPotenzaMisurato> misurati) =>
        Math.Max(f.PmaxW, misurati.Select(m => m.PotenzaW).DefaultIfEmpty(0).Max());

    private static Plot Nuovo(string titolo, string asseX, string asseY)
    {
        var plot = new Plot();
        plot.Title(titolo);
        plot.XLabel(asseX);
        plot.YLabel(asseY);
        plot.Axes.Title.Label.FontSize = 20;
        plot.Axes.Bottom.Label.FontSize = 17;
        plot.Axes.Left.Label.FontSize = 17;
        plot.Axes.Bottom.TickLabelStyle.FontSize = 15;
        plot.Axes.Left.TickLabelStyle.FontSize = 15;
        return plot;
    }

    private static void Curva(Plot plot, IEnumerable<double> x, IEnumerable<double> y)
    {
        var linea = plot.Add.Scatter(x.ToArray(), y.ToArray());
        linea.MarkerSize = 0;
        linea.LineWidth = 2;
        linea.Color = Blu;
    }

    private static void Punti(Plot plot, IEnumerable<double> x, IEnumerable<double> y, Color colore, float dimensione)
    {
        double[] xs = x.ToArray(), ys = y.ToArray();
        if (xs.Length == 0) return;
        var punti = plot.Add.Scatter(xs, ys);
        punti.LineWidth = 0;
        punti.MarkerSize = dimensione;
        punti.Color = colore;
    }

    private static byte[] Png(Plot plot, int larghezza, int altezza) => plot.GetImageBytes(larghezza, altezza, ImageFormat.Png);
}
```

`src/ErgoSpeed.Reports/StilePdf.cs`:

```csharp
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ErgoSpeed.Reports;

/// <summary>Stile comune dei PDF: pagina, titoli, tabelle, glossario, piè di pagina.</summary>
internal static class StilePdf
{
    public static readonly TextStyle Titolo = TextStyle.Default.FontSize(16).SemiBold();
    public static readonly TextStyle Sottotitolo = TextStyle.Default.FontSize(12).SemiBold();

    public static void Pagina(PageDescriptor pagina, PageSize formato)
    {
        pagina.Size(formato);
        pagina.Margin(1.3f, Unit.Centimetre);
        pagina.DefaultTextStyle(t => t.FontSize(9.5f));
    }

    public static void PiePagina(PageDescriptor pagina) =>
        pagina.Footer().AlignCenter().Text(t =>
        {
            t.DefaultTextStyle(s => s.FontSize(8).FontColor(Colors.Grey.Darken1));
            t.Span("ErgoSpeed Next · pagina ");
            t.CurrentPageNumber();
            t.Span(" di ");
            t.TotalPages();
        });

    /// <summary>Tabella con intestazione grigia; le righe attenuate (ripetizioni escluse) sono in grigio.</summary>
    public static void Tabella(IContainer contenitore, IReadOnlyList<string> intestazioni,
        IEnumerable<(IReadOnlyList<string> Valori, bool Attenuata)> righe) =>
        contenitore.Table(t =>
        {
            t.ColumnsDefinition(d =>
            {
                foreach (var _ in intestazioni) d.RelativeColumn();
            });
            t.Header(h =>
            {
                foreach (var testo in intestazioni) h.Cell().Element(CellaIntestazione).Text(testo).SemiBold();
            });
            foreach (var (valori, attenuata) in righe)
            {
                foreach (var valore in valori)
                {
                    var testo = t.Cell().Element(Cella).Text(valore);
                    if (attenuata) testo.FontColor(Colors.Grey.Medium);
                }
            }
        });

    public static void Glossario(IContainer contenitore, IReadOnlyList<(string Termine, string Spiegazione)> voci) =>
        contenitore.Background(Colors.Grey.Lighten4).Padding(8).Column(c =>
        {
            c.Spacing(3);
            c.Item().Text("Cosa significano i numeri").Style(Sottotitolo);
            foreach (var (termine, spiegazione) in voci)
            {
                c.Item().Text(t =>
                {
                    t.Span(termine + ": ").SemiBold();
                    t.Span(spiegazione);
                });
            }
        });

    private static IContainer Cella(IContainer c) =>
        c.BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(2).PaddingHorizontal(3);

    private static IContainer CellaIntestazione(IContainer c) =>
        c.Background(Colors.Grey.Lighten3).PaddingVertical(3).PaddingHorizontal(3);
}
```

`src/ErgoSpeed.Reports/PdfSessione.cs`:

```csharp
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using static ErgoSpeed.Reports.FormatoReport;

namespace ErgoSpeed.Reports;

/// <summary>PDF di una sessione (§14): riassunto per l'atleta, poi grafici e tabelle complete per l'allenatore.</summary>
public static class PdfSessione
{
    private static readonly IReadOnlyList<(string, string)> Termini =
    [
        ("MPV", "velocità media della parte di spinta della salita, in m/s: più è alta, più veloce è stato mosso il carico"),
        ("V media e V picco", "velocità media e massima di tutta la salita"),
        ("Perdita", "quanto la ripetizione è più lenta della migliore di riferimento; oltre la soglia conviene fermare la serie"),
        ("Ecc. (discesa)", "la fase eccentrica, cioè la discesa: durata, velocità media e massima. Ecc./Conc. è il tempo " +
                           "di discesa diviso il tempo di salita"),
        ("Potenza", "forza per velocità durante la spinta, in watt"),
        ("Ripetizioni escluse", "scritte in grigio: non contano né per la migliore né per la perdita"),
    ];

    private static readonly IReadOnlyList<string> ColonneRipetizioni =
    [
        "N°", "MPV (m/s)", "V media", "V picco", "Ampiezza (mm)", "Durata (s)", "Propulsiva (s)", "Potenza (W)",
        "Perdita", "Ecc. durata (s)", "Ecc. V media", "Ecc. V picco", "Ecc./Conc.",
    ];

    public static byte[] Crea(DatiSessione dati)
    {
        Licenza.Imposta();
        return Document.Create(documento => documento.Page(pagina =>
        {
            StilePdf.Pagina(pagina, PageSizes.A4.Landscape());
            pagina.Header().Element(c => Intestazione(c, dati.Sessione));
            pagina.Content().PaddingVertical(8).Column(colonna =>
            {
                colonna.Spacing(12);
                colonna.Item().Text("In breve").Style(StilePdf.Titolo);
                if (dati.Serie.Count == 0) colonna.Item().Text("Nessuna serie in questa sessione.");
                else colonna.Item().Element(c => Riassunto(c, dati));
                foreach (var serie in dati.Serie) colonna.Item().EnsureSpace(220).Element(c => Serie(c, serie));
                colonna.Item().EnsureSpace(130).Element(c => StilePdf.Glossario(c, Termini));
            });
            StilePdf.PiePagina(pagina);
        })).GeneratePdf();
    }

    public static void Salva(DatiSessione dati, string percorso) => File.WriteAllBytes(percorso, Crea(dati));

    private static void Intestazione(IContainer contenitore, RiepilogoSessione s) => contenitore.Column(c =>
    {
        c.Item().Text($"Sessione di {s.NomeAtleta}").FontSize(20).SemiBold();
        string tipo = s.Tipo == TipoSessione.Profilo ? "sessione di profilo" : "allenamento";
        c.Item().Text($"{DataOra(s.DataOra)} · {tipo} · massa corporea {Kg(s.MassaCorporeaKg)} · {s.Esercizi}").FontSize(11);
        if (!string.IsNullOrWhiteSpace(s.Note)) c.Item().Text($"Note: {s.Note}").Italic();
        if (s.Importata) c.Item().Text("Sessione importata dal vecchio ErgoSpeed.").FontColor(Colors.Grey.Darken1);
    });

    private static void Riassunto(IContainer contenitore, DatiSessione dati) => contenitore.Column(c =>
    {
        c.Spacing(6);
        foreach (var gruppo in dati.Serie.GroupBy(s => s.Esercizio))
        {
            var migliore = gruppo.Where(s => double.IsFinite(s.Migliore)).MaxBy(s => s.Migliore);
            c.Item().Text(t =>
            {
                t.DefaultTextStyle(x => x.FontSize(13));
                t.Span($"{gruppo.Key}: ").SemiBold();
                t.Span(migliore is null
                    ? "nessuna velocità registrata"
                    : $"migliore {Num(migliore.Migliore, "0.00")} m/s ({Metrica(migliore)}) a {Kg(migliore.Serie.CaricoKg)}");
            });
        }
        c.Item().Element(x => StilePdf.Tabella(x,
            ["Serie", "Esercizio", "Carico", "Rip. valide", "Migliore", "Perdita finale", "Discesa media"],
            dati.Serie.Select(s => ((IReadOnlyList<string>)
            [
                s.Serie.Ordine.ToString(Italiano), s.Esercizio, Kg(s.Serie.CaricoKg), s.RipetizioniValide.ToString(Italiano),
                double.IsFinite(s.Migliore) ? $"{Num(s.Migliore, "0.00")} m/s {Metrica(s)}" : "–",
                Percento(s.PerditaFinale), double.IsFinite(s.DiscesaMedia) ? $"{Num(s.DiscesaMedia, "0.00")} m/s" : "–",
            ], false))));
    });

    private static void Serie(IContainer contenitore, SerieReport s) => contenitore.Column(c =>
    {
        c.Spacing(4);
        string stato = s.Serie.Stato == StatoSerie.Interrotta ? " · interrotta" : "";
        c.Item().Text($"Serie {s.Serie.Ordine} · {s.Esercizio} · {Kg(s.Serie.CaricoKg)}{stato}").Style(StilePdf.Sottotitolo);
        if (s.Serie.Origine == OrigineSerie.ImportataRiepilogo)
            c.Item().Text("Misure del vecchio programma, importate da un riepilogo.").FontColor(Colors.Grey.Darken1);
        if (s.Serie.Ripetizioni.Count == 0)
        {
            c.Item().Text("Nessuna ripetizione.");
            return;
        }
        c.Item().Height(150).Image(GraficiReport.Ripetizioni(s)).FitArea();
        c.Item().Element(x => StilePdf.Tabella(x, ColonneRipetizioni, s.Serie.Ripetizioni.Select(r => (Valori(r), r.Esclusa))));
    });

    private static IReadOnlyList<string> Valori(RipetizioneArchiviata r)
    {
        var m = r.Misure;
        var e = m.Eccentrica;
        return
        [
            m.Numero.ToString(Italiano) + (r.Esclusa ? " (esclusa)" : ""),
            Num(m.Propulsiva.MpvMs, "0.00"), Num(m.Concentrica.VelocitaMediaMs, "0.00"), Num(m.Concentrica.VelocitaPiccoMs, "0.00"),
            Num(m.Concentrica.AmpiezzaMm, "0"), Num(m.Concentrica.DurataS, "0.00"), Num(m.Propulsiva.DurataPropulsivaS, "0.00"),
            Num(m.Propulsiva.PotenzaMediaW, "0"),
            r.Esclusa ? "–" : Percento(r.Perdita is { } p ? Math.Max(0, p) : double.NaN),
            Num(e?.DurataS ?? double.NaN, "0.00"), Num(e?.VelocitaMediaMs ?? double.NaN, "0.00"),
            Num(e?.VelocitaPiccoMs ?? double.NaN, "0.00"), Num(MisureEccentriche.RapportoTempi(m), "0.0"),
        ];
    }

    private static string Metrica(SerieReport s) => s.Serie.Metrica == MetricaPrincipale.Mpv ? "MPV" : "V media";

    private static string Percento(double frazione) => double.IsFinite(frazione) ? $"{Num(frazione * 100, "0")}%" : "–";
}
```

- [ ] **Passo 4: eseguire i test**

Eseguire: `dotnet test --filter "FullyQualifiedName~GraficiReportTest|FullyQualifiedName~PdfSessioneTest"`
Atteso: tutti superati.

Se una proprietà di ScottPlot o di QuestPDF scritta qui ha un nome diverso nella versione installata, si usa il nome corretto della stessa versione e si annota la decisione nel registro. Il comportamento resta quello descritto nelle Regole.

- [ ] **Passo 5: guardare un PDF vero**

Si salva un PDF di prova in una cartella temporanea (non nel repository) e lo si apre, per controllare a occhio queste cose:
- grafico leggibile;
- tabella che non esce dal foglio;
- "–" per i valori mancanti;
- escluse in grigio;
- glossario in fondo;
- numeri di pagina.

Ad esempio con un test temporaneo che chiama `PdfSessione.Salva` su `%TEMP%\prova-sessione.pdf`, da togliere prima del commit.

- [ ] **Passo 6: tutta la suite e commit**

Eseguire: `dotnet test`
Atteso: tutti superati.

```powershell
git add src/ErgoSpeed.Reports tests/ErgoSpeed.Tests
git commit -m "Report: grafici PNG e PDF della sessione con riassunto, serie e glossario" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 4: PDF dei profili dell'atleta

**File:**
- Creare: `src/ErgoSpeed.Reports/PdfAtleta.cs`.
- Test: `tests/ErgoSpeed.Tests/PdfAtletaTest.cs`.

**Interfacce:**
- Usa: `DatiAtleta`, `ProfiliEsercizio`, `FormatoReport`, `Licenza` (Task 1); `GraficiReport`, `StilePdf` (Task 3).
- Produce: `static class PdfAtleta` con `Crea(DatiAtleta, double r2Minimo) : byte[]` e `Salva(DatiAtleta, double r2Minimo, string percorso)`.
- **Regole** (A4 verticale, una pagina nuova per ogni esercizio dopo il primo):
  1. **Intestazione:** "Profilo di {nome}", poi squadra, massa corporea (se registrata) e data del report.
  2. **Senza profili:** "Nessun profilo salvato. Un profilo si crea dalla schermata Profili, da una sessione con almeno 3 carichi."
  3. **Per esercizio:**
     - **titolo:** nome, data del profilo, intervallo dei carichi, metrica;
     - **riquadri dei numeri chiave:** 1RM stimato; con il forza-velocità anche Pmax, F0, V0 e carico ottimale ("–" se negativo);
     - **avvisi:** R² carico-velocità sotto il minimo; R² forza-velocità sotto il minimo; forza-velocità assente;
     - **grafici:** carico-velocità e, se c'è, forza-velocità; sotto, carico-potenza e potenza-velocità;
     - **tabella delle zone:** % 1RM, carico, velocità;
     - **andamento nel tempo:** con almeno due profili, il grafico dell'1RM e la tabella (Data, 1RM, F0 N/kg, V0, Pmax W/kg); con uno solo, una frase che lo spiega;
     - **nota sulla quota di massa corporea:** se la quota è > 0, "Nella forza è compreso il N% della massa corporea dell'atleta (X kg nel profilo), oltre al carico."; altrimenti "La forza considera solo il carico sollevato: per questo esercizio la massa corporea non conta (quota 0%)."
  4. **Glossario finale:** 1RM stimato, MVT, R², F0 e V0, Pmax e carico ottimale, zone.

- [ ] **Passo 1: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/PdfAtletaTest.cs`:

```csharp
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Reports;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class PdfAtletaTest : IDisposable
{
    private static readonly Atleta Mario = new(1, "Mario", "Rossi", "Juniores", null, null);
    private static readonly Esercizio Squat = new(1, "Squat", true, true, 1.0, 0.30, 100, null);
    private static readonly Esercizio Panca = new(2, "Panca piana", true, true, 0.0, 0.17, 100, null);

    private readonly DatabaseTemporaneo _db = new();

    public void Dispose() => _db.Dispose();

    private static void AssertPdf(byte[] pdf) => Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));

    private static ProfiloSalvato Profilo(long id, DateTime data, double spostamento = 0, double caricoOttimale = 60,
        bool conForzaVelocita = true)
    {
        var cv = CalcoloProfili.CaricoVelocita(
            new[] { 60.0, 100, 140 }.Select(c => new PuntoCaricoVelocita(c, 1.3 + spostamento - 0.005 * c)), 0.3,
            MetricaPrincipale.Mpv);
        var fv = new ProfiloForzaVelocita(2000, 2, 1000, -1000, 0.85, 80, caricoOttimale,
            [new PuntoForzaVelocita(60, 1000, 1), new PuntoForzaVelocita(100, 1200, 0.8), new PuntoForzaVelocita(140, 1400, 0.6)]);
        return new ProfiloSalvato(id, 1, 1, data, null, cv, conForzaVelocita ? fv : null);
    }

    [Fact]
    public void DueEserciziConStoria_Pdf()
    {
        var dati = new DatiAtleta(Mario, 81.5,
        [
            new ProfiliEsercizio(Panca, [Profilo(3, new DateTime(2026, 12, 3))]),
            new ProfiliEsercizio(Squat, [Profilo(1, new DateTime(2026, 11, 1)), Profilo(2, new DateTime(2026, 12, 5), 0.1)]),
        ], new DateTime(2026, 12, 9));

        AssertPdf(PdfAtleta.Crea(dati, r2Minimo: 0.9));
    }

    [Fact]
    public void ProfiloSenzaForzaVelocitaECaricoOttimaleNegativo_Pdf()
    {
        var dati = new DatiAtleta(Mario, null,
        [
            new ProfiliEsercizio(Panca, [Profilo(3, new DateTime(2026, 12, 3), conForzaVelocita: false)]),
            new ProfiliEsercizio(Squat, [Profilo(1, new DateTime(2026, 12, 1), caricoOttimale: -18.3)]),
        ], new DateTime(2026, 12, 9));

        AssertPdf(PdfAtleta.Crea(dati, r2Minimo: 0.9));
    }

    [Fact]
    public void AtletaSenzaProfili_Pdf() =>
        AssertPdf(PdfAtleta.Crea(new DatiAtleta(Mario, 80, [], new DateTime(2026, 12, 9)), r2Minimo: 0.9));

    [Fact]
    public void DallArchivio_SalvaScriveIlFile()
    {
        long atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        DatiReportProva.Profilo(_db.Archivio, atleta, _db.Esercizio("Squat").Id, new DateTime(2026, 12, 1));
        string percorso = Path.Combine(_db.Cartella, "atleta.pdf");

        PdfAtleta.Salva(LetturaReport.Atleta(_db.Archivio, atleta, DateTime.Now), 0.9, percorso);

        AssertPdf(File.ReadAllBytes(percorso));
    }
}
```

- [ ] **Passo 2: eseguire i test e vederli fallire**

Eseguire: `dotnet test --filter "FullyQualifiedName~PdfAtletaTest"`
Atteso: la compilazione fallisce perché `PdfAtleta` non esiste.

- [ ] **Passo 3: scrivere il codice**

`src/ErgoSpeed.Reports/PdfAtleta.cs`:

```csharp
using ErgoSpeed.Analysis.Ripetizioni;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using static ErgoSpeed.Reports.FormatoReport;

namespace ErgoSpeed.Reports;

/// <summary>PDF dei profili dell'atleta (§14): numeri chiave e grafici per esercizio, andamento nel tempo, glossario.</summary>
public static class PdfAtleta
{
    private static readonly IReadOnlyList<(string, string)> Termini =
    [
        ("1RM stimato", "il carico massimo sollevabile una volta, calcolato dalla velocità ai carichi provati senza doverlo provare"),
        ("MVT", "la velocità a cui di solito arriva l'ultima ripetizione possibile; serve a stimare l'1RM"),
        ("R²", "quanto i punti stanno sulla retta, da 0 a 1; sotto 0,90 il profilo è poco affidabile"),
        ("F0 e V0", "la forza massima teorica a velocità zero e la velocità massima teorica senza carico"),
        ("Pmax e carico ottimale", "la potenza più alta che l'atleta può esprimere e il carico a cui la raggiunge"),
        ("Zone", "la velocità attesa a ogni percentuale dell'1RM: aiutano a scegliere il carico guardando la velocità"),
    ];

    public static byte[] Crea(DatiAtleta dati, double r2Minimo)
    {
        Licenza.Imposta();
        return Document.Create(documento => documento.Page(pagina =>
        {
            StilePdf.Pagina(pagina, PageSizes.A4);
            pagina.Header().Element(c => Intestazione(c, dati));
            pagina.Content().PaddingVertical(8).Column(colonna =>
            {
                colonna.Spacing(10);
                if (dati.Esercizi.Count == 0)
                    colonna.Item().Text("Nessun profilo salvato. Un profilo si crea dalla schermata Profili, da una sessione " +
                                        "con almeno 3 carichi.").FontSize(12);
                for (int i = 0; i < dati.Esercizi.Count; i++)
                {
                    if (i > 0) colonna.Item().PageBreak();
                    var gruppo = dati.Esercizi[i];
                    colonna.Item().Element(c => Esercizio(c, gruppo, r2Minimo));
                }
                colonna.Item().EnsureSpace(130).Element(c => StilePdf.Glossario(c, Termini));
            });
            StilePdf.PiePagina(pagina);
        })).GeneratePdf();
    }

    public static void Salva(DatiAtleta dati, double r2Minimo, string percorso) =>
        File.WriteAllBytes(percorso, Crea(dati, r2Minimo));

    private static void Intestazione(IContainer contenitore, DatiAtleta d) => contenitore.Column(c =>
    {
        c.Item().Text($"Profilo di {d.Atleta.NomeCompleto}").FontSize(20).SemiBold();
        var parti = new List<string>();
        if (!string.IsNullOrWhiteSpace(d.Atleta.Squadra)) parti.Add(d.Atleta.Squadra);
        if (d.MassaCorporeaKg is { } massa) parti.Add($"massa corporea {Kg(massa)}");
        parti.Add($"report del {Data(d.Generato)}");
        c.Item().Text(string.Join(" · ", parti)).FontSize(11);
    });

    private static void Esercizio(IContainer contenitore, ProfiliEsercizio g, double r2Minimo) => contenitore.Column(c =>
    {
        var p = g.Ultimo;
        var cv = p.CaricoVelocita;
        var fv = p.ForzaVelocita;
        c.Spacing(8);
        c.Item().Text(g.Esercizio.Nome).Style(StilePdf.Titolo);
        string metrica = cv.Metrica == MetricaPrincipale.Mpv ? "MPV" : "velocità media";
        c.Item().Text($"Profilo del {Data(p.Data)} · carichi {Num(cv.CaricoMinKg, "0.#")}–{Num(cv.CaricoMaxKg, "0.#")} kg · {metrica}")
            .FontColor(Colors.Grey.Darken1);

        c.Item().Row(r =>
        {
            r.Spacing(6);
            Chiave(r, "1RM stimato", Kg(cv.UnoRmKg));
            if (fv is null) return;
            Chiave(r, "Potenza massima", $"{Num(fv.PmaxW, "0")} W");
            Chiave(r, "Forza massima (F0)", $"{Num(fv.F0N, "0")} N");
            Chiave(r, "Velocità massima (V0)", $"{Num(fv.V0Ms, "0.00")} m/s");
            Chiave(r, "Carico ottimale", fv.CaricoOttimaleKg >= 0 ? Kg(fv.CaricoOttimaleKg) : "–");
        });

        if (cv.R2 < r2Minimo)
            c.Item().Text($"Attenzione: R² carico-velocità {Num(cv.R2, "0.000")}, sotto {Num(r2Minimo, "0.00")}: profilo poco affidabile.")
                .FontColor(Colors.Orange.Darken2);
        if (fv is null)
            c.Item().Text("Profilo forza-velocità non disponibile per questa sessione.").FontColor(Colors.Grey.Darken1);
        else if (fv.R2 < r2Minimo)
            c.Item().Text($"Attenzione: R² forza-velocità {Num(fv.R2, "0.000")}, sotto {Num(r2Minimo, "0.00")}: indicatori poco affidabili.")
                .FontColor(Colors.Orange.Darken2);

        c.Item().Row(r =>
        {
            r.Spacing(8);
            r.RelativeItem().Image(GraficiReport.CaricoVelocita(cv));
            if (fv is not null) r.RelativeItem().Image(GraficiReport.ForzaVelocita(fv));
            else r.RelativeItem();
        });
        if (fv is not null)
        {
            c.Item().Row(r =>
            {
                r.Spacing(8);
                r.RelativeItem().Image(GraficiReport.CaricoPotenza(fv));
                r.RelativeItem().Image(GraficiReport.PotenzaVelocita(fv));
            });
        }

        c.Item().Text("Zone di carico").Style(StilePdf.Sottotitolo);
        c.Item().Element(x => StilePdf.Tabella(x, ["% 1RM", "Carico", "Velocità attesa"],
            cv.TabellaZone().Select(z => ((IReadOnlyList<string>)
                [$"{z.Percentuale}%", Kg(z.CaricoKg), $"{Num(z.VelocitaMs, "0.00")} m/s"], false))));

        c.Item().Text("Andamento nel tempo").Style(StilePdf.Sottotitolo);
        if (g.Storia.Count >= 2)
        {
            c.Item().Image(GraficiReport.Andamento("1RM stimato", "kg",
                g.Storia.Select(x => (x.Data, x.CaricoVelocita.UnoRmKg)).ToList()));
            c.Item().Element(x => StilePdf.Tabella(x, ["Data", "1RM", "F0 (N/kg)", "V0 (m/s)", "Pmax (W/kg)"],
                g.Storia.Select(x => ((IReadOnlyList<string>)
                [
                    Data(x.Data), Kg(x.CaricoVelocita.UnoRmKg), Num(x.ForzaVelocita?.F0NKg ?? double.NaN, "0.0"),
                    Num(x.ForzaVelocita?.V0Ms ?? double.NaN, "0.00"), Num(x.ForzaVelocita?.PmaxWKg ?? double.NaN, "0.0"),
                ], false))));
        }
        else
        {
            c.Item().Text("Un solo profilo per questo esercizio: l'andamento nel tempo comparirà dal secondo.")
                .FontColor(Colors.Grey.Darken1);
        }

        string nota = g.Esercizio.QuotaMassaCorporea > 0
            ? $"Nella forza è compreso il {Num(g.Esercizio.QuotaMassaCorporea * 100, "0")}% della massa corporea dell'atleta" +
              (fv is not null ? $" ({Kg(fv.MassaCorporeaKg)} nel profilo)" : "") + ", oltre al carico."
            : "La forza considera solo il carico sollevato: per questo esercizio la massa corporea non conta (quota 0%).";
        c.Item().Text(nota).FontSize(8.5f).FontColor(Colors.Grey.Darken1);
    });

    private static void Chiave(RowDescriptor riga, string etichetta, string valore) =>
        riga.RelativeItem().Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(6).Column(c =>
        {
            c.Item().Text(etichetta).FontSize(8.5f).FontColor(Colors.Grey.Darken1);
            c.Item().Text(valore).FontSize(15).SemiBold();
        });
}
```

- [ ] **Passo 4: eseguire i test**

Eseguire: `dotnet test --filter "FullyQualifiedName~PdfAtletaTest"`
Atteso: tutti superati.

- [ ] **Passo 5: guardare un PDF vero** come nel Task 3, salvando `%TEMP%\prova-atleta.pdf` dal test `DueEserciziConStoria`. Si controlla che:
  - i quattro grafici siano leggibili;
  - i riquadri dei numeri chiave stiano su una riga;
  - ogni esercizio parta su una pagina nuova;
  - il glossario sia in fondo.

  Il codice temporaneo si toglie prima del commit.

- [ ] **Passo 6: tutta la suite e commit**

Eseguire: `dotnet test`
Atteso: tutti superati.

```powershell
git add src/ErgoSpeed.Reports tests/ErgoSpeed.Tests
git commit -m "Report: PDF dei profili dell'atleta con grafici, zone, andamento e glossario" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 5: pulsanti nell'App

**File:**
- Creare: `src/ErgoSpeed.App/Esportazione.cs`.
- Modificare:
  - `src/ErgoSpeed.App/ErgoSpeed.App.csproj`;
  - `src/ErgoSpeed.App/ViewModels/StoricoViewModel.cs`, `src/ErgoSpeed.App/Views/StoricoView.xaml`;
  - `src/ErgoSpeed.App/ViewModels/AtletiViewModel.cs`, `src/ErgoSpeed.App/Views/AtletiView.xaml`.

**Interfacce:**
- Usa: tutto `ErgoSpeed.Reports` (Task 1–4); `Servizi.Archivio`; `Archivio.LeggiPreferenze().R2Minimo`.
- Produce:
  - `static class Esportazione` con `FiltroPdf`, `FiltroExcel`, `FiltroCsv` e
    `Salva(string titolo, string filtro, string nomeProposto, Action<string> salva, bool apri) : (string Testo, bool Errore)?`.
    Restituisce `null` se l'utente annulla la finestra;
  - `RigaSerie.Dati : RiepilogoSerie`;
  - comandi dello Storico: `ReportPdfCommand`, `ExcelSessioneCommand`, `CsvRipetizioniCommand`, `CsvCampioniCommand`, `ExcelPeriodoCommand`;
  - comando degli Atleti: `ReportPdfAtletaCommand`.
- **Regole:**
  - **cartella proposta:** Documenti;
  - **dopo il salvataggio:** messaggio "Salvato: percorso"; il PDF si apre da solo e, se Windows non ha un programma per aprirlo, resta solo il messaggio;
  - **errori attesi:** `IOException`, `UnauthorizedAccessException`, `SqliteException`, `ArgumentException`, `KeyNotFoundException`. Danno un messaggio rosso "File non salvato: …"; per `IOException` si aggiunge "Se il file è aperto in un altro programma, chiudilo e riprova.";
  - **"CSV campioni della serie":**
    - senza una serie scelta, il messaggio "Scegli prima una serie nella tabella.";
    - con una serie importata da un riepilogo, la spiegazione che non ha campioni, senza aprire la finestra di salvataggio;
  - **"Excel del periodo":** con zero sessioni nei filtri, il messaggio "Nessuna sessione da esportare con i filtri attuali." e nessuna finestra.
- **Fine riga:** i file di App sono CRLF. Modificarli con Edit o con lo script `sost.py`, mai con `sed -i`.

- [ ] **Passo 1: riferimento al progetto**

In `src/ErgoSpeed.App/ErgoSpeed.App.csproj`, nel gruppo dei `ProjectReference`:

```xml
    <ProjectReference Include="..\ErgoSpeed.Reports\ErgoSpeed.Reports.csproj" />
```

- [ ] **Passo 2: `Esportazione`**

`src/ErgoSpeed.App/Esportazione.cs`:

```csharp
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace ErgoSpeed.App;

/// <summary>Finestra "Salva con nome", salvataggio con messaggio di esito e apertura del PDF.</summary>
public static class Esportazione
{
    public const string FiltroPdf = "PDF (*.pdf)|*.pdf";
    public const string FiltroExcel = "Excel (*.xlsx)|*.xlsx";
    public const string FiltroCsv = "CSV (*.csv)|*.csv";

    /// <summary>Chiede dove salvare e salva; null se l'utente annulla, altrimenti il messaggio da mostrare.</summary>
    public static (string Testo, bool Errore)? Salva(string titolo, string filtro, string nomeProposto, Action<string> salva,
        bool apri)
    {
        var dialogo = new SaveFileDialog
        {
            Title = titolo,
            Filter = filtro,
            FileName = nomeProposto,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            AddExtension = true,
            OverwritePrompt = true,
        };
        if (dialogo.ShowDialog() != true) return null;
        string percorso = dialogo.FileName;
        try
        {
            salva(percorso);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SqliteException or ArgumentException
                                      or KeyNotFoundException)
        {
            string consiglio = e is IOException ? " Se il file è aperto in un altro programma, chiudilo e riprova." : "";
            return ($"File non salvato: {e.Message}{consiglio}", true);
        }
        if (apri) Apri(percorso);
        return ($"Salvato: {percorso}", false);
    }

    private static void Apri(string percorso)
    {
        try
        {
            Process.Start(new ProcessStartInfo(percorso) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            // nessun programma associato ai PDF: il file è comunque salvato e il messaggio lo dice
        }
    }
}
```

- [ ] **Passo 3: Storico**

In `StoricoViewModel.cs`:
- aggiungere `using ErgoSpeed.Reports;`;
- in `RigaSerie`, dopo `public long Id => s.Id;`, aggiungere:

```csharp
    public RiepilogoSerie Dati => s;
```

Nella classe `StoricoViewModel`, prima di `private void CaricaSessioni()`, aggiungere:

```csharp
    [RelayCommand]
    private void ReportPdf()
    {
        if (SessioneSelezionata is not { } s) return;
        Mostra(Esportazione.Salva("Report PDF della sessione", Esportazione.FiltroPdf, NomeFile.Sessione(s.Dati, ".pdf"),
            percorso => PdfSessione.Salva(LetturaReport.Sessione(_servizi.Archivio, s.Id), percorso), apri: true));
    }

    [RelayCommand]
    private void ExcelSessione()
    {
        if (SessioneSelezionata is not { } s) return;
        Mostra(Esportazione.Salva("Excel della sessione", Esportazione.FiltroExcel, NomeFile.Sessione(s.Dati, ".xlsx"),
            percorso =>
            {
                DatiSessione[] dati = [LetturaReport.Sessione(_servizi.Archivio, s.Id)];
                EsportazioneExcel.Salva(dati, LetturaReport.Profili(_servizi.Archivio, dati), percorso);
            }, apri: false));
    }

    [RelayCommand]
    private void CsvRipetizioni()
    {
        if (SessioneSelezionata is not { } s) return;
        Mostra(Esportazione.Salva("CSV delle ripetizioni", Esportazione.FiltroCsv, NomeFile.Sessione(s.Dati, " ripetizioni.csv"),
            percorso =>
            {
                var dati = LetturaReport.Sessione(_servizi.Archivio, s.Id);
                EsportazioneCsv.Salva(percorso, w => EsportazioneCsv.Ripetizioni([dati], w));
            }, apri: false));
    }

    [RelayCommand]
    private void CsvCampioni()
    {
        if (SessioneSelezionata is not { } s) return;
        if (SerieSelezionata is not { } serie)
        {
            Mostra("Scegli prima una serie nella tabella.", errore: true);
            return;
        }
        if (serie.Dati.Origine == OrigineSerie.ImportataRiepilogo)
        {
            Mostra("Questa serie non ha i campioni grezzi: è stata importata da un riepilogo del vecchio programma.", errore: true);
            return;
        }
        Mostra(Esportazione.Salva("CSV dei campioni della serie", Esportazione.FiltroCsv,
            NomeFile.Sessione(s.Dati, $" serie {serie.Ordine} campioni.csv"),
            percorso =>
            {
                var salvata = _servizi.Archivio.LeggiSerie(serie.Id);
                EsportazioneCsv.Salva(percorso, w => EsportazioneCsv.Campioni(salvata, w));
            }, apri: false));
    }

    [RelayCommand]
    private void ExcelPeriodo()
    {
        IReadOnlyList<DatiSessione> dati;
        try
        {
            dati = LetturaReport.Sessioni(_servizi.Archivio, new FiltroSessioni(AtletaFiltro?.Id, EsercizioFiltro?.Id, Da, A));
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
            return;
        }
        if (dati.Count == 0)
        {
            Mostra("Nessuna sessione da esportare con i filtri attuali.", errore: true);
            return;
        }
        string? atleta = AtletaFiltro is { Id: not null } voce ? voce.Nome : null;
        Mostra(Esportazione.Salva($"Excel di {dati.Count} sessioni", Esportazione.FiltroExcel,
            NomeFile.Periodo(atleta, Da, A, ".xlsx"),
            percorso => EsportazioneExcel.Salva(dati, LetturaReport.Profili(_servizi.Archivio, dati), percorso), apri: false));
    }

    private void Mostra((string Testo, bool Errore)? esito)
    {
        if (esito is { } e) Mostra(e.Testo, e.Errore);
    }
```

In `StoricoView.xaml`, nel `WrapPanel` dei filtri, subito dopo il pulsante "Azzera filtri":

```xml
            <Button Content="Excel del periodo" Command="{Binding ExcelPeriodoCommand}"
                    ToolTip="Tutte le sessioni che corrispondono ai filtri, in un solo file Excel" />
```

Subito dopo la chiusura `</DockPanel>` del blocco con note, "Salva note", "Confronta…" ed "Elimina sessione", prima del `DataGrid` delle serie:

```xml
                <WrapPanel DockPanel.Dock="Top" Margin="0,0,0,8">
                    <TextBlock Text="Esporta:" FontSize="16" VerticalAlignment="Center" Margin="0,0,8,0" />
                    <Button Content="Report PDF" Command="{Binding ReportPdfCommand}"
                            Background="{StaticResource Accento}" Foreground="{StaticResource TestoSuColore}" />
                    <Button Content="Excel" Command="{Binding ExcelSessioneCommand}" />
                    <Button Content="CSV ripetizioni" Command="{Binding CsvRipetizioniCommand}" />
                    <Button Content="CSV campioni della serie" Command="{Binding CsvCampioniCommand}"
                            ToolTip="Campioni grezzi (tempo, posizione) della serie scelta nella tabella" />
                </WrapPanel>
```

- [ ] **Passo 4: Atleti**

In `AtletiViewModel.cs` aggiungere `using ErgoSpeed.Reports;` e, prima di `private void Mostra(string testo, bool errore)`, il comando:

```csharp
    [RelayCommand]
    private void ReportPdfAtleta()
    {
        if (AtletaSelezionato is not { } atleta) return;
        var esito = Esportazione.Salva("Report PDF dei profili", Esportazione.FiltroPdf,
            NomeFile.Atleta(atleta, DateTime.Today, ".pdf"),
            percorso => PdfAtleta.Salva(LetturaReport.Atleta(_servizi.Archivio, atleta.Id, DateTime.Now),
                _servizi.Archivio.LeggiPreferenze().R2Minimo, percorso), apri: true);
        if (esito is { } e) Mostra(e.Testo, e.Errore);
    }
```

In `AtletiView.xaml`, nello `StackPanel` orizzontale con "Salva" ed "Elimina atleta", dopo "Elimina atleta":

```xml
                    <Button Content="Report PDF dei profili" Command="{Binding ReportPdfAtletaCommand}"
                            Visibility="{Binding AtletaEsistente, Converter={StaticResource Visibile}}" />
```

- [ ] **Passo 5: compilare, tutta la suite e prova automatica**

Eseguire: `dotnet build` e poi `dotnet test`
Atteso: 0 avvisi, 0 errori; tutti i test superati.

Se l'app dell'utente è aperta e blocca `bin`, si compila l'App in una cartella temporanea con `-o` e si annota la decisione nel registro.

Prova automatica con UI Automation (lo script `fumo.ps1` dei piani precedenti):
- nello Storico, sezione "Storico e report", devono comparire "Excel del periodo" e, dopo aver scelto una sessione, "Report PDF", "Excel", "CSV ripetizioni" e "CSV campioni della serie";
- nella scheda atleta deve comparire "Report PDF dei profili".

- [ ] **Passo 6: commit**

```powershell
git add src/ErgoSpeed.App
git diff --cached --stat
git commit -m "App: esportazione PDF, Excel e CSV dallo Storico e PDF dei profili dalla scheda atleta" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 6: collaudo con l'utente

**File:**
- Creare: `docs/collaudi/2026-12-collaudo-piano-7.md`.

- [ ] **Passo 1: aprire il programma** compilato nella cartella `bin` normale, chiedendo prima all'utente di chiudere un'eventuale copia aperta.

- [ ] **Passo 2: prove con l'utente**

1. **Storico, una sessione con più serie, "Report PDF":** il PDF si apre da solo. Si controlla che ci siano:
   - l'intestazione;
   - "In breve" con la migliore per esercizio;
   - per ogni serie il grafico blu e arancione e la tabella con le colonne Ecc.;
   - le escluse in grigio;
   - il glossario e i numeri di pagina.
2. **Stessa sessione, "Excel":** si apre in Excel.
   - Foglio "Ripetizioni": numeri allineati a destra (sono numeri), colonne Ecc. presenti, celle vuote dove manca la discesa.
   - Foglio "Profili": i profili dell'atleta.
3. **"CSV ripetizioni":** si apre in Excel con le colonne separate, la virgola decimale e le lettere accentate corrette.
4. **"CSV campioni della serie":**
   - su una serie acquisita: due colonne, tempo e posizione;
   - su una serie importata da riepilogo: messaggio, nessuna finestra.
5. **"Excel del periodo":**
   - con un atleta e un intervallo di date: tutte le sessioni del periodo;
   - con filtri senza risultati: messaggio, nessuna finestra.
6. **Atleti, scheda di un atleta con profili, "Report PDF dei profili":**
   - numeri chiave, quattro grafici, zone, andamento (se ci sono due profili), nota sulla massa corporea, glossario;
   - un atleta senza profili dà la frase esplicativa.
7. **File già aperto:** con l'Excel appena salvato ancora aperto, rifare "Excel" sullo stesso file. Deve comparire il messaggio rosso con il consiglio di chiuderlo, senza crash.

- [ ] **Passo 3: scrivere il verbale e fare il commit**

Il verbale `docs/collaudi/2026-12-collaudo-piano-7.md` riporta, come quelli dei piani precedenti:
- le prove con l'esito;
- i difetti trovati e corretti;
- le note.

```powershell
git add docs/collaudi/2026-12-collaudo-piano-7.md
git commit -m "Collaudo del piano 7" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```
