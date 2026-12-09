# Piano 8 — Metriche estese e Guida alle metriche — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Aggiungere accelerazioni, forze, potenze, lavoro, impulso, RFD, pausa, tempo sotto tensione, valori relativi al peso e stime dal profilo; tenerle in un solo elenco da cui nascono colonne dello Storico, Excel, CSV, PDF e la nuova schermata "Guida alle metriche".

**Architecture:** Il calcolo per fase (`MisureDinamiche`) sta in Analysis accanto alle misure esistenti ed entra nella `Ripetizione` come proprietà facoltative, così i costruttori di oggi non cambiano. Un catalogo (`CatalogoMetriche`) descrive ogni metrica con testo e funzione di lettura da un `ContestoMetrica` (ripetizione + massa corporea + perdita + stime). L'archivio salva le nuove misure in colonne della ripetizione (migrazione 5) e all'avvio le ricalcola dalle tracce grezze delle serie vecchie, ricostruendo le fasi da inizio e durata salvati.

**Tech Stack:** .NET 10, WPF + CommunityToolkit.Mvvm 8.4.2, ScottPlot 5.1.59, QuestPDF 2026.9.2, ClosedXML 0.105.1, Microsoft.Data.Sqlite, xUnit.

**Spec:** `docs/specifiche/2026-12-07-ergospeed-next-design.md` §8 "Metriche estese", §13 punto 6, §16.

## Global Constraints

- Mai scrivere, spostare o cancellare nulla in `C:\Users\matte\Desktop\Spinitalia\ergospeed_2023`.
- Branch `piano-8`, creato da `main` dopo il merge di `piano-7`.
- `TreatWarningsAsErrors`: 0 avvisi. File di Analysis, Data, Reports e test in LF; file dell'App (`.cs`, `.xaml`) in CRLF.
- Definizioni (spec §8): massa spostata `m = carico + quota × massa corporea`; spazio in mm e tempo in s dall'inizio della fase; potenza in discesa = potenza di frenata, positiva.
- Forza: `F = m · (a + g)` con `a` misurata **nel verso della salita** anche durante la discesa (vedi Ruling di pianificazione sotto).
- Media di accelerazione = velocità di picco ÷ tempo al picco; RFD = (forza massima − forza all'inizio della fase) ÷ tempo alla forza massima, solo salita.
- Pausa = inizio della salita − fine della discesa, solo se la discesa precede la salita; tempo sotto tensione = discesa + pausa + salita.
- Ripetizioni rimaste = (velocità − MVT) ÷ calo medio per ripetizione fino a quella; solo dalla terza ripetizione valida, mai sotto 0.
- % 1RM dalla retta dell'ultimo profilo dell'atleta per l'esercizio; manca senza profilo. Le stime non si salvano.
- Le metriche già salvate non cambiano; le serie importate da riepilogo restano senza le nuove ("–" nei PDF e nello Storico, cella vuota in CSV/Excel).
- Storico: sparisce la colonna "Metrica"; "Potenza" diventa "Potenza media di spinta"; gruppi di colonne nascondibili, scelta ricordata.
- La schermata dal vivo non cambia.
- Commit con `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

**Ruling di pianificazione (da confermare con l'utente):** la spec scrive `F = m · (a + g)` con `a` "nel verso della fase". In discesa questo darebbe una forza sbagliata (meno del peso mentre l'atleta frena). Si usa `a` nel verso della salita in entrambe le fasi: è la forza che l'atleta esercita sul bilanciere. Il Task 8 corregge la frase della spec.

## Review Focus

- Database di un utente con serie vecchie, importate da riepilogo e serie con campioni vuoti: l'avvio non deve fallire e le serie senza campioni restano con "–" (test in Task 4).
- Secondo avvio dopo il ricalcolo: nessun nuovo ricalcolo e valori invariati (test in Task 4).
- Ripetizione senza discesa (ultima di un esercizio che inizia con la salita): pausa "–", tempo sotto tensione = sola salita, metriche di discesa "–" (test in Task 2 e Task 3).
- Massa corporea 0 o mancante: le relative al peso sono "–", non infinito (test in Task 3).
- Serie con ripetizioni escluse: le ripetizioni rimaste contano solo le valide (test in Task 5).

---

### Task 1: Accelerazione, forza, potenza, lavoro, impulso e RFD per fase

**Files:**
- Create: `src/ErgoSpeed.Analysis/Ripetizioni/MisureDinamiche.cs`
- Modify: `src/ErgoSpeed.Analysis/Ripetizioni/AnalisiSerie.cs` (record `Ripetizione` + assegnazione)
- Test: `tests/ErgoSpeed.Tests/MisureDinamicheTest.cs`

**Interfaces:**
- Produces:
  - `public sealed record MisureDinamiche(double AccelerazioneMediaMs2, double AccelerazioneMaxMs2, double TempoAccelerazioneMaxS, double SpazioAccelerazioneMaxMm, double ForzaMediaN, double ForzaMaxN, double TempoForzaMaxS, double SpazioForzaMaxMm, double PotenzaMediaW, double PotenzaMaxW, double TempoPotenzaMaxS, double SpazioPotenzaMaxMm, double LavoroJ, double ImpulsoNs, double RfdNs)`
  - `MisureDinamiche.Nomi : IReadOnlyList<string>` (i 15 nomi dei campi in quest'ordine), `IReadOnlyList<double> InOrdine()`, `static MisureDinamiche DaOrdine(IReadOnlyList<double> v)`
  - `CalcoloDinamica.Misura(SegnaleFiltrato s, Fase f, ParametriRilevamento p, double massaSistemaKg) : MisureDinamiche`
  - `Ripetizione.DinamicaConcentrica` e `Ripetizione.DinamicaEccentrica` di tipo `MisureDinamiche?` (`init`), null quando non calcolate.

- [ ] **Step 1: Test che falliscono**

`Traiettoria.Squat(1)` (in `Supporto/SegnaliSintetici.cs`) scende di 600 mm in 0,8 s, si ferma 0,3 s, sale di 600 mm in 0,6 s, a mezzo coseno. Con massa 100 kg la fisica dà valori noti: in salita picco di velocità 0,6·π/1,2 = 1,571 m/s a metà (0,3 s, 300 mm); lavoro in salita e lavoro di frenata in discesa ≈ m·g·h = 588,6 J; impulso ≈ m·g·durata, perché la velocità è quasi nulla ai due estremi.

```csharp
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class MisureDinamicheTest
{
    private const double Massa = 100;
    private static readonly Ripetizione Rip =
        AnalisiSerie.Analizza(Traiettoria.Squat(1).Campioni(), new ParametriRilevamento(), Massa).Single();

    private static MisureDinamiche Salita => Rip.DinamicaConcentrica!;
    private static MisureDinamiche Discesa => Rip.DinamicaEccentrica!;

    private static void Vicino(double atteso, double valore, double tolleranzaRelativa) =>
        Assert.True(Math.Abs(valore - atteso) <= Math.Abs(atteso) * tolleranzaRelativa, $"atteso {atteso}, ottenuto {valore}");

    [Fact]
    public void Lavoro_ComePesoPerAltezza_InSalitaEInDiscesa()
    {
        Vicino(Massa * 9.81 * 0.6, Salita.LavoroJ, 0.04);
        Vicino(Massa * 9.81 * 0.6, Discesa.LavoroJ, 0.04);
    }

    [Fact]
    public void Impulso_ComePesoPerDurata()
    {
        Vicino(Massa * 9.81 * Rip.Concentrica.DurataS, Salita.ImpulsoNs, 0.04);
        Vicino(Massa * 9.81 * Rip.Eccentrica!.DurataS, Discesa.ImpulsoNs, 0.04);
    }

    [Fact]
    public void MediaDiAccelerazione_PiccoDiVelocitaDivisoTempoAlPicco()
    {
        Assert.Equal(Rip.Concentrica.VelocitaPiccoMs / Rip.Concentrica.TempoAlPiccoS, Salita.AccelerazioneMediaMs2, 9);
        Vicino(1.571 / 0.3, Salita.AccelerazioneMediaMs2, 0.08);
    }

    [Fact]
    public void ForzaEPotenza_MaxNonSottoLaMediaEDentroLaFase()
    {
        foreach (var (d, f) in new[] { (Salita, Rip.Concentrica), (Discesa, Rip.Eccentrica!) })
        {
            Assert.True(d.ForzaMaxN >= d.ForzaMediaN && d.PotenzaMaxW >= d.PotenzaMediaW);
            Assert.InRange(d.TempoForzaMaxS, 0, f.DurataS);
            Assert.InRange(d.TempoPotenzaMaxS, 0, f.DurataS);
            Assert.InRange(d.SpazioForzaMaxMm, 0, f.AmpiezzaMm + 1);
            Assert.InRange(d.SpazioAccelerazioneMaxMm, 0, f.AmpiezzaMm + 1);
        }
        Vicino(Massa * 9.81, Salita.ForzaMediaN, 0.05);
    }

    [Fact]
    public void Discesa_LaForzaMassimaEInFrenataNellaSecondaMeta()
    {
        Assert.True(Discesa.TempoForzaMaxS > Rip.Eccentrica!.DurataS / 2);
        Assert.True(Discesa.ForzaMaxN > Massa * 9.81);
    }

    [Fact]
    public void Rfd_PositivaInSalitaEAssenteInDiscesa()
    {
        Assert.True(double.IsNaN(Salita.RfdNs) || Salita.RfdNs >= 0);
        Assert.True(double.IsNaN(Discesa.RfdNs));
    }

    [Fact]
    public void Ordine_AndataERitorno()
    {
        Assert.Equal(15, MisureDinamiche.Nomi.Count);
        Assert.Equal(Salita, MisureDinamiche.DaOrdine(Salita.InOrdine()));
    }
}
```

- [ ] **Step 2: Eseguirli per vederli fallire**

Run: `dotnet test --filter MisureDinamicheTest`
Expected: errore di compilazione (`MisureDinamiche`, `DinamicaConcentrica` non esistono)

- [ ] **Step 3: Implementare**

`src/ErgoSpeed.Analysis/Ripetizioni/MisureDinamiche.cs`:

```csharp
using ErgoSpeed.Analysis.Segnale;

namespace ErgoSpeed.Analysis.Ripetizioni;

/// <summary>
/// Misure di una fase ricavate dall'accelerazione (§8, metriche estese). Tempi e spazi dall'inizio della fase.
/// In discesa forza e potenza sono quelle di frenata (positive quando l'atleta trattiene il carico).
/// </summary>
public sealed record MisureDinamiche(
    double AccelerazioneMediaMs2, double AccelerazioneMaxMs2, double TempoAccelerazioneMaxS, double SpazioAccelerazioneMaxMm,
    double ForzaMediaN, double ForzaMaxN, double TempoForzaMaxS, double SpazioForzaMaxMm,
    double PotenzaMediaW, double PotenzaMaxW, double TempoPotenzaMaxS, double SpazioPotenzaMaxMm,
    double LavoroJ, double ImpulsoNs, double RfdNs)
{
    public static IReadOnlyList<string> Nomi { get; } =
    [
        nameof(AccelerazioneMediaMs2), nameof(AccelerazioneMaxMs2), nameof(TempoAccelerazioneMaxS), nameof(SpazioAccelerazioneMaxMm),
        nameof(ForzaMediaN), nameof(ForzaMaxN), nameof(TempoForzaMaxS), nameof(SpazioForzaMaxMm),
        nameof(PotenzaMediaW), nameof(PotenzaMaxW), nameof(TempoPotenzaMaxS), nameof(SpazioPotenzaMaxMm),
        nameof(LavoroJ), nameof(ImpulsoNs), nameof(RfdNs),
    ];

    public IReadOnlyList<double> InOrdine() =>
    [
        AccelerazioneMediaMs2, AccelerazioneMaxMs2, TempoAccelerazioneMaxS, SpazioAccelerazioneMaxMm,
        ForzaMediaN, ForzaMaxN, TempoForzaMaxS, SpazioForzaMaxMm,
        PotenzaMediaW, PotenzaMaxW, TempoPotenzaMaxS, SpazioPotenzaMaxMm,
        LavoroJ, ImpulsoNs, RfdNs,
    ];

    public static MisureDinamiche DaOrdine(IReadOnlyList<double> v) =>
        new(v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7], v[8], v[9], v[10], v[11], v[12], v[13], v[14]);
}

