# ErgoSpeed Next — Piano 6: fase eccentrica, curve della potenza, confronto tra due sessioni

> **Per chi esegue (agenti):** SKILL RICHIESTA: superpowers:subagent-driven-development (consigliata) oppure superpowers:executing-plans per eseguire il piano un task alla volta. I passi usano le caselle (`- [ ]`) per tenere traccia dell'avanzamento.

**Obiettivo:** l'allenatore vede la fase eccentrica di ogni ripetizione, le curve della potenza dell'atleta e il confronto tra due sessioni.
- **Fase eccentrica:** nell'allenamento dal vivo (la discesa dell'ultima ripetizione sotto il numero grande), nelle tabelle delle ripetizioni (dal vivo e nello storico) e nel grafico a barre dello storico, accanto alla concentrica.
- **Curve della potenza:** nella schermata Profili, carico-potenza e potenza-velocità.
- **Confronto tra due sessioni:** dello stesso atleta, per esercizio e carico.

**Perché due piani invece di uno:** report PDF ed Excel, CSV e installer passano al **piano 7**. Lì le nuove colonne eccentriche e le curve della potenza entrano direttamente nei report. Così ognuno dei due piani si collauda da solo, e questo non aggiunge librerie nuove.

**Architettura:**
- **`ErgoSpeed.Analysis`:**
  - `CurvePotenza` ricava le due curve dal profilo forza-velocità salvato (piano 5), senza nuovi dati nel database;
  - `MisureEccentriche` calcola il rapporto tra i tempi e la velocità eccentrica media.
- **`ErgoSpeed.Live`:** `ConfrontoSessioni` legge due sessioni dall'archivio e le affianca carico per carico.
- **`ErgoSpeed.App`:** colonne e testi eccentrici, grafici della potenza, finestra di confronto.
- **Database:** nessuna migrazione. Le misure eccentriche sono già salvate per ogni ripetizione dal piano 3.

**Tecnologie:** .NET 10, WPF, CommunityToolkit.Mvvm 8.4.2, ScottPlot.WPF 5.1.59, xUnit. Nessun pacchetto nuovo.

**Documenti di riferimento:** specifica `docs/specifiche/2026-12-07-ergospeed-next-design.md`. Le aggiunte dell'8 dicembre 2026 sono in §8 ("Fase eccentrica"), §11 ("Curve della potenza"), §13 punto 4 ("Confronto tra due sessioni") e §16.

Tutti i comandi si eseguono da `C:\Users\matte\Desktop\Spinitalia\ErgoSpeedNext`, sul branch `piano-6` creato da `main`.

## Vincoli globali

- **L'originale non si tocca.** Mai scrivere, spostare o cancellare nella cartella `C:\Users\matte\Desktop\Spinitalia\ergospeed_2023`.
- **Piattaforma:** .NET 10, Windows 10/11 a 64 bit, offline. `TreatWarningsAsErrors` resta attivo.
- **Database:** nessuna modifica allo schema in questo piano.
- **Regole della specifica da rispettare alla lettera:**
  - **potenza-velocità:** `P(v) = F0·v − (F0/V0)·v²` da 0 a V0, con il massimo Pmax a V0/2 (§11);
  - **carico-potenza:** velocità prevista dalla retta carico-velocità dei punti del profilo forza-velocità, forza prevista a quella velocità, `P = F(v)·v`. Il massimo cade al carico ottimale già calcolato nel piano 1;
  - **punti misurati:** forza media propulsiva × MPV della ripetizione usata per ogni carico;
  - **fase eccentrica:** durata, velocità media, velocità di picco e rapporto tra durata eccentrica e concentrica. Senza fase eccentrica si mostra "–" (§8);
  - **confronto:** stesso atleta, un esercizio alla volta. Per ogni carico: la migliore della metrica principale in ciascuna sessione, la differenza in m/s e in %, e la velocità media eccentrica (§13.4).
- **Interfaccia:**
  - testi in italiano e tema scuro;
  - pulsanti principali alti almeno 48 px;
  - velocità in m/s con 2 decimali;
  - un valore che manca (NaN) si mostra come "–";
  - nei `DataGrid` con uno stile di riga basato su `DataGridRow` va messo `Background` trasparente.
- **Thread grafico:** gli eventi che arrivano da altri thread si passano con `Dispatcher.InvokeAsync`, mai con `Invoke`.
- **Fine riga dei file:** i file `.cs` di Analysis, Live e dei test sono LF, quelli di App sono CRLF. Dopo le modifiche fatte con uno script controllare con `git diff --stat` che compaiano solo le righe cambiate.
- **Commit:** ogni messaggio di commit termina con la riga `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Cosa controllare in revisione

1. **Ripetizione senza fase eccentrica:**
   - l'ultima ripetizione di un esercizio che inizia con la concentrica (stacco, salti);
   - una serie importata da un riepilogo.

   Tabelle, riga sotto il numero grande, barre e confronto mostrano "–" o nessuna barra, senza crash. Dal vivo l'eccentrica arriva dopo la concentrica e la riga si aggiorna. Test nei Task 1 e 2; prova manuale nel Task 6.
2. **Serie importate da un riepilogo nel confronto** (MPV mancante): con la metrica MPV i valori sono "–", con la velocità media ci sono. Nessun crash. Test nel Task 2.
3. **Profilo forza-velocità con retta carico-velocità che non scende**, oppure profilo senza forza-velocità: le curve della potenza restano vuote, senza crash. Test nel Task 1.
4. **Confronto con un esercizio presente in una sola delle due sessioni:** la colonna dell'altra sessione mostra "–". Test nel Task 2.
5. **Confronto tra sessioni di atleti diversi:** l'elenco propone solo sessioni dello stesso atleta. Se ci si arriva comunque, c'è un messaggio chiaro e nessun dato mescolato. Test nel Task 2.

---

## Struttura dei file

```
src/ErgoSpeed.Analysis/Profili/CurvePotenza.cs              curve carico-potenza e potenza-velocità, punti misurati
src/ErgoSpeed.Analysis/Ripetizioni/MisureEccentriche.cs     rapporto tra i tempi, velocità eccentrica media
src/ErgoSpeed.Live/ConfrontoSessioni.cs                     confronto tra due sessioni per esercizio e carico
src/ErgoSpeed.App/TestiEccentrica.cs                        testi delle misure eccentriche per tabelle e riga dal vivo
src/ErgoSpeed.App/ViewModels/LiveViewModel.cs, Views/LiveView.xaml          (modifica) colonne e riga della discesa
src/ErgoSpeed.App/ViewModels/StoricoViewModel.cs, Views/StoricoView.xaml(.cs) (modifica) colonne, barre eccentriche, pulsante Confronta
src/ErgoSpeed.App/Views/ProfiliView.xaml(.cs)                (modifica) grafici della potenza
src/ErgoSpeed.App/ViewModels/ConfrontoViewModel.cs, Views/ConfrontoWindow.xaml(.cs)  finestra di confronto
tests/ErgoSpeed.Tests/CurvePotenzaTest.cs, MisureEccentricheTest.cs, ConfrontoSessioniTest.cs
docs/collaudi/2026-12-collaudo-piano-6.md
```

---

### Task 1: `ErgoSpeed.Analysis`: curve della potenza e misure eccentriche

**File:**
- Creare: `src/ErgoSpeed.Analysis/Profili/CurvePotenza.cs`, `src/ErgoSpeed.Analysis/Ripetizioni/MisureEccentriche.cs`.
- Test: `tests/ErgoSpeed.Tests/CurvePotenzaTest.cs`, `tests/ErgoSpeed.Tests/MisureEccentricheTest.cs`.

**Interfacce:**
- Usa (piani 1 e 5): `ProfiloForzaVelocita(F0N, V0Ms, PmaxW, Sfv, R2, MassaCorporeaKg, CaricoOttimaleKg, Punti)`, `PuntoForzaVelocita(CaricoKg, ForzaN, VelocitaMs)`, `CalcoloProfili.ForzaVelocita`, `Regressione.Lineare(x, y) → RisultatoRegressione(Intercetta, Pendenza, R2)`, `Ripetizione(Numero, Concentrica, Propulsiva, Eccentrica?)`, `MisureFase`, `MisurePropulsive`.
- Produce:
  - namespace `ErgoSpeed.Analysis.Profili`:
    - `record PuntoPotenza(double X, double PotenzaW)`;
    - `record PuntoPotenzaMisurato(double CaricoKg, double VelocitaMs, double PotenzaW)`;
    - `static class CurvePotenza` con `PuntiCurva = 60` e i metodi:
      - `Potenza(ProfiloForzaVelocita, double velocitaMs) : double`;
      - `PotenzaVelocita(ProfiloForzaVelocita, int punti = PuntiCurva) : IReadOnlyList<PuntoPotenza>` (X = velocità in m/s);
      - `CaricoPotenza(ProfiloForzaVelocita, int punti = PuntiCurva) : IReadOnlyList<PuntoPotenza>` (X = carico in kg);
      - `PuntiMisurati(ProfiloForzaVelocita) : IReadOnlyList<PuntoPotenzaMisurato>`;
  - namespace `ErgoSpeed.Analysis.Ripetizioni`, `static class MisureEccentriche`:
    - `RapportoTempi(Ripetizione) : double`;
    - `VelocitaMedia(IEnumerable<Ripetizione>) : double`.
- **Regole:**
  - **potenza negativa** (fuori dall'intervallo 0–V0): vale 0;
  - **carico-potenza:** va da 0 kg al carico a cui la velocità prevista si annulla. È vuota se i punti sono meno di 2 o la retta carico-velocità non scende;
  - **rapporto tra i tempi:** NaN senza eccentrica o con durata concentrica nulla;
  - **velocità eccentrica media:** media delle velocità medie eccentriche finite; NaN se non ce n'è nessuna.

- [ ] **Passo 1: creare il branch e scrivere i test che devono fallire**

```powershell
git switch -c piano-6
```

`tests/ErgoSpeed.Tests/CurvePotenzaTest.cs`:

```csharp
using ErgoSpeed.Analysis.Profili;