public static class CalcoloDinamica
{
    /// <summary>
    /// v e a nel verso della fase; la forza usa l'accelerazione nel verso della salita (aSalita = a in salita, −a in
    /// discesa): F = m·(aSalita + g), P = F·v. Lavoro = Σ P·dt, impulso = Σ F·dt. RFD solo in salita.
    /// </summary>
    public static MisureDinamiche Misura(SegnaleFiltrato s, Fase f, ParametriRilevamento p, double massaSistemaKg)
    {
        double segno = (f.Verso == VersoFase.Concentrica) == p.ConcentricaVersoAlto ? 1 : -1;
        double versoSalita = f.Verso == VersoFase.Concentrica ? 1 : -1;
        double dt = 1 / s.Fs;
        int n = f.Fine - f.Inizio + 1;

        double piccoV = double.MinValue, aMax = double.MinValue, fMax = double.MinValue, pMax = double.MinValue;
        int iPiccoV = f.Inizio, iA = f.Inizio, iF = f.Inizio, iP = f.Inizio;
        double sommaF = 0, sommaP = 0;
        double forzaIniziale = double.NaN;
        for (int i = f.Inizio; i <= f.Fine; i++)
        {
            double v = s.VelocitaMs[i] * segno;
            double a = s.AccelerazioneMs2[i] * segno;
            double forza = massaSistemaKg * (a * versoSalita + CalcoloMisure.G);
            double potenza = forza * v;
            if (i == f.Inizio) forzaIniziale = forza;
            if (v > piccoV) { piccoV = v; iPiccoV = i; }
            if (a > aMax) { aMax = a; iA = i; }
            if (forza > fMax) { fMax = forza; iF = i; }
            if (potenza > pMax) { pMax = potenza; iP = i; }
            sommaF += forza;
            sommaP += potenza;
        }

        double Tempo(int i) => (i - f.Inizio) / s.Fs;
        double Spazio(int i) => Math.Abs(s.PosizioneM[i] - s.PosizioneM[f.Inizio]) * 1000;
        double tempoPicco = Tempo(iPiccoV);
        double rfd = f.Verso == VersoFase.Concentrica && Tempo(iF) > 0 ? (fMax - forzaIniziale) / Tempo(iF) : double.NaN;

        return new MisureDinamiche(
            tempoPicco > 0 ? piccoV / tempoPicco : double.NaN, aMax, Tempo(iA), Spazio(iA),
            sommaF / n, fMax, Tempo(iF), Spazio(iF),
            sommaP / n, pMax, Tempo(iP), Spazio(iP),
            sommaP * dt, sommaF * dt, rfd);
    }
}
```

In `AnalisiSerie.cs` aggiungere al record `Ripetizione`:

```csharp
/// <summary>Misure da accelerazione della salita; null nelle serie importate da riepilogo.</summary>
public MisureDinamiche? DinamicaConcentrica { get; init; }

/// <summary>Misure da accelerazione della discesa; null senza discesa o nelle serie importate.</summary>
public MisureDinamiche? DinamicaEccentrica { get; init; }
```

e nel ciclo di `Analizza` sostituire la `new Ripetizione(...)` con:

```csharp
ripetizioni.Add(new Ripetizione(
    ripetizioni.Count + 1,
    CalcoloMisure.MisuraFase(segnale, fasi[k], p),
    CalcoloMisure.MisuraPropulsiva(segnale, fasi[k], p, massaSistemaKg),
    eccentrica is null ? null : CalcoloMisure.MisuraFase(segnale, eccentrica, p))
{
    DinamicaConcentrica = CalcoloDinamica.Misura(segnale, fasi[k], p, massaSistemaKg),
    DinamicaEccentrica = eccentrica is null ? null : CalcoloDinamica.Misura(segnale, eccentrica, p, massaSistemaKg),
});
```

- [ ] **Step 4: Eseguire i test**

Run: `dotnet test --filter MisureDinamicheTest`
Expected: PASS (7 test). Se lavoro o impulso escono dal 4%, non allargare la tolleranza a caso: stampare i valori e capire se dipende dai confini della fase (velocità non nulla agli estremi) e registrare un Ruling.

- [ ] **Step 5: Suite completa e commit**

Run: `dotnet test`
Expected: tutti verdi (l'uguaglianza tra record `Ripetizione` nei test esistenti include le nuove proprietà: se un test confronta ripetizioni lette dall'archivio con quelle calcolate fallirà fino al Task 4; in quel caso registrare quali e lasciarle al Task 4 solo se l'archivio è la causa)

```bash
git add src/ErgoSpeed.Analysis tests
git commit -m "Accelerazione, forza, potenza, lavoro, impulso e RFD per fase"
```

---

### Task 2: Pausa, tempo sotto tensione e stime dal profilo

**Files:**
- Create: `src/ErgoSpeed.Analysis/Ripetizioni/MisureRipetizione.cs`
- Create: `src/ErgoSpeed.Analysis/Profili/StimeProfilo.cs`
- Test: `tests/ErgoSpeed.Tests/MisureRipetizioneTest.cs`, `tests/ErgoSpeed.Tests/StimeProfiloTest.cs`

**Interfaces:**
- Produces:
  - `MisureRipetizione.Pausa(Ripetizione r) : double` — NaN senza discesa o se la discesa non precede la salita.
  - `MisureRipetizione.TempoSottoTensione(Ripetizione r) : double` — salita + discesa (se c'è) + pausa (se finita).
  - `StimeProfilo.PercentualeUnoRm(ProfiloCaricoVelocita profilo, double velocitaMs) : double` — % (0–∞), NaN se non calcolabile.
  - `StimeProfilo.RipetizioniRimaste(IReadOnlyList<double> velocitaValide, int indice, double mvtMs) : double` — NaN prima della terza valida o con calo ≤ 0; mai sotto 0.

- [ ] **Step 1: Test che falliscono**

```csharp
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class MisureRipetizioneTest
{
    private static MisureFase Fase(VersoFase verso, double inizio, double durata) =>
        new(verso, inizio, 500, durata, 0.5, 1, durata / 2, 250);

    private static readonly MisurePropulsive Prop = new(0.4, 0.8, 0.6, 1000, 500, 900);

    [Fact]
    public void DiscesaPoiSalita_PausaETempoSottoTensione()
    {
        var r = new Ripetizione(1, Fase(VersoFase.Concentrica, 2.0, 0.6), Prop, Fase(VersoFase.Eccentrica, 0.9, 0.8));

        Assert.Equal(0.3, MisureRipetizione.Pausa(r), 9);
        Assert.Equal(1.7, MisureRipetizione.TempoSottoTensione(r), 9);
    }

    [Fact]
    public void SenzaDiscesaOSalitaPrima_PausaAssenteETempoSenzaPausa()
    {
        var senza = new Ripetizione(1, Fase(VersoFase.Concentrica, 2.0, 0.6), Prop, null);
        var salitaPrima = new Ripetizione(1, Fase(VersoFase.Concentrica, 1.0, 0.6), Prop, Fase(VersoFase.Eccentrica, 2.0, 0.8));

        Assert.True(double.IsNaN(MisureRipetizione.Pausa(senza)));
        Assert.Equal(0.6, MisureRipetizione.TempoSottoTensione(senza), 9);
        Assert.True(double.IsNaN(MisureRipetizione.Pausa(salitaPrima)));
        Assert.Equal(1.4, MisureRipetizione.TempoSottoTensione(salitaPrima), 9);
    }

    [Fact]
    public void SquatSintetico_PausaVicinaATreDecimi()
    {
        var r = AnalisiSerie.Analizza(Traiettoria.Squat(1).Campioni(), new ParametriRilevamento(), 100).Single();

        Assert.InRange(MisureRipetizione.Pausa(r), 0.22, 0.38);
        Assert.InRange(MisureRipetizione.TempoSottoTensione(r), 1.55, 1.75);
    }
}
```

```csharp
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Tests;

public sealed class StimeProfiloTest
{
    // v = 1,3 − 0,005·carico, MVT 0,30 → 1RM = 200 kg
    private static readonly ProfiloCaricoVelocita Profilo = CalcoloProfili.CaricoVelocita(
        new[] { 60.0, 100, 140 }.Select(c => new PuntoCaricoVelocita(c, 1.3 - 0.005 * c)), 0.30, MetricaPrincipale.Mpv);

    [Fact]
    public void PercentualeUnoRm_DallaRetta()
    {
        Assert.Equal(200, Profilo.UnoRmKg, 6);
        Assert.Equal(50, StimeProfilo.PercentualeUnoRm(Profilo, 0.8), 6);  // 0,8 m/s → 100 kg
        Assert.Equal(100, StimeProfilo.PercentualeUnoRm(Profilo, 0.3), 6);
        Assert.True(double.IsNaN(StimeProfilo.PercentualeUnoRm(Profilo, double.NaN)));
    }

    [Fact]
    public void RipetizioniRimaste_DallaTerzaValidaEMaiSottoZero()
    {
        double[] v = [1.0, 0.9, 0.8, 0.35, 0.2];

        Assert.True(double.IsNaN(StimeProfilo.RipetizioniRimaste(v, 1, 0.3)));
        Assert.Equal(5, StimeProfilo.RipetizioniRimaste(v, 2, 0.3), 9);          // calo 0,1 per rip.: (0,8−0,3)/0,1
        Assert.Equal(0, StimeProfilo.RipetizioniRimaste(v, 4, 0.3), 9);          // sotto MVT → 0
        Assert.True(double.IsNaN(StimeProfilo.RipetizioniRimaste([0.8, 0.9, 1.0], 2, 0.3))); // nessun calo
    }
}
```

- [ ] **Step 2: Eseguirli per vederli fallire**

Run: `dotnet test --filter "MisureRipetizioneTest|StimeProfiloTest"`
Expected: errore di compilazione

- [ ] **Step 3: Implementare**

```csharp
namespace ErgoSpeed.Analysis.Ripetizioni;

/// <summary>Misure della ripetizione intera (§8, metriche estese).</summary>
public static class MisureRipetizione
{
    /// <summary>Inizio della salita − fine della discesa, solo se la discesa viene prima; altrimenti NaN.</summary>
    public static double Pausa(Ripetizione r) =>
        r.Eccentrica is { } e && e.InizioS < r.Concentrica.InizioS
            ? Math.Max(0, r.Concentrica.InizioS - (e.InizioS + e.DurataS))
            : double.NaN;

    /// <summary>Discesa + pausa + salita; senza discesa solo la salita.</summary>
    public static double TempoSottoTensione(Ripetizione r)
    {
        double pausa = Pausa(r);
        return r.Concentrica.DurataS + (r.Eccentrica?.DurataS ?? 0) + (double.IsFinite(pausa) ? pausa : 0);
    }
}
```

```csharp
namespace ErgoSpeed.Analysis.Profili;

/// <summary>Stime calcolate al momento dal profilo e dalla serie; non si salvano (§8).</summary>
public static class StimeProfilo
{
    /// <summary>Carico a cui la retta prevede questa velocità, in percentuale dell'1RM.</summary>
    public static double PercentualeUnoRm(ProfiloCaricoVelocita profilo, double velocitaMs)
    {
        if (!double.IsFinite(velocitaMs) || profilo.B == 0 || !(profilo.UnoRmKg > 0)) return double.NaN;
        double carico = (velocitaMs - profilo.A) / profilo.B;
        return carico / profilo.UnoRmKg * 100;
    }

    /// <summary>(v − MVT) ÷ calo medio per ripetizione dalla prima valida a questa; dalla terza valida, mai sotto 0.</summary>
    public static double RipetizioniRimaste(IReadOnlyList<double> velocitaValide, int indice, double mvtMs)
    {
        if (indice < 2 || indice >= velocitaValide.Count || !double.IsFinite(mvtMs)) return double.NaN;
        double calo = (velocitaValide[0] - velocitaValide[indice]) / indice;
        if (!(calo > 0)) return double.NaN;
        return Math.Max(0, (velocitaValide[indice] - mvtMs) / calo);
    }
}
```

Verificare che l'1RM del profilo di prova sia 200 kg (assert nel test); se `CaricoVelocita` usa un'altra definizione del MVT, correggere i valori attesi del test con un Ruling, non il codice del profilo.

- [ ] **Step 4: Eseguire i test**

Run: `dotnet test --filter "MisureRipetizioneTest|StimeProfiloTest"`
Expected: PASS (5 test)

- [ ] **Step 5: Commit**

```bash
git add src/ErgoSpeed.Analysis tests
git commit -m "Pausa, tempo sotto tensione, % 1RM e ripetizioni rimaste stimate"
```

---

### Task 3: Elenco unico delle metriche

**Files:**
- Create: `src/ErgoSpeed.Analysis/Metriche/CatalogoMetriche.cs`
- Test: `tests/ErgoSpeed.Tests/CatalogoMetricheTest.cs`

**Interfaces:**
- Consumes: `MisureDinamiche`, `Ripetizione.DinamicaConcentrica/Eccentrica` (Task 1); `MisureRipetizione` (Task 2); `MisureEccentriche.RapportoTempi(Ripetizione)` (esistente).
- Produces (namespace `ErgoSpeed.Analysis.Metriche`):
  - `enum GruppoMetrica { Velocita, Accelerazione, Forza, Potenza, LavoroImpulso, Spinta, Ripetizione, RelativePeso, Stime, Profili }`
  - `record ContestoMetrica(Ripetizione Ripetizione, double MassaCorporeaKg, double? Perdita, double PercentualeUnoRm, double RipetizioniRimaste)`
  - `record DefinizioneMetrica(string Id, string Nome, string Unita, GruppoMetrica Gruppo, string Spiegazione, string Formula, string DoveCompare, string? Affidabilita, string ComeLeggere, string Formato, bool Principale, Func<ContestoMetrica, double>? Valore)` con `string Intestazione` = `"Nome (unità)"` o solo `Nome` senza unità.
  - `CatalogoMetriche.Tutte`, `.DiRipetizione` (con `Valore`), `.Principali`, `.Cerca(string testo)`, `.NomeGruppo(GruppoMetrica)`.

- [ ] **Step 1: Test che falliscono**

```csharp
using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class CatalogoMetricheTest
{
    private static readonly Ripetizione Squat =
        AnalisiSerie.Analizza(Traiettoria.Squat(1).Campioni(), new ParametriRilevamento(), 100).Single();

    private static double Valore(string id, ContestoMetrica c) =>
        CatalogoMetriche.Tutte.Single(m => m.Id == id).Valore!(c);

    [Fact]
    public void OgniMetrica_HaIdEIntestazioneUniciETestiCompleti()
    {
        var tutte = CatalogoMetriche.Tutte;
        Assert.Equal(tutte.Count, tutte.Select(m => m.Id).Distinct().Count());
        Assert.Equal(tutte.Count, tutte.Select(m => m.Intestazione).Distinct().Count());
        Assert.All(tutte, m => Assert.True(m.Spiegazione.Length > 0 && m.Formula.Length > 0 && m.ComeLeggere.Length > 0, m.Id));
        Assert.All(tutte.Where(m => m.Gruppo is GruppoMetrica.Accelerazione or GruppoMetrica.Forza or GruppoMetrica.Potenza),
            m => Assert.False(string.IsNullOrWhiteSpace(m.Affidabilita)));
        Assert.All(Enum.GetValues<GruppoMetrica>(), g => Assert.Contains(tutte, m => m.Gruppo == g));
    }

    [Fact]
    public void Valori_LettiDallaRipetizione()
    {
        var c = new ContestoMetrica(Squat, 80, 0.12, 55, 4);

        Assert.Equal(Squat.Propulsiva.MpvMs, Valore("mpv", c));
        Assert.Equal(Squat.DinamicaConcentrica!.ForzaMaxN, Valore("forza_max", c));
        Assert.Equal(Squat.DinamicaEccentrica!.LavoroJ, Valore("lavoro_ecc", c));
        Assert.Equal(Squat.DinamicaConcentrica.PotenzaMaxW / 80, Valore("potenza_max_kg", c), 9);
        Assert.Equal(12, Valore("perdita", c), 9);
        Assert.Equal(55, Valore("percentuale_1rm", c));
        Assert.Equal(MisureRipetizione.TempoSottoTensione(Squat), Valore("tempo_sotto_tensione", c));
    }

    [Fact]
    public void SenzaDiscesaSenzaDinamicaESenzaMassa_ValoriAssenti()
    {
        var importata = new Ripetizione(1, Squat.Concentrica, Squat.Propulsiva, null);
        var c = new ContestoMetrica(importata, 0, null, double.NaN, double.NaN);

        Assert.True(double.IsNaN(Valore("v_media_ecc", c)));
        Assert.True(double.IsNaN(Valore("forza_max", c)));
        Assert.True(double.IsNaN(Valore("forza_media_kg", new ContestoMetrica(Squat, 0, null, double.NaN, double.NaN))));
        Assert.True(double.IsNaN(Valore("perdita", c)));
    }

    [Fact]
    public void Principali_ColonneDelPdf()
    {
        Assert.Equal(
            new[] { "mpv", "v_media", "v_picco", "tempo_picco_v", "spazio_picco_v", "forza_max", "ampiezza", "durata",
                    "durata_propulsiva", "potenza_media_spinta", "perdita", "durata_ecc", "v_media_ecc", "v_picco_ecc",
                    "rapporto_ecc_conc" }.Order(),
            CatalogoMetriche.Principali.Select(m => m.Id).Order());
        Assert.Equal("Potenza media di spinta (W)", CatalogoMetriche.Tutte.Single(m => m.Id == "potenza_media_spinta").Intestazione);
    }

    [Fact]
    public void Cerca_SenzaMaiuscoleNeAccenti()
    {
        Assert.Contains(CatalogoMetriche.Cerca("rfd"), m => m.Id == "rfd");
        Assert.Contains(CatalogoMetriche.Cerca("velocita"), m => m.Id == "v_media");
        Assert.Equal(CatalogoMetriche.Tutte.Count, CatalogoMetriche.Cerca("  ").Count());
    }
}
```

- [ ] **Step 2: Eseguirli per vederli fallire**

Run: `dotnet test --filter CatalogoMetricheTest`
Expected: errore di compilazione

- [ ] **Step 3: Implementare il catalogo**

`src/ErgoSpeed.Analysis/Metriche/CatalogoMetriche.cs`:

```csharp
using System.Globalization;
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Analysis.Metriche;

public enum GruppoMetrica { Velocita, Accelerazione, Forza, Potenza, LavoroImpulso, Spinta, Ripetizione, RelativePeso, Stime, Profili }

/// <summary>Quello che serve per leggere il valore di una metrica di ripetizione.</summary>
public sealed record ContestoMetrica(Ripetizione Ripetizione, double MassaCorporeaKg, double? Perdita,
    double PercentualeUnoRm, double RipetizioniRimaste);

/// <summary>Una metrica dell'elenco unico (§8). Valore è null per le metriche di profilo.</summary>
public sealed record DefinizioneMetrica(string Id, string Nome, string Unita, GruppoMetrica Gruppo, string Spiegazione,
    string Formula, string DoveCompare, string? Affidabilita, string ComeLeggere, string Formato, bool Principale,
    Func<ContestoMetrica, double>? Valore)
{
    public string Intestazione => Unita.Length == 0 ? Nome : $"{Nome} ({Unita})";
}

/// <summary>Elenco unico delle metriche: Storico, esportazioni, PDF e Guida si costruiscono da qui.</summary>
public static class CatalogoMetriche
{
    private const string DoveRip = "Storico, Excel e CSV";
    private const string DovePdf = "Storico, PDF della sessione, Excel e CSV";
    private const string DoveProfili = "Profili, PDF dell'atleta e del profilo, Excel";
    private const string Derivata =
        "Viene dall'accelerazione, cioè dalla derivata seconda della posizione filtrata a 10 Hz: è meno precisa delle " +
        "velocità. Confrontare valori dello stesso atleta e dello stesso esercizio.";

    public static IReadOnlyList<DefinizioneMetrica> Tutte { get; } = Costruisci();
    public static IReadOnlyList<DefinizioneMetrica> DiRipetizione { get; } = Tutte.Where(m => m.Valore is not null).ToList();
    public static IReadOnlyList<DefinizioneMetrica> Principali { get; } = DiRipetizione.Where(m => m.Principale).ToList();

    public static string NomeGruppo(GruppoMetrica g) => g switch
    {
        GruppoMetrica.Velocita => "Velocità",
        GruppoMetrica.Accelerazione => "Accelerazione",
        GruppoMetrica.Forza => "Forza",
        GruppoMetrica.Potenza => "Potenza",
        GruppoMetrica.LavoroImpulso => "Lavoro e impulso",
        GruppoMetrica.Spinta => "Spinta",
        GruppoMetrica.Ripetizione => "Ripetizione",
        GruppoMetrica.RelativePeso => "Relative al peso",
        GruppoMetrica.Stime => "Stime",
        _ => "Profili",
    };

    /// <summary>Metriche il cui nome, unità, spiegazione o formula contiene il testo (senza maiuscole né accenti).</summary>
    public static IEnumerable<DefinizioneMetrica> Cerca(string testo)
    {
        string t = testo.Trim();
        if (t.Length == 0) return Tutte;
        var confronto = CultureInfo.GetCultureInfo("it-IT").CompareInfo;
        const CompareOptions opzioni = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
        return Tutte.Where(m => new[] { m.Nome, m.Unita, m.Spiegazione, m.Formula, NomeGruppo(m.Gruppo) }
            .Any(campo => confronto.IndexOf(campo, t, opzioni) >= 0));
    }

    private static string Discesa(string nome) =>
        nome.StartsWith("V ", StringComparison.Ordinal) ? "Ecc. " + nome : "Ecc. " + char.ToLowerInvariant(nome[0]) + nome[1..];

    private static double SuMassa(double valore, double massa) => massa > 0 ? valore / massa : double.NaN;