namespace ErgoSpeed.Tests;

public class CurvePotenzaTest
{
    /// <summary>F = 2000 − 1000·v (F0 2000 N, V0 2 m/s, Pmax 1000 W); v = 1,3 − 0,005·carico; carico ottimale 60 kg.</summary>
    private static ProfiloForzaVelocita Profilo() =>
        CalcoloProfili.ForzaVelocita(new[] { (60.0, 1.0), (100, 0.8), (140, 0.6) }
            .Select(p => new PuntoForzaVelocita(p.Item1, 2000 - 1000 * p.Item2, p.Item2)), 80);

    [Fact]
    public void PotenzaVelocita_ParabolaDaZeroAV0ConMassimoPmaxAMeta()
    {
        var fv = Profilo();

        var curva = CurvePotenza.PotenzaVelocita(fv);

        Assert.Equal(CurvePotenza.PuntiCurva + 1, curva.Count);
        Assert.Equal((0.0, 0.0), (curva[0].X, curva[0].PotenzaW));
        Assert.Equal(2, curva[^1].X, 9);
        Assert.Equal(0, curva[^1].PotenzaW, 6);
        var massimo = curva.MaxBy(p => p.PotenzaW)!;
        Assert.Equal(1, massimo.X, 9);
        Assert.Equal(fv.PmaxW, massimo.PotenzaW, 6);
        Assert.Equal(960, CurvePotenza.Potenza(fv, 0.8), 6);
        Assert.Equal(0, CurvePotenza.Potenza(fv, 2.5));
    }

    [Fact]
    public void CaricoPotenza_MassimoAlCaricoOttimaleEFineQuandoLaVelocitaSiAnnulla()
    {
        var fv = Profilo();

        var curva = CurvePotenza.CaricoPotenza(fv, punti: 260);

        Assert.Equal(0, curva[0].X);
        Assert.Equal(260, curva[^1].X, 6);
        Assert.Equal(0, curva[^1].PotenzaW, 6);
        var massimo = curva.MaxBy(p => p.PotenzaW)!;
        Assert.Equal(fv.CaricoOttimaleKg, massimo.X, 6);
        Assert.Equal(fv.PmaxW, massimo.PotenzaW, 6);
        Assert.Equal(960, curva.Single(p => Math.Abs(p.X - 100) < 1e-9).PotenzaW, 6);
    }

    [Fact]
    public void PuntiMisurati_ForzaPerVelocitaDiOgniCarico()
    {
        var punti = CurvePotenza.PuntiMisurati(Profilo());

        Assert.Equal(new[] { 60.0, 100, 140 }, punti.Select(p => p.CaricoKg));
        Assert.Equal(new[] { 1000.0, 960, 840 }, punti.Select(p => Math.Round(p.PotenzaW, 6)));
        Assert.Equal(0.8, punti[1].VelocitaMs);
    }

    [Fact]
    public void RettaCaricoVelocitaCheNonScende_CurvaCaricoPotenzaVuota()
    {
        // stessa velocità a tutti i carichi: la forza scende con la velocità solo per costruzione dei punti
        var fv = new ProfiloForzaVelocita(2000, 2, 1000, -1000, 1, 80, double.NaN,
            [new PuntoForzaVelocita(60, 1000, 1.0), new PuntoForzaVelocita(100, 1000, 1.0), new PuntoForzaVelocita(140, 1000, 1.0)]);

        Assert.Empty(CurvePotenza.CaricoPotenza(fv));
        Assert.NotEmpty(CurvePotenza.PotenzaVelocita(fv));
    }
}
```

`tests/ErgoSpeed.Tests/MisureEccentricheTest.cs`:

```csharp
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Tests;

public class MisureEccentricheTest
{
    private static Ripetizione Rip(double durataConcentrica, double? durataEccentrica, double vEccentrica = 0.5) =>
        new(1,
            new MisureFase(VersoFase.Concentrica, 0, 500, durataConcentrica, 0.8, 1.4, 0.2, 300),
            new MisurePropulsive(0.4, 0.8, 0.85, 1200, 1000, 2000),
            durataEccentrica is { } d ? new MisureFase(VersoFase.Eccentrica, 0, 500, d, vEccentrica, 0.9, 0.5, 250) : null);

    [Fact]
    public void RapportoTempi_EccentricaDivisoConcentrica_NaNSenzaEccentrica()
    {
        Assert.Equal(2.5, MisureEccentriche.RapportoTempi(Rip(0.6, 1.5)), 9);
        Assert.True(double.IsNaN(MisureEccentriche.RapportoTempi(Rip(0.6, null))));
        Assert.True(double.IsNaN(MisureEccentriche.RapportoTempi(Rip(0, 1.5))));
    }

    [Fact]
    public void VelocitaMedia_SoloRipetizioniConEccentrica()
    {
        Assert.Equal(0.5, MisureEccentriche.VelocitaMedia([Rip(0.6, 1.2, 0.4), Rip(0.6, null), Rip(0.6, 1.0, 0.6)]), 9);
        Assert.True(double.IsNaN(MisureEccentriche.VelocitaMedia([Rip(0.6, null)])));
        Assert.True(double.IsNaN(MisureEccentriche.VelocitaMedia([])));
    }
}
```

- [ ] **Passo 2: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~CurvePotenzaTest|FullyQualifiedName~MisureEccentricheTest"`
Atteso: la compilazione fallisce, perché mancano `CurvePotenza`, `PuntoPotenza` e `MisureEccentriche`.

- [ ] **Passo 3: scrivere l'implementazione**

`src/ErgoSpeed.Analysis/Profili/CurvePotenza.cs`:

```csharp
namespace ErgoSpeed.Analysis.Profili;

/// <summary>Punto di una curva della potenza: X è la velocità (m/s) o il carico (kg).</summary>
public sealed record PuntoPotenza(double X, double PotenzaW);

/// <summary>Potenza misurata: forza media propulsiva × MPV della ripetizione usata per il carico.</summary>
public sealed record PuntoPotenzaMisurato(double CaricoKg, double VelocitaMs, double PotenzaW);

/// <summary>Curve della potenza ricavate dal profilo forza-velocità (§11, aggiunta dell'8 dicembre 2026).</summary>
public static class CurvePotenza
{
    public const int PuntiCurva = 60;

    /// <summary>P(v) = F0·v − (F0/V0)·v²; fuori da 0–V0 vale 0.</summary>
    public static double Potenza(ProfiloForzaVelocita fv, double velocitaMs) =>
        Math.Max(0, fv.F0N * velocitaMs - fv.F0N / fv.V0Ms * velocitaMs * velocitaMs);

    /// <summary>Potenza-velocità da 0 a V0, con il massimo Pmax a V0/2.</summary>
    public static IReadOnlyList<PuntoPotenza> PotenzaVelocita(ProfiloForzaVelocita fv, int punti = PuntiCurva) =>
        Enumerable.Range(0, punti + 1)
            .Select(k => fv.V0Ms * k / punti)
            .Select(v => new PuntoPotenza(v, Potenza(fv, v)))
            .ToList();

    /// <summary>
    /// Carico-potenza: velocità prevista dalla retta carico-velocità dei punti del profilo, P = F(v)·v. Da 0 kg al carico
    /// a cui la velocità si annulla; il massimo cade al carico ottimale. Vuota se la retta non scende.
    /// </summary>
    public static IReadOnlyList<PuntoPotenza> CaricoPotenza(ProfiloForzaVelocita fv, int punti = PuntiCurva)
    {
        if (fv.Punti.Count < 2) return [];
        var retta = Regressione.Lineare(fv.Punti.Select(p => p.CaricoKg).ToList(), fv.Punti.Select(p => p.VelocitaMs).ToList());
        if (!(retta.Pendenza < 0)) return [];
        double caricoMassimo = -retta.Intercetta / retta.Pendenza;
        if (!(caricoMassimo > 0)) return [];
        return Enumerable.Range(0, punti + 1)
            .Select(k => caricoMassimo * k / punti)
            .Select(c => new PuntoPotenza(c, Potenza(fv, retta.Intercetta + retta.Pendenza * c)))
            .ToList();
    }

    public static IReadOnlyList<PuntoPotenzaMisurato> PuntiMisurati(ProfiloForzaVelocita fv) =>
        fv.Punti.Select(p => new PuntoPotenzaMisurato(p.CaricoKg, p.VelocitaMs, p.ForzaN * p.VelocitaMs)).ToList();
}
```

`src/ErgoSpeed.Analysis/Ripetizioni/MisureEccentriche.cs`:

```csharp
namespace ErgoSpeed.Analysis.Ripetizioni;

/// <summary>Misure ricavate dalla fase eccentrica (§8, aggiunta dell'8 dicembre 2026).</summary>
public static class MisureEccentriche
{
    /// <summary>Durata eccentrica divisa per la durata concentrica; NaN senza eccentrica o con concentrica di durata nulla.</summary>
    public static double RapportoTempi(Ripetizione r) =>
        r.Eccentrica is { } e && r.Concentrica.DurataS > 0 ? e.DurataS / r.Concentrica.DurataS : double.NaN;

    /// <summary>Media delle velocità medie eccentriche disponibili; NaN se nessuna ripetizione ha l'eccentrica.</summary>
    public static double VelocitaMedia(IEnumerable<Ripetizione> ripetizioni)
    {
        var valori = ripetizioni.Select(r => r.Eccentrica?.VelocitaMediaMs ?? double.NaN).Where(double.IsFinite).ToList();
        return valori.Count > 0 ? valori.Average() : double.NaN;
    }
}
```

- [ ] **Passo 4: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~CurvePotenzaTest|FullyQualifiedName~MisureEccentricheTest"`, poi `dotnet test`.
Atteso: 6 test superati, suite completa verde, 0 avvisi.

- [ ] **Passo 5: commit**

```powershell
git add -A
git commit -m "Curve carico-potenza e potenza-velocità dal profilo forza-velocità; misure eccentriche" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 2: `ErgoSpeed.Live`: confronto tra due sessioni

**File:** creare `src/ErgoSpeed.Live/ConfrontoSessioni.cs`; test `tests/ErgoSpeed.Tests/ConfrontoSessioniTest.cs`.

**Interfacce:**
- Usa: `Archivio.LeggiSessione`, `SerieDellaSessione`, `LeggiSerie` (piani 4–5); `MisureEccentriche.VelocitaMedia` (Task 1).
- Produce (namespace `ErgoSpeed.Live`):
  - `record RigaConfronto(double CaricoKg, double MiglioreA, double MiglioreB, double EccentricaA, double EccentricaB)`, con le proprietà `DifferenzaMs` (B − A) e `DifferenzaPercento` (frazione su A). NaN dove manca un valore;
  - `record EsitoConfronto(RiepilogoSessione A, RiepilogoSessione B, MetricaPrincipale Metrica, IReadOnlyList<RigaConfronto> Righe)`;
  - `ConfrontoSessioni(Archivio).Calcola(long sessioneA, long sessioneB, long esercizioId, MetricaPrincipale metrica) : EsitoConfronto`.
- **Regole:**
  - **atleti:** le due sessioni devono essere dello stesso atleta, altrimenti `ArgumentException` "Si possono confrontare solo sessioni dello stesso atleta.";
  - **carichi:** quelli dell'esercizio presenti in almeno una delle due sessioni, arrotondati a 2 decimali, in ordine crescente;
  - **migliore:** valore più alto della metrica tra le ripetizioni non escluse di tutte le serie a quel carico, NaN se nessun valore è finito;
  - **eccentrica:** velocità media eccentrica delle stesse ripetizioni.

- [ ] **Passo 1: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/ConfrontoSessioniTest.cs`:

```csharp
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class ConfrontoSessioniTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();
    private readonly long _atleta;
    private readonly long _a;
    private readonly long _b;

    public ConfrontoSessioniTest()
    {
        _atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        _a = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 11, 1, 18, 0, 0), 80);
        _b = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 12, 1, 18, 0, 0), 80);
    }

    public void Dispose() => _db.Dispose();

    private long Squat => _db.Esercizio("Squat").Id;

    /// <summary>Ripetizione con MPV, velocità media concentrica e velocità media eccentrica (null = senza eccentrica).</summary>
    private static Ripetizione Rip(int n, double mpv, double vMedia = 0.7, double? vEccentrica = 0.5) =>
        new(n,
            new MisureFase(VersoFase.Concentrica, 0, 500, 0.6, vMedia, vMedia * 1.8, 0.2, 300),
            new MisurePropulsive(0.4, 0.8, mpv, 1200, 1000, 2000),
            vEccentrica is { } ve ? new MisureFase(VersoFase.Eccentrica, 0, 500, 1.2, ve, ve * 1.6, 0.5, 250) : null);

    private void Serie(long sessione, long esercizio, double carico, params (Ripetizione Rip, bool Esclusa)[] ripetizioni) =>
        _db.Archivio.SalvaSerie(new SerieDaSalvare(sessione, esercizio, carico, StatoSerie.Completa, "serie", 0.1,
            MetricaPrincipale.Mpv, [], ripetizioni.Select(r => new RipetizioneArchiviata(r.Rip, r.Esclusa, 0)).ToList()));

    [Fact]
    public void CarichiDiEntrambe_MiglioreEDifferenzaPerCarico()
    {
        Serie(_a, Squat, 100, (Rip(1, 0.70, vEccentrica: 0.4), false), (Rip(2, 0.75, vEccentrica: 0.6), false));
        Serie(_a, Squat, 120, (Rip(1, 0.55), false));
        Serie(_b, Squat, 100, (Rip(1, 0.80, vEccentrica: 0.45), false), (Rip(2, 0.95), true));
        Serie(_b, Squat, 140, (Rip(1, 0.45), false));

        var esito = new ConfrontoSessioni(_db.Archivio).Calcola(_a, _b, Squat, MetricaPrincipale.Mpv);

        Assert.Equal((_a, _b), (esito.A.Id, esito.B.Id));
        Assert.Equal(new[] { 100.0, 120, 140 }, esito.Righe.Select(r => r.CaricoKg));
        var cento = esito.Righe[0];
        Assert.Equal((0.75, 0.80), (cento.MiglioreA, cento.MiglioreB));
        Assert.Equal(0.05, cento.DifferenzaMs, 9);
        Assert.Equal(0.05 / 0.75, cento.DifferenzaPercento, 9);
        Assert.Equal(0.5, cento.EccentricaA, 9);
        Assert.Equal(0.45, cento.EccentricaB, 9);
        Assert.True(double.IsNaN(esito.Righe[1].MiglioreB));
        Assert.True(double.IsNaN(esito.Righe[1].DifferenzaMs));
        Assert.True(double.IsNaN(esito.Righe[2].MiglioreA));
    }

    [Fact]
    public void EsercizioSoloInUnaSessione_AltraColonnaVuota()
    {
        Serie(_a, Squat, 100, (Rip(1, 0.70), false));
        Serie(_b, _db.Esercizio("Panca piana").Id, 60, (Rip(1, 0.9), false));

        var esito = new ConfrontoSessioni(_db.Archivio).Calcola(_a, _b, Squat, MetricaPrincipale.Mpv);

        var riga = Assert.Single(esito.Righe);
        Assert.Equal(0.70, riga.MiglioreA);
        Assert.True(double.IsNaN(riga.MiglioreB));
        Assert.True(double.IsNaN(riga.EccentricaB));
    }

    [Fact]
    public void SerieSenzaMpvNeEccentrica_ConMpvVuoto_ConVelocitaMediaValori()
    {
        var senzaMpv = new Ripetizione(1, new MisureFase(VersoFase.Concentrica, 0, 500, 0.6, 0.66, 1.1, 0.2, 300),
            new MisurePropulsive(double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN), null);
        Serie(_a, Squat, 100, (senzaMpv, false));
        Serie(_b, Squat, 100, (Rip(1, 0.8, vMedia: 0.7), false));
        var confronto = new ConfrontoSessioni(_db.Archivio);

        var conMpv = confronto.Calcola(_a, _b, Squat, MetricaPrincipale.Mpv).Righe.Single();
        var conMedia = confronto.Calcola(_a, _b, Squat, MetricaPrincipale.VelocitaMedia).Righe.Single();

        Assert.True(double.IsNaN(conMpv.MiglioreA));
        Assert.True(double.IsNaN(conMpv.EccentricaA));
        Assert.Equal((0.66, 0.7), (conMedia.MiglioreA, conMedia.MiglioreB));
        Assert.Equal(0.04, conMedia.DifferenzaMs, 9);
    }

    [Fact]
    public void AtletiDiversi_Rifiutato()
    {
        long altro = _db.Archivio.CreaAtleta("Anna", "Bianchi");
        long sessioneAltro = _db.Archivio.CreaSessione(altro, new DateTime(2026, 12, 2), 60);

        var errore = Assert.Throws<ArgumentException>(
            () => new ConfrontoSessioni(_db.Archivio).Calcola(_a, sessioneAltro, Squat, MetricaPrincipale.Mpv));

        Assert.Contains("stesso atleta", errore.Message);
    }
}
```