    private static List<DefinizioneMetrica> Costruisci()
    {
        var l = new List<DefinizioneMetrica>();

        // Misura di fase, salita e discesa una accanto all'altra.
        void Fase(string id, string nome, string unita, GruppoMetrica g, string spiegazione, string formula, string leggere,
            string formato, bool principaleSalita, bool principaleDiscesa, Func<MisureFase, double> valore)
        {
            l.Add(new(id, nome, unita, g, $"Salita (concentrica): {spiegazione}", formula, principaleSalita ? DovePdf : DoveRip,
                null, leggere, formato, principaleSalita, c => valore(c.Ripetizione.Concentrica)));
            l.Add(new(id + "_ecc", Discesa(nome), unita, g, $"Discesa (eccentrica): {spiegazione}", formula,
                principaleDiscesa ? DovePdf : DoveRip, null, leggere, formato, principaleDiscesa,
                c => c.Ripetizione.Eccentrica is { } e ? valore(e) : double.NaN));
        }

        // Misura da accelerazione, salita e discesa.
        void Dinamica(string id, string nome, string unita, GruppoMetrica g, string spiegazione, string formula,
            string leggere, string formato, bool principaleSalita, Func<MisureDinamiche, double> valore)
        {
            l.Add(new(id, nome, unita, g, $"Salita (concentrica): {spiegazione}", formula, principaleSalita ? DovePdf : DoveRip,
                Derivata, leggere, formato, principaleSalita,
                c => c.Ripetizione.DinamicaConcentrica is { } d ? valore(d) : double.NaN));
            l.Add(new(id + "_ecc", Discesa(nome), unita, g,
                $"Discesa (eccentrica), in frenata: {spiegazione}", formula, DoveRip, Derivata, leggere, formato, false,
                c => c.Ripetizione.DinamicaEccentrica is { } d ? valore(d) : double.NaN));
        }

        // Velocità
        Fase("v_media", "V media", "m/s", GruppoMetrica.Velocita, "velocità media su tutta la fase.",
            "media della velocità istante per istante dall'inizio alla fine della fase",
            "Più alta = più veloce. In salita cala quando il carico sale o arriva la fatica.", "0.00", true, true,
            f => f.VelocitaMediaMs);
        Fase("v_picco", "V picco", "m/s", GruppoMetrica.Velocita, "velocità più alta raggiunta nella fase.",
            "massimo della velocità nella fase", "Indica l'esplosività; è più variabile della media.", "0.00", true, true,
            f => f.VelocitaPiccoMs);
        Fase("tempo_picco_v", "Tempo al picco di V", "s", GruppoMetrica.Velocita,
            "quanto tempo dopo l'inizio della fase si raggiunge la velocità più alta.",
            "istante del picco di velocità − inizio della fase",
            "Più breve = si arriva prima alla massima velocità.", "0.00", true, false, f => f.TempoAlPiccoS);
        Fase("spazio_picco_v", "Spazio al picco di V", "mm", GruppoMetrica.Velocita,
            "quanta strada si è fatta quando si raggiunge la velocità più alta.",
            "distanza tra la posizione al picco di velocità e quella d'inizio fase",
            "Confrontato con l'ampiezza dice in che punto del movimento si è più veloci.", "0", true, false,
            f => f.PosizionePiccoMm);

        // Accelerazione
        Dinamica("acc_media", "Media di accelerazione", "m/s²", GruppoMetrica.Accelerazione,
            "quanto in fretta si arriva alla velocità più alta.", "velocità di picco ÷ tempo al picco",
            "Più alta = partenza più rapida.", "0.0", false, d => d.AccelerazioneMediaMs2);
        Dinamica("acc_max", "Accelerazione massima", "m/s²", GruppoMetrica.Accelerazione,
            "accelerazione più alta nel verso della fase.", "massimo dell'accelerazione nella fase",
            "Picchi isolati molto alti possono essere disturbi del segnale.", "0.0", false, d => d.AccelerazioneMaxMs2);
        Dinamica("tempo_acc_max", "Tempo all'accelerazione massima", "s", GruppoMetrica.Accelerazione,
            "quando si raggiunge l'accelerazione più alta.", "istante dell'accelerazione massima − inizio della fase",
            "Di solito è vicino all'inizio della salita.", "0.00", false, d => d.TempoAccelerazioneMaxS);
        Dinamica("spazio_acc_max", "Spazio all'accelerazione massima", "mm", GruppoMetrica.Accelerazione,
            "strada fatta quando l'accelerazione è massima.", "distanza dall'inizio della fase a quell'istante",
            "Dice in che punto del movimento si spinge di più.", "0", false, d => d.SpazioAccelerazioneMaxMm);

        // Forza
        Dinamica("forza_media", "Forza media", "N", GruppoMetrica.Forza,
            "forza media esercitata sul carico su tutta la fase.",
            "F = m · (a + g) istante per istante, con m = carico + quota della massa corporea e a nel verso della salita; poi la media",
            "A parità di carico, più alta = più accelerazione impressa.", "0", false, d => d.ForzaMediaN);
        Dinamica("forza_max", "Forza massima", "N", GruppoMetrica.Forza,
            "forza più alta esercitata nella fase.", "massimo di F = m · (a + g) nella fase",
            "In discesa è la frenata più forte, di solito alla fine della discesa.", "0", true, d => d.ForzaMaxN);
        Dinamica("tempo_forza_max", "Tempo alla forza massima", "s", GruppoMetrica.Forza,
            "quando si raggiunge la forza più alta.", "istante della forza massima − inizio della fase",
            "Più breve in salita = forza espressa prima.", "0.00", false, d => d.TempoForzaMaxS);
        Dinamica("spazio_forza_max", "Spazio alla forza massima", "mm", GruppoMetrica.Forza,
            "strada fatta quando la forza è massima.", "distanza dall'inizio della fase a quell'istante",
            "Dice in che punto del movimento si esprime più forza.", "0", false, d => d.SpazioForzaMaxMm);

        // Potenza
        Dinamica("potenza_media", "Potenza media", "W", GruppoMetrica.Potenza,
            "potenza media su tutta la fase.", "P = F · v istante per istante, poi la media",
            "Diversa dalla potenza media di spinta, che si ferma alla fine della spinta.", "0", false, d => d.PotenzaMediaW);
        Dinamica("potenza_max", "Potenza massima", "W", GruppoMetrica.Potenza,
            "potenza più alta nella fase.", "massimo di P = F · v nella fase",
            "Utile per trovare il carico a cui si esprime più potenza.", "0", false, d => d.PotenzaMaxW);
        Dinamica("tempo_potenza_max", "Tempo alla potenza massima", "s", GruppoMetrica.Potenza,
            "quando si raggiunge la potenza più alta.", "istante della potenza massima − inizio della fase",
            "Più breve = potenza espressa prima.", "0.00", false, d => d.TempoPotenzaMaxS);
        Dinamica("spazio_potenza_max", "Spazio alla potenza massima", "mm", GruppoMetrica.Potenza,
            "strada fatta quando la potenza è massima.", "distanza dall'inizio della fase a quell'istante",
            "Dice in che punto del movimento si è più potenti.", "0", false, d => d.SpazioPotenzaMaxMm);

        // Lavoro e impulso
        Dinamica("lavoro", "Lavoro", "J", GruppoMetrica.LavoroImpulso,
            "energia spesa per spostare il carico nella fase.", "somma di P · dt sulla fase",
            "Circa peso spostato × altezza: cresce con carico e ampiezza.", "0", false, d => d.LavoroJ);
        Dinamica("impulso", "Impulso", "N·s", GruppoMetrica.LavoroImpulso,
            "forza applicata moltiplicata per il tempo in cui la si applica.", "somma di F · dt sulla fase",
            "Cresce con la forza e con la durata della fase.", "0", false, d => d.ImpulsoNs);

        // Spinta (solo salita)
        l.Add(new("durata_propulsiva", "Durata propulsiva", "s", GruppoMetrica.Spinta,
            "Parte della salita in cui si spinge davvero: finisce quando il carico rallenta più della gravità (accelerazione sotto −9,81 m/s²).",
            "dall'inizio della salita al primo istante dopo il picco di velocità con a < −g", DovePdf, null,
            "Diversa dalla durata: la parte finale in cui il carico prosegue per inerzia non conta.", "0.00", true,
            c => c.Ripetizione.Propulsiva.DurataPropulsivaS));
        l.Add(new("percentuale_propulsiva", "Percentuale propulsiva", "%", GruppoMetrica.Spinta,
            "Quanta parte della salita è spinta.", "durata propulsiva ÷ durata della salita × 100", DoveRip, null,
            "Con carichi leggeri è più bassa perché il carico prosegue per inerzia.", "0",
            false, c => c.Ripetizione.Propulsiva.PercentualePropulsiva * 100));
        l.Add(new("mpv", "MPV", "m/s", GruppoMetrica.Spinta,
            "Velocità media propulsiva: la velocità media solo nella parte di spinta della salita.",
            "media della velocità sulla fase propulsiva", DovePdf, null,
            "È la metrica più usata per stimare il carico e la fatica; diversa dalla V media che comprende l'inerzia finale.",
            "0.00", true, c => c.Ripetizione.Propulsiva.MpvMs));
        l.Add(new("forza_media_spinta", "Forza media di spinta", "N", GruppoMetrica.Spinta,
            "Forza media nella sola parte di spinta.", "media di F = m · (a + g) sulla fase propulsiva", DoveRip, Derivata,
            "Usata nel profilo forza-velocità.", "0", false, c => c.Ripetizione.Propulsiva.ForzaMediaN));
        l.Add(new("potenza_media_spinta", "Potenza media di spinta", "W", GruppoMetrica.Spinta,
            "Potenza media nella sola parte di spinta.", "media di P = F · v sulla fase propulsiva", DovePdf, Derivata,
            "Era la colonna \"Potenza\". Diversa dalla potenza media, che comprende tutta la salita.", "0", true,
            c => c.Ripetizione.Propulsiva.PotenzaMediaW));
        l.Add(new("potenza_picco_spinta", "Potenza di picco di spinta", "W", GruppoMetrica.Spinta,
            "Potenza più alta nella parte di spinta.", "massimo di P = F · v sulla fase propulsiva", DoveRip, Derivata,
            "Di solito coincide con la potenza massima della salita.", "0", false,
            c => c.Ripetizione.Propulsiva.PotenzaPiccoW));
        l.Add(new("rfd", "RFD", "N/s", GruppoMetrica.Spinta,
            "Rate of force development: quanto in fretta cresce la forza all'inizio della salita.",
            "(forza massima − forza all'inizio della salita) ÷ tempo alla forza massima", DoveRip, Derivata,
            "Più alta = forza espressa più rapidamente. Molto sensibile al disturbo del segnale.", "0", false,
            c => c.Ripetizione.DinamicaConcentrica?.RfdNs ?? double.NaN));

        // Ripetizione
        Fase("ampiezza", "Ampiezza", "mm", GruppoMetrica.Ripetizione, "distanza percorsa dal filo nella fase.",
            "|posizione a fine fase − posizione a inizio fase|", "Controlla che il movimento sia completo e sempre uguale.",
            "0", true, false, f => f.AmpiezzaMm);
        Fase("durata", "Durata", "s", GruppoMetrica.Ripetizione, "quanto dura la fase.", "fine della fase − inizio della fase",
            "In discesa una durata più lunga indica un movimento più controllato.", "0.00", true, true, f => f.DurataS);
        l.Add(new("rapporto_ecc_conc", "Ecc./Conc.", "", GruppoMetrica.Ripetizione,
            "Quante volte la discesa dura più della salita.", "durata della discesa ÷ durata della salita", DovePdf, null,
            "Sopra 1 la discesa è più lenta della salita.", "0.0", true, c => MisureEccentriche.RapportoTempi(c.Ripetizione)));
        l.Add(new("pausa", "Pausa", "s", GruppoMetrica.Ripetizione,
            "Tempo fermo tra la fine della discesa e l'inizio della salita.",
            "inizio della salita − fine della discesa; solo se la discesa viene prima", DoveRip, null,
            "Una pausa lunga riduce il rimbalzo elastico.", "0.00", false, c => MisureRipetizione.Pausa(c.Ripetizione)));
        l.Add(new("tempo_sotto_tensione", "Tempo sotto tensione", "s", GruppoMetrica.Ripetizione,
            "Tempo totale in cui i muscoli lavorano nella ripetizione.", "discesa + pausa + salita", DoveRip, null,
            "Più lungo = più lavoro per ripetizione a parità di carico.", "0.00", false,
            c => MisureRipetizione.TempoSottoTensione(c.Ripetizione)));
        l.Add(new("perdita", "Perdita", "%", GruppoMetrica.Ripetizione,
            "Quanto la ripetizione è più lenta del riferimento della serie, per la metrica principale.",
            "(riferimento − velocità) ÷ riferimento × 100, 0 se più veloce", DovePdf, null,
            "Quando supera la soglia la serie si ferma: indica la fatica.", "0", true,
            c => c.Perdita is { } p ? Math.Max(0, p) * 100 : double.NaN));

        // Relative al peso (salita)
        void Relativa(string id, string nome, string unita, string base_, Func<MisureDinamiche, double> valore) =>
            l.Add(new(id, nome, unita, GruppoMetrica.RelativePeso,
                $"{base_} della salita divisa per la massa corporea della sessione.", $"{base_} ÷ massa corporea", DoveRip,
                Derivata, "Permette di confrontare atleti di peso diverso.", "0.0", false,
                c => c.Ripetizione.DinamicaConcentrica is { } d ? SuMassa(valore(d), c.MassaCorporeaKg) : double.NaN));
        Relativa("forza_media_kg", "Forza media relativa", "N/kg", "Forza media", d => d.ForzaMediaN);
        Relativa("forza_max_kg", "Forza massima relativa", "N/kg", "Forza massima", d => d.ForzaMaxN);
        Relativa("potenza_media_kg", "Potenza media relativa", "W/kg", "Potenza media", d => d.PotenzaMediaW);
        Relativa("potenza_max_kg", "Potenza massima relativa", "W/kg", "Potenza massima", d => d.PotenzaMaxW);
        Relativa("lavoro_kg", "Lavoro relativo", "J/kg", "Lavoro", d => d.LavoroJ);

        // Stime
        l.Add(new("percentuale_1rm", "% 1RM stimata", "%", GruppoMetrica.Stime,
            "A che percentuale del massimale corrisponde la velocità di questa ripetizione, secondo l'ultimo profilo.",
            "carico previsto dalla retta carico-velocità per questa velocità ÷ 1RM × 100", DoveRip, null,
            "Manca se l'atleta non ha un profilo per l'esercizio. Cambia quando si crea un profilo nuovo.", "0",
            false, c => c.PercentualeUnoRm));
        l.Add(new("ripetizioni_rimaste", "Ripetizioni rimaste", "", GruppoMetrica.Stime,
            "Quante ripetizioni si potrebbero ancora fare prima di arrivare alla velocità minima (MVT).",
            "(velocità − MVT) ÷ calo medio per ripetizione dalla prima valida", DoveRip, null,
            "Stima grezza: compare dalla terza ripetizione valida e suppone che la velocità cali sempre allo stesso modo.",
            "0.0", false, c => c.RipetizioniRimaste));

        // Profili (senza valore di ripetizione)
        void Profilo(string id, string nome, string unita, string spiegazione, string formula, string leggere) =>
            l.Add(new(id, nome, unita, GruppoMetrica.Profili, spiegazione, formula, DoveProfili, null, leggere, "0.00", false, null));
        Profilo("uno_rm", "1RM stimato", "kg", "Carico massimo sollevabile una volta, senza doverlo provare.",
            "carico a cui la retta carico-velocità arriva al MVT", "Affidabile se R² è almeno 0,90 e i carichi provati sono vari.");
        Profilo("mvt", "MVT", "m/s", "Velocità a cui di solito arriva l'ultima ripetizione possibile.",
            "valore dell'esercizio nelle impostazioni", "Serve a stimare 1RM e ripetizioni rimaste.");
        Profilo("r2", "R²", "", "Quanto i punti stanno sulla retta, da 0 a 1.", "coefficiente di determinazione della retta",
            "Sotto 0,90 il profilo è poco affidabile.");
        Profilo("f0", "F0", "N", "Forza massima teorica a velocità zero.", "intercetta della retta forza-velocità",
            "Più alta = più forza massima.");
        Profilo("v0", "V0", "m/s", "Velocità massima teorica senza carico.", "punto in cui la retta forza-velocità arriva a forza zero",
            "Più alta = più rapidità.");
        Profilo("pmax", "Pmax", "W", "Potenza più alta che l'atleta può esprimere.", "F0 · V0 ÷ 4",
            "Confrontata nel tempo dice se l'allenamento migliora la potenza.");
        Profilo("sfv", "Sfv", "N·s/m", "Pendenza della retta forza-velocità.", "−F0 ÷ V0",
            "Più ripida = profilo più orientato alla forza, meno ripida = alla velocità.");
        Profilo("carico_ottimale", "Carico ottimale", "kg", "Carico a cui si raggiunge Pmax.",
            "carico per cui la velocità prevista è V0 ÷ 2", "È il carico consigliato per allenare la potenza.");
        Profilo("zone", "Zone", "", "Velocità attesa a ogni percentuale dell'1RM, dal 40% al 100%.",
            "velocità prevista dalla retta carico-velocità al carico pari a percentuale × 1RM",
            "Aiutano a scegliere il carico guardando la velocità.");
        return l;
    }
}
```

Note per chi implementa:
- Se il calcolo reale di Sfv, Pmax o carico ottimale in `CalcoloProfili` usa formule diverse da quelle scritte, la formula del catalogo va allineata al codice (il codice è giusto, è il testo che si adegua) con un Ruling.
- I `Fase` di ampiezza e durata usano il gruppo Ripetizione: in salita sono principali, in discesa è principale solo la durata.

- [ ] **Step 4: Eseguire i test**

Run: `dotnet test --filter CatalogoMetricheTest`
Expected: PASS (5 test)

- [ ] **Step 5: Commit**

```bash
git add src/ErgoSpeed.Analysis tests
git commit -m "Elenco unico delle metriche con spiegazioni e valori"
```

---

### Task 4: Archivio — migrazione 5 e ricalcolo delle serie vecchie

**Files:**
- Create: `src/ErgoSpeed.Analysis/Ripetizioni/RicostruzioneFasi.cs`
- Modify: `src/ErgoSpeed.Data/Migrazioni.cs`, `src/ErgoSpeed.Data/Archivio.Serie.cs`, `src/ErgoSpeed.Data/Archivio.cs` (`Inizializza`)
- Create: `src/ErgoSpeed.Data/Archivio.Ricalcolo.cs`
- Test: `tests/ErgoSpeed.Tests/RicostruzioneFasiTest.cs`, `tests/ErgoSpeed.Tests/ArchivioMetricheEsteseTest.cs`

**Interfaces:**
- Consumes: `MisureDinamiche.Nomi/InOrdine/DaOrdine`, `CalcoloDinamica.Misura` (Task 1).
- Produces:
  - `RicostruzioneFasi.Dinamiche(IReadOnlyList<Campione> campioni, IReadOnlyList<Ripetizione> ripetizioni, bool concentricaVersoAlto, double massaSistemaKg) : IReadOnlyList<(MisureDinamiche? Salita, MisureDinamiche? Discesa)>`
  - colonne `Con…`/`Ecc…` (30) e `DinamicaCalcolata INTEGER NOT NULL DEFAULT 0` nella tabella `Ripetizione`.
  - `Archivio.RicalcolaMetricheEstese() : int` (serie ricalcolate), chiamato da `Inizializza`.
  - `LeggiSerie` restituisce le ripetizioni con `DinamicaConcentrica/Eccentrica` valorizzate quando `DinamicaCalcolata = 1`.

- [ ] **Step 1: Test che falliscono**

```csharp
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
```

```csharp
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

    [Fact]
    public void SerieNuova_SalvaERileggeLeMetricheEstese()
    {
        long id = SalvaSquat();

        var letta = _db.Archivio.LeggiSerie(id).Ripetizioni[0].Misure;

        Assert.NotNull(letta.DinamicaConcentrica);
        Assert.True(letta.DinamicaConcentrica!.LavoroJ > 0);
        Assert.True(double.IsNaN(letta.DinamicaEccentrica!.RfdNs)); // NULL in archivio → NaN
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
}
```

`SerieDaSalvare(SessioneId, EsercizioId, CaricoKg, Stato, Riferimento, SogliaUsata, Metrica, Campioni, Ripetizioni, …)` e `DatabaseTemporaneo.Esercizio(string nome)` sono le firme di oggi; il percorso del file è `Archivio.PercorsoDb`.

- [ ] **Step 2: Eseguirli per vederli fallire**

Run: `dotnet test --filter "RicostruzioneFasiTest|ArchivioMetricheEsteseTest"`
Expected: errore di compilazione

- [ ] **Step 3: Ricostruzione delle fasi (Analysis)**

```csharp
using ErgoSpeed.Analysis.Segnale;

namespace ErgoSpeed.Analysis.Ripetizioni;

/// <summary>Ricalcolo delle misure da accelerazione per le serie salvate prima del piano 8 (fasi da inizio e durata).</summary>
public static class RicostruzioneFasi
{
    public static IReadOnlyList<(MisureDinamiche? Salita, MisureDinamiche? Discesa)> Dinamiche(
        IReadOnlyList<Campione> campioni, IReadOnlyList<Ripetizione> ripetizioni, bool concentricaVersoAlto, double massaSistemaKg)
    {
        if (campioni.Count < 2) return ripetizioni.Select(_ => ((MisureDinamiche?)null, (MisureDinamiche?)null)).ToList();
        var segnale = ElaborazioneSegnale.Elabora(campioni);
        var p = new ParametriRilevamento { ConcentricaVersoAlto = concentricaVersoAlto };

        MisureDinamiche? Misura(MisureFase? f)
        {
            if (f is null || !double.IsFinite(f.InizioS) || !double.IsFinite(f.DurataS)) return null;
            int inizio = (int)Math.Round((f.InizioS - segnale.T0) * segnale.Fs);
            int fine = inizio + (int)Math.Round(f.DurataS * segnale.Fs);
            if (inizio < 0 || fine >= segnale.Lunghezza || fine <= inizio) return null;
            return CalcoloDinamica.Misura(segnale, new Fase(f.Verso, inizio, fine), p, massaSistemaKg);
        }

        return ripetizioni.Select(r => (Misura(r.Concentrica), Misura(r.Eccentrica))).ToList();
    }
}
```

Run: `dotnet test --filter RicostruzioneFasiTest`
Expected: PASS (2 test)

- [ ] **Step 4: Migrazione 5**

In `Migrazioni.cs`, aggiungere in fondo a `Passi` un elemento costruito dai nomi (così colonne e campi non possono divergere):

```csharp
string.Concat(new[] { "Con", "Ecc" }.SelectMany(fase => MisureDinamiche.Nomi.Select(n =>
    $"ALTER TABLE Ripetizione ADD COLUMN {fase}{n} REAL;\n"))) +
"ALTER TABLE Ripetizione ADD COLUMN DinamicaCalcolata INTEGER NOT NULL DEFAULT 0;\n",
```

(serve `using ErgoSpeed.Analysis.Ripetizioni;`; `Passi` è `static readonly`, quindi l'espressione si valuta una volta all'avvio).

- [ ] **Step 5: Salvataggio e lettura**

In `Archivio.Serie.cs`:

```csharp
private static readonly string ColonneDinamica = string.Join(", ",
    new[] { "Con", "Ecc" }.SelectMany(f => MisureDinamiche.Nomi.Select(n => f + n)));
```

- In `SalvaSerie`: la `INSERT` della ripetizione diventa
  `INSERT INTO Ripetizione (SerieId, {ColonneRipetizione}, {ColonneDinamica}, DinamicaCalcolata) VALUES ($id, {segnaposti})`
  con 23 + 30 + 1 = 54 segnaposti (`Enumerable.Range(0, 54)`), e `valori` esteso con
  `.. Dinamica(r.Misure.DinamicaConcentrica), .. Dinamica(r.Misure.DinamicaEccentrica), r.Misure.DinamicaConcentrica is null ? 0 : 1`
  dove `private static object?[] Dinamica(MisureDinamiche? d) => d is null ? new object?[15] : d.InOrdine().Cast<object?>().ToArray();`
  (i NaN diventano NULL tramite `Finito`, che già esiste).
- In lettura: `SELECT {ColonneRipetizione}, {ColonneDinamica}, DinamicaCalcolata FROM …`; le colonne dinamiche partono dall'indice 23, `DinamicaCalcolata` è all'indice 53:

```csharp
// Una fase è calcolata se la ripetizione è segnata e il suo lavoro non è NULL (il lavoro esiste sempre per una fase
// calcolata; le serie senza campioni vengono segnate con tutte le colonne NULL e devono restare senza misure).
bool segnata = r.GetInt64(53) != 0;
int lavoro = MisureDinamiche.Nomi.ToList().IndexOf(nameof(MisureDinamiche.LavoroJ));
MisureDinamiche? LeggiDinamica(int da) =>
    segnata && !r.IsDBNull(da + lavoro)
        ? MisureDinamiche.DaOrdine(Enumerable.Range(da, 15).Select(i => D(r, i)).ToList())
        : null;
var ripetizione = new Ripetizione(r.GetInt32(0), concentrica, propulsiva, eccentrica)
{
    DinamicaConcentrica = LeggiDinamica(23),
    DinamicaEccentrica = eccentrica is null ? null : LeggiDinamica(38),
};
```

- [ ] **Step 6: Ricalcolo all'avvio**

Nuovo `src/ErgoSpeed.Data/Archivio.Ricalcolo.cs` (partial class `Archivio`):

```csharp
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Data;

public sealed partial class Archivio
{
    /// <summary>
    /// Calcola le metriche estese delle serie salvate prima della migrazione 5, ricostruendo le fasi dai campioni grezzi.
    /// Le serie senza campioni (importate da riepilogo) vengono solo segnate. Restituisce il numero di serie ricalcolate.
    /// </summary>
    public int RicalcolaMetricheEstese()
    {
        var daFare = new List<long>();
        using (var c = Apri())
        using (var cmd = Comando(c, null, "SELECT DISTINCT SerieId FROM Ripetizione WHERE DinamicaCalcolata = 0"))
        using (var r = cmd.ExecuteReader())
            while (r.Read()) daFare.Add(r.GetInt64(0));
        if (daFare.Count == 0) return 0;

        var esercizi = Esercizi().ToDictionary(e => e.Id);
        int ricalcolate = 0;
        foreach (long id in daFare)
        {
            var serie = LeggiSerie(id);
            var sessione = LeggiSessione(serie.SessioneId);
            var misure = new List<(MisureDinamiche?, MisureDinamiche?)>();
            if (esercizi.TryGetValue(serie.EsercizioId, out var esercizio))
            {
                double massa = serie.CaricoKg + esercizio.QuotaMassaCorporea * sessione.MassaCorporeaKg;
                misure.AddRange(RicostruzioneFasi.Dinamiche(serie.Campioni,
                    serie.Ripetizioni.Select(x => x.Misure).ToList(), esercizio.ConcentricaVersoAlto, massa));
            }
            ScriviDinamiche(id, serie.Ripetizioni, misure);
            if (misure.Any(m => m.Item1 is not null)) ricalcolate++;
        }
        return ricalcolate;
    }