- [ ] **Passo 2: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~ConfrontoSessioniTest"`
Atteso: la compilazione fallisce, perché mancano `ConfrontoSessioni` e `RigaConfronto`.

- [ ] **Passo 3: scrivere l'implementazione**

`src/ErgoSpeed.Live/ConfrontoSessioni.cs`:

```csharp
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;

namespace ErgoSpeed.Live;

/// <summary>Un carico nel confronto; NaN dove una sessione non ha valori.</summary>
public sealed record RigaConfronto(double CaricoKg, double MiglioreA, double MiglioreB, double EccentricaA, double EccentricaB)
{
    public double DifferenzaMs => MiglioreB - MiglioreA;

    /// <summary>Frazione rispetto ad A (0,05 = 5%).</summary>
    public double DifferenzaPercento => MiglioreA > 0 ? (MiglioreB - MiglioreA) / MiglioreA : double.NaN;
}

public sealed record EsitoConfronto(RiepilogoSessione A, RiepilogoSessione B, MetricaPrincipale Metrica,
    IReadOnlyList<RigaConfronto> Righe);

/// <summary>Confronto tra due sessioni dello stesso atleta, per esercizio e carico (§13.4, aggiunta dell'8 dicembre 2026).</summary>
public sealed class ConfrontoSessioni(Archivio archivio)
{
    public EsitoConfronto Calcola(long sessioneA, long sessioneB, long esercizioId, MetricaPrincipale metrica)
    {
        var a = archivio.LeggiSessione(sessioneA);
        var b = archivio.LeggiSessione(sessioneB);
        if (a.AtletaId != b.AtletaId)
            throw new ArgumentException("Si possono confrontare solo sessioni dello stesso atleta.");

        var perA = PerCarico(sessioneA, esercizioId, metrica);
        var perB = PerCarico(sessioneB, esercizioId, metrica);
        var righe = perA.Keys.Union(perB.Keys).Order()
            .Select(c =>
            {
                var (migliA, eccA) = perA.TryGetValue(c, out var va) ? va : (double.NaN, double.NaN);
                var (migliB, eccB) = perB.TryGetValue(c, out var vb) ? vb : (double.NaN, double.NaN);
                return new RigaConfronto(c, migliA, migliB, eccA, eccB);
            })
            .ToList();
        return new EsitoConfronto(a, b, metrica, righe);
    }

    /// <summary>Per ogni carico dell'esercizio: migliore della metrica e velocità eccentrica media delle ripetizioni valide.</summary>
    private Dictionary<double, (double Migliore, double Eccentrica)> PerCarico(long sessione, long esercizioId,
        MetricaPrincipale metrica)
    {
        var ripetizioniPerCarico = new Dictionary<double, List<Ripetizione>>();
        foreach (var riepilogo in archivio.SerieDellaSessione(sessione).Where(s => s.EsercizioId == esercizioId))
        {
            var serie = archivio.LeggiSerie(riepilogo.Id);
            double carico = Math.Round(serie.CaricoKg, 2);
            if (!ripetizioniPerCarico.TryGetValue(carico, out var elenco)) ripetizioniPerCarico[carico] = elenco = [];
            elenco.AddRange(serie.Ripetizioni.Where(r => !r.Esclusa).Select(r => r.Misure));
        }
        return ripetizioniPerCarico.ToDictionary(kv => kv.Key, kv =>
        {
            var valori = kv.Value.Select(r => r.Valore(metrica)).Where(double.IsFinite).ToList();
            return (valori.Count > 0 ? valori.Max() : double.NaN, MisureEccentriche.VelocitaMedia(kv.Value));
        });
    }
}
```

- [ ] **Passo 4: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~ConfrontoSessioniTest"`, poi `dotnet test`.
Atteso: 4 test superati, suite completa verde, 0 avvisi.

- [ ] **Passo 5: commit**

```powershell
git add -A
git commit -m "Confronto tra due sessioni dello stesso atleta per esercizio e carico" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 3: App: fase eccentrica in Allenamento e Storico

**File:**
- Creare: `src/ErgoSpeed.App/TestiEccentrica.cs`.
- Modificare: `ViewModels/LiveViewModel.cs`, `Views/LiveView.xaml`, `ViewModels/StoricoViewModel.cs`, `Views/StoricoView.xaml`, `Views/StoricoView.xaml.cs` (tutti in `src/ErgoSpeed.App`).

**Interfacce:**
- Usa: `MisureEccentriche.RapportoTempi` (Task 1); `Formato.Num`.
- Produce: `static class TestiEccentrica` (namespace `ErgoSpeed.App`) con `Durata`, `VelocitaMedia`, `VelocitaPicco`, `Rapporto` e `Discesa`, tutti su `Ripetizione`.
- **Comportamento:**
  - **Allenamento:**
    - sotto "Ripetizione N · MPV m/s" una riga "Discesa 1,24 s · 0,48 m/s" dell'ultima ripetizione valida, oppure "Discesa –" se la fase eccentrica non c'è ancora;
    - quando l'eccentrica arriva dopo (esercizi che iniziano con la concentrica), la riga si aggiorna con il prossimo `RipetizioniAggiornate`;
  - **tabelle delle ripetizioni** (Allenamento e Storico): quattro colonne in più, "Ecc. durata (s)", "Ecc. V media (m/s)", "Ecc. V picco (m/s)" e "Ecc./Conc.";
  - **barre dello Storico:** per ogni ripetizione la barra della metrica concentrica (blu) e accanto la velocità media eccentrica (arancione). Senza eccentrica non c'è la barra arancione; per le ripetizioni escluse entrambe le barre sono grigie. Il titolo spiega i colori.

- [ ] **Passo 1: scrivere il codice**

`src/ErgoSpeed.App/TestiEccentrica.cs`:

```csharp
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.App;