    private void ScriviDinamiche(long serieId, IReadOnlyList<RipetizioneArchiviata> ripetizioni,
        IReadOnlyList<(MisureDinamiche? Salita, MisureDinamiche? Discesa)> misure)
    {
        using var c = Apri();
        using var t = c.BeginTransaction();
        string assegnazioni = string.Join(", ", new[] { "Con", "Ecc" }
            .SelectMany(f => MisureDinamiche.Nomi.Select((n, i) => $"{f}{n} = $" + (f == "Con" ? "c" : "e") + i)));
        for (int k = 0; k < ripetizioni.Count; k++)
        {
            var (salita, discesa) = k < misure.Count ? misure[k] : (null, null);
            var parametri = new List<(string, object?)> { ("$s", serieId), ("$n", ripetizioni[k].Misure.Numero) };
            parametri.AddRange(Dinamica(salita).Select((v, i) => ("$c" + i, Finito(v))));
            parametri.AddRange(Dinamica(discesa).Select((v, i) => ("$e" + i, Finito(v))));
            using var cmd = Comando(c, t,
                $"UPDATE Ripetizione SET {assegnazioni}, DinamicaCalcolata = 1 WHERE SerieId = $s AND Numero = $n",
                [.. parametri]);
            cmd.ExecuteNonQuery();
        }
        t.Commit();
    }
}
```

Verificare che `Archivio` sia `partial` (lo è: `Archivio.Serie.cs`, `Archivio.Profili.cs`) e che `Comando` accetti un array di parametri come negli altri file.

In `Archivio.Inizializza()`, dopo `Migrazioni.Applica(c);`, chiudere la connessione e chiamare `RicalcolaMetricheEstese();` (il blocco `using var c` va trasformato in `using (var c = Apri()) Migrazioni.Applica(c);`).

- [ ] **Step 7: Eseguire i test e la suite**

Run: `dotnet test --filter "RicostruzioneFasiTest|ArchivioMetricheEsteseTest"` poi `dotnet test`
Expected: PASS; suite tutta verde (i test che confrontavano ripetizioni salvate e rilette ora tornano uguali)

- [ ] **Step 8: Prova su una copia del database reale**

Copiare `%LOCALAPPDATA%` / cartella dati di ErgoSpeed Next (`Archivio.CartellaPredefinita`) in una cartella dello scratchpad, aprirla con un piccolo programma o test temporaneo (`new Archivio(copia).Inizializza()`), e controllare che finisca senza eccezioni e in pochi secondi. Non toccare il database originale dell'utente fuori dal normale avvio dell'App.
Expected: nessuna eccezione; numero di serie ricalcolate stampato

- [ ] **Step 9: Commit**

```bash
git add src tests
git commit -m "Migrazione 5: metriche estese salvate e ricalcolate per le serie vecchie"
```

---

### Task 5: Contesti delle metriche e esportazioni Excel e CSV

**Files:**
- Create: `src/ErgoSpeed.Reports/ContestiMetriche.cs`
- Modify: `src/ErgoSpeed.Reports/DatiReport.cs` (`SerieReport` con `Contesti`, `LetturaReport.Sessione`)
- Modify: `src/ErgoSpeed.Reports/ColonneReport.cs`
- Test: `tests/ErgoSpeed.Tests/ContestiMetricheTest.cs`, `tests/ErgoSpeed.Tests/EsportazioneExcelTest.cs`, `tests/ErgoSpeed.Tests/EsportazioneCsvTest.cs`

**Interfaces:**
- Consumes: `ContestoMetrica`, `CatalogoMetriche.DiRipetizione` (Task 3); `StimeProfilo` (Task 2).
- Produces:
  - `ContestiMetriche.DellaSerie(SerieSalvata serie, double massaCorporeaKg, ProfiloCaricoVelocita? profilo, double mvtMs) : IReadOnlyList<ContestoMetrica>` — uno per ripetizione, nello stesso ordine.
  - `SerieReport(SerieSalvata Serie, string Esercizio, IReadOnlyList<ContestoMetrica> Contesti)`.
  - `RigaEsportata(DatiSessione Sessione, SerieReport Serie, RipetizioneArchiviata Ripetizione, ContestoMetrica Contesto)`.

- [ ] **Step 1: Test che falliscono**

```csharp
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Reports;
using static ErgoSpeed.Tests.Supporto.DatiReportProva;

namespace ErgoSpeed.Tests;

public sealed class ContestiMetricheTest
{
    private static SerieSalvata Serie(params (Ripetizione R, bool Esclusa)[] ripetizioni) =>
        new(1, 1, 1, 100, 1, StatoSerie.Completa, "serie", 0.1, MetricaPrincipale.Mpv, [],
            ripetizioni.Select(x => new RipetizioneArchiviata(x.R, x.Esclusa, 0)).ToList());

    [Fact]
    public void RipetizioniRimaste_SoloValideEDallaTerza()
    {
        var serie = Serie((Rip(1, 1.0, 0.9), false), (Rip(2, 1.5, 1.2), true), (Rip(3, 0.9, 0.8), false),
            (Rip(4, 0.8, 0.7), false));

        var c = ContestiMetriche.DellaSerie(serie, 80, null, 0.3);

        Assert.True(double.IsNaN(c[0].RipetizioniRimaste));
        Assert.True(double.IsNaN(c[1].RipetizioniRimaste));   // esclusa
        Assert.True(double.IsNaN(c[2].RipetizioniRimaste));   // seconda valida
        Assert.Equal(5, c[3].RipetizioniRimaste, 9);          // (0,8 − 0,3) ÷ 0,1
        Assert.All(c, x => Assert.Equal(80, x.MassaCorporeaKg));
    }

    [Fact]
    public void PercentualeUnoRm_ConLaMetricaDelProfilo()
    {
        var profilo = CalcoloProfili.CaricoVelocita(
            new[] { 60.0, 100, 140 }.Select(c => new PuntoCaricoVelocita(c, 1.3 - 0.005 * c)), 0.30, MetricaPrincipale.VelocitaMedia);

        var c = ContestiMetriche.DellaSerie(Serie((Rip(1, mpv: 0.5, vMedia: 0.8), false)), 80, profilo, 0.3);

        Assert.Equal(50, c[0].PercentualeUnoRm, 6); // usa la V media 0,8, non l'MPV
        Assert.True(double.IsNaN(ContestiMetriche.DellaSerie(Serie((Rip(1, 0.5, 0.8), false)), 80, null, 0.3)[0].PercentualeUnoRm));
    }
}
```

Nei test di esportazione aggiungere:

```csharp
// EsportazioneExcelTest
[Fact]
public void Ripetizioni_TutteLeMetricheDellElenco()
{
    var intestazioni = ColonneReport.Ripetizioni.Select(c => c.Intestazione).ToList();
    Assert.All(ErgoSpeed.Analysis.Metriche.CatalogoMetriche.DiRipetizione, m => Assert.Contains(m.Intestazione, intestazioni));
    Assert.Contains("Potenza media di spinta (W)", intestazioni);
    Assert.Equal(intestazioni.Count, intestazioni.Distinct().Count());
}
```

e controllare che i test esistenti che cercano `"MPV (m/s)"` passino ancora (l'intestazione dell'MPV nel catalogo è proprio `MPV (m/s)`).

- [ ] **Step 2: Eseguirli per vederli fallire**

Run: `dotnet test --filter "ContestiMetricheTest|EsportazioneExcelTest|EsportazioneCsvTest"`
Expected: errore di compilazione (`ContestiMetriche` non esiste)

- [ ] **Step 3: Implementare**

`ContestiMetriche.cs`:

```csharp
using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Data;

namespace ErgoSpeed.Reports;

/// <summary>Contesto di ogni ripetizione di una serie: massa corporea, perdita e stime dal profilo (§8).</summary>
public static class ContestiMetriche
{
    public static IReadOnlyList<ContestoMetrica> DellaSerie(SerieSalvata serie, double massaCorporeaKg,
        ProfiloCaricoVelocita? profilo, double mvtMs)
    {
        var valide = new List<double>();
        var esito = new List<ContestoMetrica>(serie.Ripetizioni.Count);
        foreach (var r in serie.Ripetizioni)
        {
            double rimaste = double.NaN;
            double v = r.Misure.Valore(serie.Metrica);
            if (!r.Esclusa && double.IsFinite(v))
            {
                valide.Add(v);
                rimaste = StimeProfilo.RipetizioniRimaste(valide, valide.Count - 1, mvtMs);
            }
            double percentuale = profilo is null ? double.NaN
                : StimeProfilo.PercentualeUnoRm(profilo, r.Misure.Valore(profilo.Metrica));
            esito.Add(new ContestoMetrica(r.Misure, massaCorporeaKg, r.Perdita, percentuale, rimaste));
        }
        return esito;
    }
}
```

`DatiReport.cs`:
- `public sealed record SerieReport(SerieSalvata Serie, string Esercizio, IReadOnlyList<ContestoMetrica> Contesti)`.
- In `LetturaReport.Sessione` leggere prima la sessione e gli esercizi, poi costruire ogni `SerieReport`:

```csharp
var sessione = archivio.LeggiSessione(sessioneId);
var esercizi = archivio.Esercizi().ToDictionary(e => e.Id);
var serie = archivio.SerieDellaSessione(sessioneId)
    .Where(s => esercizioId is null || s.EsercizioId == esercizioId)
    .OrderBy(s => s.Ordine)
    .Select(s =>
    {
        var salvata = archivio.LeggiSerie(s.Id, conCampioni: false);
        var profilo = archivio.UltimoProfilo(sessione.AtletaId, s.EsercizioId)?.CaricoVelocita;
        double mvt = esercizi.TryGetValue(s.EsercizioId, out var e) ? e.MvtMs : double.NaN;
        return new SerieReport(salvata, s.NomeEsercizio, ContestiMetriche.DellaSerie(salvata, sessione.MassaCorporeaKg, profilo, mvt));
    })
    .ToList();
```

(se il piano 7 bis è già stato eseguito, `return new DatiSessione(sessione, serie, profili)` mantiene anche i profili).

`ColonneReport.cs`:
- `RigaEsportata` riceve `ContestoMetrica Contesto` come quarto parametro.
- `Ripetizioni` = le 7 colonne d'identità di oggi (Data, Atleta, Esercizio, Serie, Carico, Rip., Esclusa) seguite da
  `.. CatalogoMetriche.DiRipetizione.Select(m => new Colonna<RigaEsportata>(m.Intestazione, r => m.Valore!(r.Contesto)))`.
  Le colonne fisse di misura di oggi (MPV, V media, …, Ecc./Conc.) spariscono perché sono già nel catalogo.
- `Righe` diventa
  `from s in sessioni from serie in s.Serie from x in serie.Serie.Ripetizioni.Select((r, i) => (r, i)) select new RigaEsportata(s, serie, x.r, serie.Contesti[x.i])`.

- [ ] **Step 4: Eseguire i test**

Run: `dotnet test --filter "ContestiMetricheTest|EsportazioneExcelTest|EsportazioneCsvTest|LetturaReportTest"`
Expected: PASS. Se un test esistente cerca un'intestazione cambiata (per esempio "Potenza media (W)" della spinta, ora "Potenza media di spinta (W)"), aggiornare il test all'intestazione del catalogo.

- [ ] **Step 5: Commit**

```bash
git add src/ErgoSpeed.Reports tests
git commit -m "Excel e CSV con tutte le metriche dell'elenco e le stime dal profilo"
```

---

### Task 6: PDF della sessione con le colonne principali e il glossario dall'elenco

**Files:**
- Modify: `src/ErgoSpeed.Reports/PdfSessione.cs`
- Test: `tests/ErgoSpeed.Tests/PdfSessioneTest.cs`

**Interfaces:**
- Consumes: `CatalogoMetriche.Principali` (Task 3), `SerieReport.Contesti` (Task 5).

- [ ] **Step 1: Test che fallisce**

```csharp
[Fact]
public void Colonne_NumeroPiuPrincipaliDellElenco()
{
    Assert.Equal(["N°", .. CatalogoMetriche.Principali.Select(m => m.Intestazione)], PdfSessione.Colonne);
}
```

(`using ErgoSpeed.Analysis.Metriche;` in testa al file).

- [ ] **Step 2: Eseguirlo per vederlo fallire**

Run: `dotnet test --filter PdfSessioneTest`
Expected: errore di compilazione (`PdfSessione.Colonne` non è pubblico o non esiste con questo nome) o FAIL sul contenuto

- [ ] **Step 3: Implementare**

In `PdfSessione.cs`:
- l'array delle intestazioni della tabella (oggi privato, con 13 voci) diventa
  `public static IReadOnlyList<string> Colonne { get; } = ["N°", .. CatalogoMetriche.Principali.Select(m => m.Intestazione)];`
- le celle di ogni riga: `[$"{numero}", .. CatalogoMetriche.Principali.Select(m => Num(m.Valore!(contesto), m.Formato))]`, con `contesto = serie.Contesti[i]`; la riga esclusa resta in grigio come oggi e la cella della perdita mostra "esclusa" come oggi (cercare dove viene scritta e mantenerlo per la colonna con Id `perdita`).
- il glossario (`Termini`) diventa `CatalogoMetriche.Principali.Select(m => (m.Intestazione, m.Spiegazione)).ToList()`; nella sezione profilo resta `SezioneProfilo.Termini`.
- se con 16 colonne il carattere della tabella non basta, ridurre a 7,5 pt solo questa tabella (in `StilePdf.Tabella` aggiungere un parametro facoltativo `float dimensione = 9` o quello che c'è oggi).

- [ ] **Step 4: Test e verifica visiva**

Run: `dotnet test --filter PdfSessioneTest`
Expected: PASS

Generare il PDF di una sessione reale, convertirlo in PNG con `pdfpng.ps1` (scratchpad) e controllare che le 16 colonne stiano nella pagina orizzontale senza testo tagliato.

- [ ] **Step 5: Commit**

```bash
git add src/ErgoSpeed.Reports tests
git commit -m "PDF della sessione: colonne principali e glossario dall'elenco delle metriche"
```

---

### Task 7: Storico con gruppi di colonne nascondibili

**Files:**
- Modify: `src/ErgoSpeed.App/ViewModels/StoricoViewModel.cs` (CRLF)
- Modify: `src/ErgoSpeed.App/Views/StoricoView.xaml`, `src/ErgoSpeed.App/Views/StoricoView.xaml.cs` (CRLF)
- Create: `src/ErgoSpeed.Reports/GruppiColonne.cs`
- Test: `tests/ErgoSpeed.Tests/GruppiColonneTest.cs`

**Interfaces:**
- Consumes: `CatalogoMetriche`, `ContestiMetriche.DellaSerie` (Task 3, 5); `Archivio.LeggiImpostazione(string)`, `Archivio.ScriviImpostazione(string, string)` (esistenti, pubblici).
- Produces:
  - `GruppiColonne.Predefiniti : IReadOnlySet<GruppoMetrica>` = {Velocita, Spinta, Ripetizione, Stime}; `GruppiColonne.Leggi(string? testo) : IReadOnlySet<GruppoMetrica>`; `GruppiColonne.Scrivi(IEnumerable<GruppoMetrica>) : string` — in `src/ErgoSpeed.Reports/GruppiColonne.cs` (Reports è già referenziato da App e dai test).
  - chiave d'impostazione `"Storico.GruppiVisibili"`.
  - `RigaRipetizioneStorico(RipetizioneArchiviata r, ContestoMetrica c)` con `IReadOnlyDictionary<string, string> Testi` (Id → testo formattato) e le proprietà di oggi `Numero`, `Misure`, `Perdita`, `Colore`.
  - `StoricoViewModel.Gruppi : IReadOnlyList<GruppoVisibile>` dove `GruppoVisibile : ObservableObject` ha `GruppoMetrica Gruppo`, `string Nome`, `[ObservableProperty] bool Visibile`.

- [ ] **Step 1: Test della logica di memoria dei gruppi (che fallisce)**

```csharp
using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Reports;

namespace ErgoSpeed.Tests;

public sealed class GruppiColonneTest
{
    [Fact]
    public void Leggi_VuotoOIllegibile_Predefiniti()
    {
        Assert.Equal(GruppiColonne.Predefiniti, GruppiColonne.Leggi(null));
        Assert.Equal(GruppiColonne.Predefiniti, GruppiColonne.Leggi("niente;di;buono"));
    }

    [Fact]
    public void ScriviELeggi_AndataERitorno_ProfiliMaiTraIGruppi()
    {
        var scelti = new[] { GruppoMetrica.Forza, GruppoMetrica.Velocita };

        var letti = GruppiColonne.Leggi(GruppiColonne.Scrivi(scelti));

        Assert.True(letti.SetEquals(scelti));
        Assert.DoesNotContain(GruppoMetrica.Profili, GruppiColonne.Tutti);
    }

    [Fact]
    public void Leggi_NessunGruppo_RestaNessuno() =>
        Assert.Empty(GruppiColonne.Leggi(GruppiColonne.Scrivi([])));
}
```

Run: `dotnet test --filter GruppiColonneTest`
Expected: errore di compilazione

- [ ] **Step 2: Implementare `GruppiColonne`**

```csharp
using ErgoSpeed.Analysis.Metriche;

namespace ErgoSpeed.Reports;

/// <summary>Gruppi di colonne visibili nella tabella delle ripetizioni dello Storico, salvati come testo.</summary>
public static class GruppiColonne
{
    public const string Chiave = "Storico.GruppiVisibili";
    private const string Nessuno = "nessuno";

    public static IReadOnlyList<GruppoMetrica> Tutti { get; } =
        Enum.GetValues<GruppoMetrica>().Where(g => g != GruppoMetrica.Profili).ToList();

    public static IReadOnlySet<GruppoMetrica> Predefiniti { get; } =
        new HashSet<GruppoMetrica> { GruppoMetrica.Velocita, GruppoMetrica.Spinta, GruppoMetrica.Ripetizione, GruppoMetrica.Stime };

    public static IReadOnlySet<GruppoMetrica> Leggi(string? testo)
    {
        if (testo == Nessuno) return new HashSet<GruppoMetrica>();
        var letti = (testo ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => Enum.TryParse<GruppoMetrica>(p, out var g) && Tutti.Contains(g) ? g : (GruppoMetrica?)null)
            .OfType<GruppoMetrica>().ToHashSet();
        return letti.Count == 0 ? Predefiniti : letti;
    }

    public static string Scrivi(IEnumerable<GruppoMetrica> gruppi)
    {
        var elenco = gruppi.Distinct().Select(g => g.ToString()).ToList();
        return elenco.Count == 0 ? Nessuno : string.Join(';', elenco);
    }
}
```

Run: `dotnet test --filter GruppiColonneTest`
Expected: PASS (3 test)

- [ ] **Step 3: Righe e gruppi nel ViewModel**

In `StoricoViewModel.cs`:

```csharp
public sealed class RigaRipetizioneStorico(RipetizioneArchiviata r, ContestoMetrica c)
{
    public int Numero => r.Misure.Numero;
    public Ripetizione Misure => r.Misure;
    public IReadOnlyDictionary<string, string> Testi { get; } = CatalogoMetriche.DiRipetizione
        .ToDictionary(m => m.Id, m => Formato.Num(m.Valore!(c), m.Formato));
    public string Perdita => r.Esclusa ? "esclusa" : Testi["perdita"] is var p && p != "–" ? p + "%" : "";
    public Brush Colore => r.Esclusa ? Colori.TestoSecondario : Colori.Testo;
}

public sealed partial class GruppoVisibile(GruppoMetrica gruppo, bool visibile) : ObservableObject
{
    public GruppoMetrica Gruppo => gruppo;
    public string Nome => CatalogoMetriche.NomeGruppo(gruppo);
    [ObservableProperty] private bool _visibile = visibile;
}
```

Nel ViewModel:
- `public IReadOnlyList<GruppoVisibile> Gruppi { get; }` creato nel costruttore da `GruppiColonne.Tutti` e `GruppiColonne.Leggi(_servizi.Archivio.LeggiImpostazione(GruppiColonne.Chiave))` (dentro `try`/`catch (SqliteException)` → predefiniti); a ogni `PropertyChanged` di un gruppo scrivere `ScriviImpostazione(GruppiColonne.Chiave, GruppiColonne.Scrivi(Gruppi.Where(g => g.Visibile).Select(g => g.Gruppo)))` (errori dell'archivio mostrati con `Mostra`, non rilanciati).
- In `OnSerieSelezionataChanged`:

```csharp
var serie = _servizi.Archivio.LeggiSerie(value.Id);
var sessione = SessioneSelezionata?.Dati;
var esercizio = _servizi.Archivio.Esercizi().FirstOrDefault(e => e.Id == serie.EsercizioId);
var profilo = sessione is null ? null : _servizi.Archivio.UltimoProfilo(sessione.AtletaId, serie.EsercizioId)?.CaricoVelocita;
var contesti = ContestiMetriche.DellaSerie(serie, sessione?.MassaCorporeaKg ?? double.NaN, profilo, esercizio?.MvtMs ?? double.NaN);
for (int i = 0; i < serie.Ripetizioni.Count; i++) Ripetizioni.Add(new RigaRipetizioneStorico(serie.Ripetizioni[i], contesti[i]));
```

`TestiEccentrica` resta usato dal dal vivo: non toccarlo.

- [ ] **Step 4: Colonne generate e caselle dei gruppi nella vista**

In `StoricoView.xaml`, nella `DataGrid` delle ripetizioni:
- tenere solo le colonne `N°` (Binding `Numero`) e `Perdita` (Binding `Perdita`), con `x:Name="ColonnaPerdita"` sulla seconda; togliere tutte le altre (comprese "Metrica" e "Potenza");
- aggiungere `x:Name="TabellaRipetizioni"` alla `DataGrid` e `HorizontalScrollBarVisibility="Auto"`;
- sopra la tabella:

```xml
<ItemsControl ItemsSource="{Binding Gruppi}" Margin="0,8,0,0">
    <ItemsControl.ItemsPanel>
        <ItemsPanelTemplate><WrapPanel /></ItemsPanelTemplate>
    </ItemsControl.ItemsPanel>
    <ItemsControl.ItemTemplate>
        <DataTemplate>
            <CheckBox Content="{Binding Nome}" IsChecked="{Binding Visibile}" Margin="0,0,14,4"
                      Foreground="{StaticResource Testo}" />
        </DataTemplate>
    </ItemsControl.ItemTemplate>