/// <summary>Misure della fase eccentrica come testo; "–" quando la fase manca (§8).</summary>
public static class TestiEccentrica
{
    public static string Durata(Ripetizione r) => Formato.Num(r.Eccentrica?.DurataS ?? double.NaN, "0.00");
    public static string VelocitaMedia(Ripetizione r) => Formato.Num(r.Eccentrica?.VelocitaMediaMs ?? double.NaN, "0.00");
    public static string VelocitaPicco(Ripetizione r) => Formato.Num(r.Eccentrica?.VelocitaPiccoMs ?? double.NaN, "0.00");
    public static string Rapporto(Ripetizione r) => Formato.Num(MisureEccentriche.RapportoTempi(r), "0.0");

    /// <summary>Riga sotto il numero grande dell'allenamento dal vivo.</summary>
    public static string Discesa(Ripetizione r) => r.Eccentrica is { } e
        ? $"Discesa {Formato.Num(e.DurataS, "0.00")} s · {Formato.Num(e.VelocitaMediaMs, "0.00")} m/s"
        : "Discesa –";
}
```

In `src/ErgoSpeed.App/ViewModels/LiveViewModel.cs`:

1. Nella classe `RigaRipetizione`, dopo `public string Potenza => ...;`, aggiungere:

```csharp
    public string EccDurata => TestiEccentrica.Durata(r.Misure);
    public string EccVelocitaMedia => TestiEccentrica.VelocitaMedia(r.Misure);
    public string EccVelocitaPicco => TestiEccentrica.VelocitaPicco(r.Misure);
    public string RapportoTempi => TestiEccentrica.Rapporto(r.Misure);
```

2. Dopo `[ObservableProperty] private string _dettaglioRipetizione = "";` aggiungere `[ObservableProperty] private string _discesaTesto = "";`.
3. In `MostraRipetizioni` sostituire `DettaglioRipetizione = PerditaTesto = RiferimentoTesto = "";` con `DettaglioRipetizione = DiscesaTesto = PerditaTesto = RiferimentoTesto = "";`.
4. Subito dopo la riga `DettaglioRipetizione = $"Ripetizione {ultima.Numero} · ...";` aggiungere `DiscesaTesto = TestiEccentrica.Discesa(ultima.Misure);`.

In `src/ErgoSpeed.App/Views/LiveView.xaml`:

1. Dopo il `TextBlock` con `Text="{Binding DettaglioRipetizione}"` (con il suo `Foreground`), aggiungere:

```xml
                    <TextBlock Text="{Binding DiscesaTesto}" FontSize="20" HorizontalAlignment="Center"
                               Foreground="{StaticResource TestoSuColore}" />
```

2. Nella tabella delle ripetizioni, dopo la colonna `Header="Potenza (W)"`, aggiungere:

```xml
                    <DataGridTextColumn Header="Ecc. durata (s)" Binding="{Binding EccDurata}" />
                    <DataGridTextColumn Header="Ecc. V media (m/s)" Binding="{Binding EccVelocitaMedia}" />
                    <DataGridTextColumn Header="Ecc. V picco (m/s)" Binding="{Binding EccVelocitaPicco}" />
                    <DataGridTextColumn Header="Ecc./Conc." Binding="{Binding RapportoTempi}" />
```

In `src/ErgoSpeed.App/ViewModels/StoricoViewModel.cs`, nella classe `RigaRipetizioneStorico`, dopo `public string Potenza => ...;`, aggiungere le stesse quattro proprietà:

```csharp
    public string EccDurata => TestiEccentrica.Durata(r.Misure);
    public string EccVelocitaMedia => TestiEccentrica.VelocitaMedia(r.Misure);
    public string EccVelocitaPicco => TestiEccentrica.VelocitaPicco(r.Misure);
    public string RapportoTempi => TestiEccentrica.Rapporto(r.Misure);
```

In `src/ErgoSpeed.App/Views/StoricoView.xaml`, nella tabella delle ripetizioni, dopo la colonna `Header="Potenza"`, aggiungere:

```xml
                        <DataGridTextColumn Header="Ecc. durata" Binding="{Binding EccDurata}" />
                        <DataGridTextColumn Header="Ecc. V media" Binding="{Binding EccVelocitaMedia}" />
                        <DataGridTextColumn Header="Ecc. V picco" Binding="{Binding EccVelocitaPicco}" />
                        <DataGridTextColumn Header="Ecc./Conc." Binding="{Binding RapportoTempi}" />
```

In `src/ErgoSpeed.App/Views/StoricoView.xaml.cs`:

1. dopo `private static readonly ScottPlot.Color Grigio = ...;` aggiungere `private static readonly ScottPlot.Color Arancione = ScottPlot.Color.FromHex("#F2994A");`;
2. nel costruttore sostituire `Stile(GraficoBarre.Plot, "Ripetizioni", "m/s");` con `Stile(GraficoBarre.Plot, "Ripetizioni: concentrica (blu) ed eccentrica (arancione)", "m/s");`;
3. in `Disegna` sostituire tutto il blocco `if (serie is not null && serie.Ripetizioni.Count > 0) { ... }` con:

```csharp
        if (serie is not null && serie.Ripetizioni.Count > 0)
        {
            var elenco = new List<ScottPlot.Bar>();
            double massimo = 0;
            for (int i = 0; i < serie.Ripetizioni.Count; i++)
            {
                var r = serie.Ripetizioni[i];
                double concentrica = r.Misure.Valore(serie.Metrica);
                double eccentrica = r.Misure.Eccentrica?.VelocitaMediaMs ?? double.NaN;
                if (double.IsFinite(concentrica))
                {
                    elenco.Add(new ScottPlot.Bar
                    {
                        Position = i + 1 - 0.2, Value = concentrica, Size = 0.38, FillColor = r.Esclusa ? Grigio : Accento,
                    });
                    massimo = Math.Max(massimo, concentrica);
                }
                if (double.IsFinite(eccentrica))
                {
                    elenco.Add(new ScottPlot.Bar
                    {
                        Position = i + 1 + 0.2, Value = eccentrica, Size = 0.38, FillColor = r.Esclusa ? Grigio : Arancione,
                    });
                    massimo = Math.Max(massimo, eccentrica);
                }
            }
            if (elenco.Count > 0) barre.Add.Bars(elenco);
            barre.Axes.SetLimits(0.4, serie.Ripetizioni.Count + 0.6, 0, massimo * 1.15 + 0.05);
            barre.Axes.Bottom.TickGenerator = LiveView.TacchePerRipetizione(serie.Ripetizioni.Count);
        }
```

Se in ScottPlot 5.1.59 `ScottPlot.Bar` non ha `Size` o `Add.Bars` non accetta un elenco di `Bar`, usare l'equivalente della libreria (la larghezza della barra) e annotare un Ruling.

- [ ] **Passo 2: compilare e provare**

Comandi: `dotnet build`, poi `dotnet test`. Atteso: 0 avvisi, suite verde. Avviare l'app con il simulatore e verificare che si apra e si chiuda. Le prove si fanno con l'utente nel Task 6.

- [ ] **Passo 3: commit**

```powershell
git add -A
git commit -m "Fase eccentrica in Allenamento (discesa sotto il numero grande, colonne) e nello Storico (colonne, barre)" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 4: App: grafici della potenza nella schermata Profili

**File:** modificare `src/ErgoSpeed.App/Views/ProfiliView.xaml` e `src/ErgoSpeed.App/Views/ProfiliView.xaml.cs`.

**Interfacce:**
- Usa: `CurvePotenza` (Task 1); `DatiGraficoProfili` e `ProfiliViewModel` (piano 5), senza modifiche al ViewModel.
- **Comportamento:**
  - **disposizione a destra:** griglia 2×2 di grafici con la tabella delle zone a fianco. Sopra: carico-velocità e forza-velocità. Sotto: carico-potenza e potenza-velocità;
  - **carico-potenza:** curva del profilo, punti misurati e Pmax segnato in rosso al carico ottimale;
  - **potenza-velocità:** parabola da 0 a V0, punti misurati e Pmax segnato in rosso a V0/2;
  - **senza forza-velocità o senza curva carico-potenza:** il grafico resta vuoto, col solo titolo.

- [ ] **Passo 1: scrivere il codice**

In `src/ErgoSpeed.App/Views/ProfiliView.xaml` sostituire il blocco dalla riga `<Grid Grid.Row="1" Grid.Column="1" Visibility="{Binding ProfiloAperto, Converter={StaticResource Visibile}}">` fino alla sua `</Grid>` di chiusura con:

```xml
        <Grid Grid.Row="1" Grid.Column="1" Visibility="{Binding ProfiloAperto, Converter={StaticResource Visibile}}">
            <Grid.RowDefinitions>
                <RowDefinition Height="Auto" />
                <RowDefinition Height="*" />
                <RowDefinition Height="*" />
            </Grid.RowDefinitions>
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="*" />
                <ColumnDefinition Width="*" />
                <ColumnDefinition Width="230" />
            </Grid.ColumnDefinitions>
            <StackPanel Grid.Row="0" Grid.ColumnSpan="3">
                <TextBlock Text="{Binding DettaglioCaricoVelocita}" FontSize="16" TextWrapping="Wrap" />
                <TextBlock Text="{Binding DettaglioForzaVelocita}" FontSize="16" TextWrapping="Wrap" Margin="0,4,0,0" />
                <TextBlock Text="{Binding AvvisoProfilo}" FontSize="15" TextWrapping="Wrap" Foreground="{StaticResource Giallo}"
                           Margin="0,4,0,0" />
                <CheckBox Content="Mostra i profili precedenti (confronto nel tempo)" IsChecked="{Binding MostraPrecedenti}"
                          FontSize="15" Margin="0,8,0,8" />
            </StackPanel>
            <sp:WpfPlot x:Name="GraficoCaricoVelocita" Grid.Row="1" Grid.Column="0" Margin="0,0,8,8" />
            <sp:WpfPlot x:Name="GraficoForzaVelocita" Grid.Row="1" Grid.Column="1" Margin="0,0,0,8" />
            <sp:WpfPlot x:Name="GraficoCaricoPotenza" Grid.Row="2" Grid.Column="0" Margin="0,0,8,0" />
            <sp:WpfPlot x:Name="GraficoPotenzaVelocita" Grid.Row="2" Grid.Column="1" />
            <DataGrid Grid.Row="1" Grid.RowSpan="2" Grid.Column="2" ItemsSource="{Binding Zone}" Margin="12,0,0,0"
                      SelectionMode="Single">
                <DataGrid.Columns>
                    <DataGridTextColumn Header="% 1RM" Binding="{Binding Percentuale}" />
                    <DataGridTextColumn Header="Carico" Binding="{Binding Carico}" />
                    <DataGridTextColumn Header="Velocità" Binding="{Binding Velocita}" />
                </DataGrid.Columns>
            </DataGrid>
        </Grid>
```

In `src/ErgoSpeed.App/Views/ProfiliView.xaml.cs`:

1. Nel costruttore, dopo `Stile(GraficoForzaVelocita.Plot, ...);`, aggiungere:

```csharp
        Stile(GraficoCaricoPotenza.Plot, "Carico-potenza", "Carico (kg)", "Potenza (W)");
        Stile(GraficoPotenzaVelocita.Plot, "Potenza-velocità", "Velocità (m/s)", "Potenza (W)");
```

2. In `Disegna`:
   - sostituire `var fv = GraficoForzaVelocita.Plot;` con:

```csharp
        var fv = GraficoForzaVelocita.Plot;
        var cp = GraficoCaricoPotenza.Plot;
        var pv = GraficoPotenzaVelocita.Plot;
```

   - sostituire `fv.Clear();` (la prima, all'inizio del metodo) con:

```csharp
        fv.Clear();
        cp.Clear();
        pv.Clear();
```

   - dentro il blocco `if (p.ForzaVelocita is { } f) { ... }`, dopo `fv.Axes.SetLimits(0, f.V0Ms * 1.05, 0, f.F0N * 1.1);`, aggiungere `DisegnaPotenza(cp, pv, f);`;
   - sostituire:

```csharp
        GraficoCaricoVelocita.Refresh();
        GraficoForzaVelocita.Refresh();
```

     con:

```csharp
        GraficoCaricoVelocita.Refresh();
        GraficoForzaVelocita.Refresh();
        GraficoCaricoPotenza.Refresh();
        GraficoPotenzaVelocita.Refresh();
```

3. Prima del metodo `Retta`, aggiungere:

```csharp
    /// <summary>Curve carico-potenza e potenza-velocità (§11) con i punti misurati e Pmax in rosso.</summary>
    private static void DisegnaPotenza(ScottPlot.Plot cp, ScottPlot.Plot pv, ProfiloForzaVelocita f)
    {
        var misurati = CurvePotenza.PuntiMisurati(f);
        double massimoP = Math.Max(f.PmaxW, misurati.Select(m => m.PotenzaW).DefaultIfEmpty(0).Max());

        var curvaCarico = CurvePotenza.CaricoPotenza(f);
        if (curvaCarico.Count > 0)
        {
            Curva(cp, curvaCarico.Select(x => x.X).ToArray(), curvaCarico.Select(x => x.PotenzaW).ToArray());
            Punti(cp, misurati.Select(m => m.CaricoKg).ToArray(), misurati.Select(m => m.PotenzaW).ToArray(), Accento, 10);
            if (double.IsFinite(f.CaricoOttimaleKg)) Punti(cp, [f.CaricoOttimaleKg], [f.PmaxW], Rosso, 14);
            cp.Axes.SetLimits(0, curvaCarico[^1].X * 1.05, 0, massimoP * 1.15);
        }

        var curvaVelocita = CurvePotenza.PotenzaVelocita(f);
        Curva(pv, curvaVelocita.Select(x => x.X).ToArray(), curvaVelocita.Select(x => x.PotenzaW).ToArray());
        Punti(pv, misurati.Select(m => m.VelocitaMs).ToArray(), misurati.Select(m => m.PotenzaW).ToArray(), Accento, 10);
        Punti(pv, [f.V0Ms / 2], [f.PmaxW], Rosso, 14);
        pv.Axes.SetLimits(0, f.V0Ms * 1.05, 0, massimoP * 1.15);
    }

    private static void Curva(ScottPlot.Plot plot, double[] x, double[] y)
    {
        var linea = plot.Add.Scatter(x, y);
        linea.MarkerSize = 0;
        linea.LineWidth = 2;
        linea.Color = Accento;
    }

    private static void Punti(ScottPlot.Plot plot, double[] x, double[] y, ScottPlot.Color colore, float dimensione)
    {
        var punti = plot.Add.Scatter(x, y);
        punti.LineWidth = 0;
        punti.MarkerSize = dimensione;
        punti.Color = colore;
    }
```

- [ ] **Passo 2: compilare e provare**

Comandi: `dotnet build`, poi `dotnet test`. Atteso: 0 avvisi, suite verde. Avviare l'app, aprire Profili (UI Automation come nel piano 5) e verificare che la schermata si carichi. Le prove si fanno con l'utente nel Task 6.

- [ ] **Passo 3: commit**

```powershell
git add -A
git commit -m "Profili: grafici carico-potenza e potenza-velocità con punti misurati e Pmax" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 5: App: finestra di confronto tra due sessioni

**File:**
- Creare: `src/ErgoSpeed.App/ViewModels/ConfrontoViewModel.cs`, `src/ErgoSpeed.App/Views/ConfrontoWindow.xaml`, `src/ErgoSpeed.App/Views/ConfrontoWindow.xaml.cs`.
- Modificare: `ViewModels/StoricoViewModel.cs`, `Views/StoricoView.xaml`.

**Interfacce:**
- Usa: `ConfrontoSessioni`, `EsitoConfronto`, `RigaConfronto` (Task 2); `Archivio.Sessioni`, `SerieDellaSessione`, `LeggiPreferenze`; `RigaSessione` e `Voce` (piano 4).
- Produce: `ConfrontoViewModel(Servizi, RiepilogoSessione sessioneA)`, con la proprietà `Esito : EsitoConfronto?` e l'evento `ConfrontoAggiornato(EsitoConfronto?)`.
- **Comportamento:**
  - **apertura:** in Storico, con una sessione aperta, il pulsante "Confronta con un'altra sessione…" apre la finestra;
  - **sessione A:** quella aperta in Storico;
  - **sessione B:** si sceglie tra le altre sessioni dello stesso atleta, dalla più recente. Di partenza si propone la sessione precedente ad A, oppure la più recente se A è la prima;
  - **esercizio:** uno di quelli della sessione A;
  - **tabella**, per carico: migliore di A, migliore di B, differenza "+0,05 m/s (+6,7%)", eccentrica A ed eccentrica B. I valori mancanti sono "–";
  - **intestazione:** date delle due sessioni e metrica usata (quella delle impostazioni);
  - **grafico:** velocità migliore per carico, A in blu e B in arancione, con le date in legenda;
  - **senza altre sessioni dell'atleta:** messaggio "Non ci sono altre sessioni di questo atleta da confrontare.".

- [ ] **Passo 1: scrivere il codice**

`src/ErgoSpeed.App/ViewModels/ConfrontoViewModel.cs`:

```csharp
using System.Collections.ObjectModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.App.ViewModels;

public sealed class RigaConfrontoVista(RigaConfronto r)
{
    public string Carico => Formato.Kg(r.CaricoKg);
    public string MiglioreA => Formato.Num(r.MiglioreA, "0.00");
    public string MiglioreB => Formato.Num(r.MiglioreB, "0.00");
    public string Differenza => double.IsFinite(r.DifferenzaMs)
        ? $"{Formato.Num(r.DifferenzaMs, "+0.00;-0.00;0.00")} m/s ({Formato.Num(r.DifferenzaPercento * 100, "+0.0;-0.0;0.0")}%)"
        : "–";
    public string EccentricaA => Formato.Num(r.EccentricaA, "0.00");
    public string EccentricaB => Formato.Num(r.EccentricaB, "0.00");
}

public sealed partial class ConfrontoViewModel : ObservableObject
{
    private readonly Servizi _servizi;
    private readonly RiepilogoSessione _a;

    [ObservableProperty] private RigaSessione? _sessioneB;
    [ObservableProperty] private Voce? _esercizio;
    [ObservableProperty] private string _intestazione = "";
    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio;

    public ConfrontoViewModel(Servizi servizi, RiepilogoSessione sessioneA)
    {
        _servizi = servizi;
        _a = sessioneA;
        _coloreMessaggio = Colori.TestoSecondario;
        SessioneA = $"A: {Formato.Data(sessioneA.DataOra)} · {sessioneA.Esercizi}";
        try
        {
            foreach (var s in _servizi.Archivio.Sessioni(new FiltroSessioni(AtletaId: sessioneA.AtletaId)).Where(s => s.Id != sessioneA.Id))
                AltreSessioni.Add(new RigaSessione(s));
            foreach (var e in _servizi.Archivio.SerieDellaSessione(sessioneA.Id).DistinctBy(s => s.EsercizioId))
                Esercizi.Add(new Voce(e.NomeEsercizio, e.EsercizioId));
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
        }
        if (AltreSessioni.Count == 0) Mostra("Non ci sono altre sessioni di questo atleta da confrontare.", errore: false);
        _esercizio = Esercizi.FirstOrDefault();
        SessioneB = AltreSessioni.FirstOrDefault(s => s.Dati.DataOra < sessioneA.DataOra) ?? AltreSessioni.FirstOrDefault();
    }

    public string SessioneA { get; }
    public ObservableCollection<RigaSessione> AltreSessioni { get; } = [];
    public ObservableCollection<Voce> Esercizi { get; } = [];
    public ObservableCollection<RigaConfrontoVista> Righe { get; } = [];

    /// <summary>Ultimo confronto calcolato; la finestra lo ridisegna quando si apre.</summary>
    public EsitoConfronto? Esito { get; private set; }

    public event EventHandler<EsitoConfronto?>? ConfrontoAggiornato;

    partial void OnSessioneBChanged(RigaSessione? value) => Calcola();

    partial void OnEsercizioChanged(Voce? value) => Calcola();

    private void Calcola()
    {
        Righe.Clear();
        Esito = null;
        if (SessioneB is { } b && Esercizio?.Id is { } esercizio)
        {
            try
            {
                var metrica = _servizi.Archivio.LeggiPreferenze().Metrica;
                Esito = new ConfrontoSessioni(_servizi.Archivio).Calcola(_a.Id, b.Id, esercizio, metrica);
                foreach (var r in Esito.Righe) Righe.Add(new RigaConfrontoVista(r));
                Intestazione = $"A = {Formato.Data(Esito.A.DataOra)} · B = {Formato.Data(Esito.B.DataOra)} · " +
                               $"migliore per carico ({(metrica == MetricaPrincipale.Mpv ? "MPV" : "velocità media")}, m/s), " +
                               "differenza B − A, velocità media eccentrica";
                if (Esito.Righe.Count == 0) Mostra("Nessuna serie di questo esercizio nelle due sessioni.", errore: false);
                else Mostra("", errore: false);
            }
            catch (Exception e) when (e is ArgumentException or SqliteException or KeyNotFoundException or NotSupportedException)
            {
                Mostra($"Confronto non possibile: {e.Message}", errore: true);
            }
        }
        ConfrontoAggiornato?.Invoke(this, Esito);
    }

    private void Mostra(string testo, bool errore)
    {
        Messaggio = testo;
        ColoreMessaggio = errore ? Colori.Rosso : Colori.TestoSecondario;
    }
}
```

`src/ErgoSpeed.App/Views/ConfrontoWindow.xaml`:

```xml
<Window x:Class="ErgoSpeed.App.Views.ConfrontoWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:sp="clr-namespace:ScottPlot.WPF;assembly=ScottPlot.WPF"
        Title="Confronto tra due sessioni" Width="1100" Height="760"
        WindowStartupLocation="CenterOwner" ShowInTaskbar="False" Background="{StaticResource Sfondo}">
    <Window.Resources>
        <Style TargetType="ComboBox" BasedOn="{StaticResource {x:Type ComboBox}}">
            <Setter Property="MinHeight" Value="44" />
            <Setter Property="FontSize" Value="16" />
            <Setter Property="Margin" Value="0,0,12,0" />
        </Style>
        <Style TargetType="Button" BasedOn="{StaticResource {x:Type Button}}">
            <Setter Property="MinHeight" Value="48" />
            <Setter Property="MinWidth" Value="140" />
            <Setter Property="FontSize" Value="16" />
        </Style>
    </Window.Resources>
    <Grid Margin="20">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="Auto" />
            <RowDefinition Height="Auto" />
            <RowDefinition Height="*" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>
        <TextBlock Grid.Row="0" Text="{Binding SessioneA}" FontSize="20" FontWeight="SemiBold" />
        <WrapPanel Grid.Row="1" Margin="0,12,0,8">
            <TextBlock Text="B:" FontSize="18" VerticalAlignment="Center" Margin="0,0,8,0" />
            <ComboBox Width="460" ItemsSource="{Binding AltreSessioni}" SelectedItem="{Binding SessioneB}">
                <ComboBox.ItemTemplate>
                    <DataTemplate>
                        <TextBlock>
                            <Run Text="{Binding Data, Mode=OneWay}" />
                            <Run Text=" · " />
                            <Run Text="{Binding Esercizi, Mode=OneWay}" />
                        </TextBlock>
                    </DataTemplate>
                </ComboBox.ItemTemplate>
            </ComboBox>
            <TextBlock Text="Esercizio:" FontSize="18" VerticalAlignment="Center" Margin="0,0,8,0" />
            <ComboBox Width="240" ItemsSource="{Binding Esercizi}" SelectedItem="{Binding Esercizio}" DisplayMemberPath="Nome" />
        </WrapPanel>
        <TextBlock Grid.Row="2" Text="{Binding Intestazione}" FontSize="15" Foreground="{StaticResource TestoSecondario}"
                   TextWrapping="Wrap" Margin="0,0,0,8" />
        <Grid Grid.Row="3">
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="560" />
                <ColumnDefinition Width="*" />
            </Grid.ColumnDefinitions>
            <DataGrid Grid.Column="0" ItemsSource="{Binding Righe}" IsReadOnly="True" AutoGenerateColumns="False" FontSize="16"
                      HeadersVisibility="Column" SelectionMode="Single" Margin="0,0,12,0">
                <DataGrid.Columns>
                    <DataGridTextColumn Header="Carico" Binding="{Binding Carico}" />
                    <DataGridTextColumn Header="A" Binding="{Binding MiglioreA}" />
                    <DataGridTextColumn Header="B" Binding="{Binding MiglioreB}" />
                    <DataGridTextColumn Header="B − A" Binding="{Binding Differenza}" />
                    <DataGridTextColumn Header="Ecc. A" Binding="{Binding EccentricaA}" />
                    <DataGridTextColumn Header="Ecc. B" Binding="{Binding EccentricaB}" />
                </DataGrid.Columns>
            </DataGrid>
            <sp:WpfPlot x:Name="Grafico" Grid.Column="1" />
        </Grid>
        <DockPanel Grid.Row="4" Margin="0,12,0,0">
            <Button DockPanel.Dock="Right" Content="Chiudi" IsCancel="True" Click="Chiudi_Click" />
            <TextBlock Text="{Binding Messaggio}" Foreground="{Binding ColoreMessaggio}" FontSize="16" TextWrapping="Wrap"
                       VerticalAlignment="Center" />
        </DockPanel>
    </Grid>
</Window>
```

`src/ErgoSpeed.App/Views/ConfrontoWindow.xaml.cs`:

```csharp
using System.Globalization;
using System.Windows;
using ErgoSpeed.App.ViewModels;
using ErgoSpeed.Live;

namespace ErgoSpeed.App.Views;

public partial class ConfrontoWindow : Window
{
    private static readonly ScottPlot.Color Accento = ScottPlot.Color.FromHex("#2D9CDB");
    private static readonly ScottPlot.Color Arancione = ScottPlot.Color.FromHex("#F2994A");

    public ConfrontoWindow(ConfrontoViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        var plot = Grafico.Plot;
        plot.FigureBackground.Color = ScottPlot.Color.FromHex("#1F2227");
        plot.DataBackground.Color = ScottPlot.Color.FromHex("#15171A");
        plot.Axes.Color(ScottPlot.Color.FromHex("#9AA0A6"));
        plot.Grid.MajorLineColor = ScottPlot.Color.FromHex("#2C3036");
        plot.Legend.BackgroundColor = ScottPlot.Color.FromHex("#1F2227");
        plot.Legend.FontColor = ScottPlot.Color.FromHex("#E8EAED");
        plot.Legend.OutlineColor = ScottPlot.Color.FromHex("#5F6368");
        plot.Title("Velocità migliore per carico");
        plot.XLabel("Carico (kg)");
        plot.YLabel("m/s");
        vm.ConfrontoAggiornato += (_, esito) => Disegna(esito);
        Disegna(vm.Esito);
    }

    private void Disegna(EsitoConfronto? esito)
    {
        var plot = Grafico.Plot;
        plot.Clear();
        if (esito is { Righe.Count: > 0 })
        {
            Serie(plot, esito.Righe.Where(r => double.IsFinite(r.MiglioreA)).Select(r => (r.CaricoKg, r.MiglioreA)).ToList(),
                Accento, $"A {esito.A.DataOra.ToString("dd/MM/yyyy", CultureInfo.CurrentCulture)}");
            Serie(plot, esito.Righe.Where(r => double.IsFinite(r.MiglioreB)).Select(r => (r.CaricoKg, r.MiglioreB)).ToList(),
                Arancione, $"B {esito.B.DataOra.ToString("dd/MM/yyyy", CultureInfo.CurrentCulture)}");
            plot.Axes.AutoScale();
            plot.ShowLegend();
        }
        Grafico.Refresh();
    }

    private static void Serie(ScottPlot.Plot plot, List<(double Carico, double Velocita)> punti, ScottPlot.Color colore,
        string etichetta)
    {
        if (punti.Count == 0) return;
        var linea = plot.Add.Scatter(punti.Select(p => p.Carico).ToArray(), punti.Select(p => p.Velocita).ToArray());
        linea.Color = colore;
        linea.LineWidth = 2;
        linea.MarkerSize = 10;
        linea.LegendText = etichetta;
    }

    private void Chiudi_Click(object sender, RoutedEventArgs e) => Close();
}
```

In `src/ErgoSpeed.App/ViewModels/StoricoViewModel.cs`, dopo il metodo `EliminaSessione`, aggiungere:

```csharp
    [RelayCommand]
    private void Confronta()
    {
        if (SessioneSelezionata is not { } s) return;
        var finestra = new Views.ConfrontoWindow(new ConfrontoViewModel(_servizi, s.Dati)) { Owner = Application.Current.MainWindow };
        finestra.ShowDialog();
    }
```

In `src/ErgoSpeed.App/Views/StoricoView.xaml` sostituire:

```xml
                    <Button DockPanel.Dock="Right" Content="Elimina sessione" Command="{Binding EliminaSessioneCommand}" />
```

con:

```xml
                    <Button DockPanel.Dock="Right" Content="Elimina sessione" Command="{Binding EliminaSessioneCommand}" />
                    <Button DockPanel.Dock="Right" Content="Confronta…" Command="{Binding ConfrontaCommand}"
                            ToolTip="Confronta con un'altra sessione dello stesso atleta" />
```

- [ ] **Passo 2: compilare e provare**

Comandi: `dotnet build`, poi `dotnet test`. Atteso: 0 avvisi, suite verde. Avviare l'app e verificare che si apra e si chiuda. Le prove si fanno con l'utente nel Task 6.

- [ ] **Passo 3: commit**

```powershell
git add -A
git commit -m "Storico: confronto tra due sessioni con tabella per carico e grafico" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 6: Collaudo con l'utente

**File:** creare `docs/collaudi/2026-12-collaudo-piano-6.md`.

Programma avviato senza argomenti, con il sensore vero collegato.

- [ ] **Passo 1: prova con l'utente**

1. **Discesa dal vivo.** Fare una serie di squat. Sotto il numero grande compare "Discesa … s · … m/s". La tabella ha le quattro colonne eccentriche, con valori plausibili (discesa più lenta della salita: Ecc./Conc. sopra 1).
2. **Esercizio che inizia con la concentrica** (stacco o salto). Durante la serie la riga della discesa può mostrare "–", poi si aggiorna. Nessun errore.
3. **Storico.** Aprire la serie appena fatta: colonne eccentriche presenti, barre blu e arancioni affiancate. Per una serie importata da un riepilogo, nessuna barra arancione e colonne con "–".
4. **Potenza.** In Profili, con un profilo che ha il forza-velocità:
   - la curva carico-potenza ha il massimo (punto rosso) al carico ottimale scritto nel dettaglio;
   - la curva potenza-velocità ha il massimo a metà di V0;
   - i punti misurati sono vicini alle curve.
5. **Confronto.** In Storico, aprire una sessione e premere "Confronta…". Scegliere un'altra sessione dello stesso atleta e un esercizio. Atteso:
   - la tabella mostra le migliori per carico, la differenza e l'eccentrica;
   - il grafico mostra le due serie di punti con le date in legenda;
   - con un esercizio che manca in B, la colonna B mostra "–".

- [ ] **Passo 2: annotare e fare il commit**

Scrivere in `docs/collaudi/2026-12-collaudo-piano-6.md` una tabella con prova ed esito, più i difetti trovati e come sono stati corretti.

```powershell
git add -A
git commit -m "Collaudo del piano 6" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

## Come il piano copre la specifica

| Specifica | Dove |
|---|---|
| §8 fase eccentrica dal vivo (discesa sotto il numero grande) | Task 3 |
| §8 fase eccentrica nelle tabelle (dal vivo e storico), rapporto tra i tempi | Task 1 (`RapportoTempi`), Task 3 |
| §8 fase eccentrica nel grafico a barre dello storico | Task 3 |
| §8 fase eccentrica in report ed esportazioni | piano 7 |
| §8 "–" senza fase eccentrica | Task 1, Task 2, Task 3 |
| §11 curva potenza-velocità e carico-potenza, punti misurati | Task 1, Task 4 |
| §11 curve della potenza nel report per atleta | piano 7 |
| §13.4 confronto tra due sessioni | Task 2, Task 5 |
| §14 report PDF ed Excel, CSV; §16 installer | piano 7 |

**Restano aperti:**
- **minori del piano 5:**
  - R² non valido in Impostazioni lascia il rilevamento già salvato;
  - `AttesaCampioneFermoS` non segue una soglia di velocità personalizzata;
  - messaggio della zona in una sessione di profilo;
  - indice su `Serie.ProfiloId` (serve una migrazione 5);
  - test di migrazione da un database v3 popolato;
  - maiuscola a metà messaggio;
- **minori dei piani 1–4:** quelli elencati nel piano 5;
- **piano 7:** report PDF ed Excel (con colonne eccentriche e curve della potenza), CSV, installer.