</ItemsControl>
```

In `StoricoView.xaml.cs`, nel costruttore dopo `InitializeComponent()`:

```csharp
int posizione = 1; // dopo "N°"
foreach (var m in CatalogoMetriche.DiRipetizione.Where(m => m.Id != "perdita"))
{
    TabellaRipetizioni.Columns.Insert(posizione++, new DataGridTextColumn
    {
        Header = m.Intestazione,
        Binding = new System.Windows.Data.Binding($"Testi[{m.Id}]"),
        Visibility = Visibility.Collapsed,
    });
    _colonne.Add((TabellaRipetizioni.Columns[posizione - 1], m.Gruppo));
}
```

con il campo `private readonly List<(DataGridColumn Colonna, GruppoMetrica Gruppo)> _colonne = [];` e la colonna `ColonnaPerdita` aggiunta a `_colonne` con gruppo `Ripetizione`. In `Attacca` (dove si collega `SelezioneCambiata`) iscriversi a `PropertyChanged` di ogni `GruppoVisibile` di `_vm.Gruppi` (e disiscriversi quando si stacca) e chiamare `AggiornaColonne()`:

```csharp
private void AggiornaColonne()
{
    if (_vm is null) return;
    var visibili = _vm.Gruppi.Where(g => g.Visibile).Select(g => g.Gruppo).ToHashSet();
    foreach (var (colonna, gruppo) in _colonne)
        colonna.Visibility = visibili.Contains(gruppo) ? Visibility.Visible : Visibility.Collapsed;
}
```

- [ ] **Step 5: Build, test e verifica visiva**

Run: `dotnet build` (con `-o` in una cartella temporanea se l'App aperta blocca `bin`) poi `dotnet test`
Expected: 0 avvisi; suite verde

Avviare l'App, aprire una sessione nello Storico, scegliere una serie: controllare che la colonna "Metrica" non ci sia, che "Potenza media di spinta (W)" ci sia, che spuntare "Forza" mostri le colonne della forza e che dopo la chiusura e la riapertura dell'App la scelta sia rimasta. Screenshot con `foto.ps1`/`fumo4.ps1` dello scratchpad.

- [ ] **Step 6: Commit**

```bash
git add src tests
git commit -m "Storico: colonne dall'elenco delle metriche con gruppi nascondibili"
```

---

### Task 8: Guida alle metriche e "Salva in PDF"

**Files:**
- Create: `src/ErgoSpeed.Reports/PdfGuida.cs`
- Create: `src/ErgoSpeed.App/ViewModels/GuidaViewModel.cs`, `src/ErgoSpeed.App/Views/GuidaView.xaml`, `src/ErgoSpeed.App/Views/GuidaView.xaml.cs` (CRLF)
- Modify: `src/ErgoSpeed.App/ViewModels/MainViewModel.cs`, `src/ErgoSpeed.App/MainWindow.xaml` (CRLF)
- Modify: `docs/specifiche/2026-12-07-ergospeed-next-design.md` (frase sulla forza in discesa)
- Test: `tests/ErgoSpeed.Tests/PdfGuidaTest.cs`

**Interfaces:**
- Consumes: `CatalogoMetriche.Tutte`, `.Cerca`, `.NomeGruppo` (Task 3); `Esportazione.Salva`, `Esportazione.FiltroPdf` (App, esistenti).
- Produces: `PdfGuida.Crea(IEnumerable<DefinizioneMetrica> metriche) : byte[]`, `PdfGuida.Salva(IEnumerable<DefinizioneMetrica>, string percorso)`; sezione di menu "Guida alle metriche" dopo "Impostazioni".

- [ ] **Step 1: Test del PDF (che fallisce)**

```csharp
using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Reports;

namespace ErgoSpeed.Tests;

public sealed class PdfGuidaTest
{
    private static void AssertPdf(byte[] pdf) => Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));

    [Fact]
    public void TutteLeMetriche_Pdf() => AssertPdf(PdfGuida.Crea(CatalogoMetriche.Tutte));

    [Fact]
    public void RicercaSenzaRisultati_PdfConAvviso() => AssertPdf(PdfGuida.Crea([]));
}
```

Run: `dotnet test --filter PdfGuidaTest`
Expected: errore di compilazione

- [ ] **Step 2: Implementare `PdfGuida`**

```csharp
using ErgoSpeed.Analysis.Metriche;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ErgoSpeed.Reports;

/// <summary>Guida alle metriche stampabile (§13 punto 6), divisa per gruppo.</summary>
public static class PdfGuida
{
    public static byte[] Crea(IEnumerable<DefinizioneMetrica> metriche)
    {
        Licenza.Imposta();
        var gruppi = metriche.GroupBy(m => m.Gruppo).OrderBy(g => g.Key).ToList();
        return Document.Create(documento => documento.Page(pagina =>
        {
            StilePdf.Pagina(pagina, PageSizes.A4);
            pagina.Header().Text("Guida alle metriche di ErgoSpeed Next").FontSize(20).SemiBold();
            pagina.Content().PaddingVertical(8).Column(colonna =>
            {
                colonna.Spacing(8);
                if (gruppi.Count == 0) colonna.Item().Text("Nessuna metrica corrisponde alla ricerca.");
                foreach (var g in gruppi)
                {
                    colonna.Item().PaddingTop(6).Text(CatalogoMetriche.NomeGruppo(g.Key)).Style(StilePdf.Titolo);
                    foreach (var m in g)
                    {
                        colonna.Item().EnsureSpace(70).Column(c =>
                        {
                            c.Item().Text(m.Intestazione).Style(StilePdf.Sottotitolo);
                            c.Item().Text(m.Spiegazione);
                            c.Item().Text(t => { t.Span("Come si calcola: ").SemiBold(); t.Span(m.Formula); });
                            c.Item().Text(t => { t.Span("Come leggerla: ").SemiBold(); t.Span(m.ComeLeggere); });
                            c.Item().Text($"Dove compare: {m.DoveCompare}").FontColor(Colors.Grey.Darken1);
                            if (m.Affidabilita is { } a) c.Item().Text($"Affidabilità: {a}").FontColor(Colors.Orange.Darken2);
                        });
                    }
                }
            });
            StilePdf.PiePagina(pagina);
        })).GeneratePdf();
    }

    public static void Salva(IEnumerable<DefinizioneMetrica> metriche, string percorso) =>
        File.WriteAllBytes(percorso, Crea(metriche));
}
```

Run: `dotnet test --filter PdfGuidaTest`
Expected: PASS (2 test)

- [ ] **Step 3: ViewModel e vista della guida**

`GuidaViewModel.cs`:

```csharp
using System.Collections.ObjectModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Reports;

namespace ErgoSpeed.App.ViewModels;

public sealed record GruppoGuida(string Nome, IReadOnlyList<DefinizioneMetrica> Metriche);

public sealed partial class GuidaViewModel : ObservableObject
{
    [ObservableProperty] private string _ricerca = "";
    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio = Colori.TestoSecondario;

    public ObservableCollection<GruppoGuida> Gruppi { get; } = [];

    public GuidaViewModel() => Filtra();

    partial void OnRicercaChanged(string value) => Filtra();

    private IReadOnlyList<DefinizioneMetrica> Trovate => CatalogoMetriche.Cerca(Ricerca).ToList();

    private void Filtra()
    {
        Gruppi.Clear();
        foreach (var g in Trovate.GroupBy(m => m.Gruppo).OrderBy(g => g.Key))
            Gruppi.Add(new GruppoGuida(CatalogoMetriche.NomeGruppo(g.Key), g.ToList()));
        Messaggio = Gruppi.Count == 0 ? "Nessuna metrica corrisponde alla ricerca." : "";
    }

    [RelayCommand]
    private void SalvaPdf()
    {
        var metriche = Trovate;
        var esito = Esportazione.Salva("Guida alle metriche", Esportazione.FiltroPdf, "Guida alle metriche.pdf",
            percorso => PdfGuida.Salva(metriche, percorso), apri: true);
        if (esito is { } e) { Messaggio = e.Testo; ColoreMessaggio = e.Errore ? Colori.Rosso : Colori.TestoSecondario; }
    }
}
```

`GuidaView.xaml` (stile delle altre schermate: titolo grande, colori dal `Tema.xaml`):

```xml
<UserControl x:Class="ErgoSpeed.App.Views.GuidaView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
    <DockPanel Margin="24">
        <TextBlock DockPanel.Dock="Top" Text="Guida alle metriche" FontSize="32" FontWeight="SemiBold"
                   Foreground="{StaticResource Testo}" />
        <DockPanel DockPanel.Dock="Top" Margin="0,12,0,8">
            <Button DockPanel.Dock="Right" Content="Salva in PDF" Command="{Binding SalvaPdfCommand}" Margin="8,0,0,0" />
            <TextBox Text="{Binding Ricerca, UpdateSourceTrigger=PropertyChanged}" FontSize="18" MinHeight="40"
                     VerticalContentAlignment="Center" ToolTip="Cerca per nome, unità o spiegazione" />
        </DockPanel>
        <TextBlock DockPanel.Dock="Bottom" Text="{Binding Messaggio}" Foreground="{Binding ColoreMessaggio}" FontSize="16" />
        <ScrollViewer VerticalScrollBarVisibility="Auto">
            <ItemsControl ItemsSource="{Binding Gruppi}">
                <ItemsControl.ItemTemplate>
                    <DataTemplate>
                        <StackPanel Margin="0,12,0,0">
                            <TextBlock Text="{Binding Nome}" FontSize="22" FontWeight="SemiBold" Foreground="{StaticResource Accento}" />
                            <ItemsControl ItemsSource="{Binding Metriche}">
                                <ItemsControl.ItemTemplate>
                                    <DataTemplate>
                                        <Border Background="{StaticResource Pannello}" CornerRadius="6" Padding="12,8" Margin="0,6,0,0">
                                            <StackPanel>
                                                <TextBlock Text="{Binding Intestazione}" FontSize="17" FontWeight="SemiBold"
                                                           Foreground="{StaticResource Testo}" />
                                                <TextBlock Text="{Binding Spiegazione}" TextWrapping="Wrap" Foreground="{StaticResource Testo}" />
                                                <TextBlock TextWrapping="Wrap" Foreground="{StaticResource TestoSecondario}">
                                                    <Run Text="Come si calcola: " FontWeight="SemiBold" /><Run Text="{Binding Formula, Mode=OneWay}" />
                                                </TextBlock>
                                                <TextBlock TextWrapping="Wrap" Foreground="{StaticResource TestoSecondario}">
                                                    <Run Text="Come leggerla: " FontWeight="SemiBold" /><Run Text="{Binding ComeLeggere, Mode=OneWay}" />
                                                </TextBlock>
                                                <TextBlock Text="{Binding DoveCompare, StringFormat=Dove compare: {0}}"
                                                           Foreground="{StaticResource TestoSecondario}" />
                                                <TextBlock Text="{Binding Affidabilita, StringFormat=Affidabilità: {0}}" TextWrapping="Wrap"
                                                           Foreground="{StaticResource Giallo}" />
                                            </StackPanel>
                                        </Border>
                                    </DataTemplate>
                                </ItemsControl.ItemTemplate>
                            </ItemsControl>
                        </StackPanel>
                    </DataTemplate>
                </ItemsControl.ItemTemplate>
            </ItemsControl>
        </ScrollViewer>
    </DockPanel>
</UserControl>
```

Il `TextBlock` dell'affidabilità con valore null mostra una riga vuota: aggiungere un `Style` con `DataTrigger` `Binding Affidabilita` `Value="{x:Null}"` → `Visibility Collapsed`.

`GuidaView.xaml.cs`: solo il costruttore con `InitializeComponent();` (come le altre viste senza grafici).

Verificare i nomi delle risorse in `Tema.xaml` (Testo, TestoSecondario, Pannello, Accento, Giallo) e la grandezza del titolo nelle altre viste; allinearsi a quelle.

- [ ] **Step 4: Voce di menu**

In `MainViewModel.cs`, dopo `new Sezione("Impostazioni", Impostazioni),` aggiungere `new Sezione("Guida alle metriche", new GuidaViewModel()),`.
In `MainWindow.xaml`, tra le `DataTemplate`:

```xml
<DataTemplate DataType="{x:Type vm:GuidaViewModel}">
    <views:GuidaView />
</DataTemplate>
```

(usare lo stesso prefisso dei template vicini per le viste).

- [ ] **Step 5: Correggere la spec sulla forza in discesa**

In `docs/specifiche/2026-12-07-ergospeed-next-design.md` §8, nelle "Definizioni comuni", sostituire la riga della forza con:
`- **Forza:** `F = m · (a + g)`, con `a` nel verso della salita anche durante la discesa: è la forza con cui l'atleta sostiene il carico.`

- [ ] **Step 6: Build, test, verifica visiva**

Run: `dotnet build` poi `dotnet test`
Expected: 0 avvisi; suite verde

Avviare l'App, aprire "Guida alle metriche": controllare i gruppi nell'ordine della spec, la ricerca ("rfd", "velocita" senza accento, una parola che non c'è → messaggio), e "Salva in PDF" (convertire il PDF in PNG con `pdfpng.ps1` e guardarne due pagine).

- [ ] **Step 7: Commit**

```bash
git add src docs tests
git commit -m "Guida alle metriche con ricerca e Salva in PDF"
```
