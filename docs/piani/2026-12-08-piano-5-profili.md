# ErgoSpeed Next — Piano 5: profili carico-velocità e forza-velocità, 1RM, zone

> **Per chi esegue (agenti):** SKILL RICHIESTA: superpowers:subagent-driven-development (consigliata) oppure superpowers:executing-plans per eseguire il piano un task alla volta. I passi usano le caselle (`- [ ]`) per tenere traccia dell'avanzamento.

**Obiettivo:** l'allenatore crea il profilo carico-velocità e forza-velocità di un atleta da una sessione con almeno 3 carichi, vede 1RM stimato, F0, V0, Pmax e le zone, e da quel momento la perdita di velocità usa il profilo come riferimento. La sessione può avere una zona obiettivo in % 1RM, che colora di giallo le ripetizioni fuori zona.

- **Profili (schermata nuova):**
  - atleta ed esercizio;
  - profili salvati, dal più recente;
  - grafico carico-velocità con retta, punti, MVT e 1RM, e i profili precedenti sovrapposti (confronto nel tempo);
  - grafico forza-velocità con retta e punti;
  - tabella delle zone dal 40% al 100% dell'1RM;
  - confronto tra esercizi dell'ultimo profilo (1RM, F0, V0, Pmax in N/kg e W/kg);
  - sessioni utilizzabili (almeno 3 carichi) e pulsante "Crea profilo";
  - eliminazione di un profilo.
- **Allenamento:**
  - casella "Sessione di profilo";
  - zona obiettivo in % 1RM;
  - riferimento mostrato con la data del profilo ("rif. profilo 12/11/2026").
- **Atleti:** nella scheda, ultimo profilo per esercizio con 1RM e indicatori forza-velocità.
- **Impostazioni:** R² minimo dei profili (predefinito 0,9).
- **Ritardo dal vivo (§3):** la ripetizione deve comparire entro 200 ms dalla sua fine. Misurato prima di scrivere questo piano: con il fermo atteso di 0,2 s il ritardo era di 200 ms, al limite; con 0,1 s scende a 100 ms. Si cambia il predefinito e si aggiunge un test.

**Architettura:**
- **`ErgoSpeed.Data`:** migrazione 4 con le tabelle dei profili e il profilo usato da ogni serie; zona obiettivo della sessione; R² minimo nelle preferenze; interrogazioni per i profili.
- **`ErgoSpeed.Analysis`:** intervallo di velocità di una zona in % 1RM.
- **`ErgoSpeed.Live`:**
  - `CreazioneProfilo` ricava i punti dalle serie salvate di una sessione e calcola i due profili con `CalcoloProfili` (piano 1);
  - `SessioneAllenamento` usa l'ultimo profilo dell'atleta come riferimento e la zona obiettivo.
- **`ErgoSpeed.App`:** schermata Profili; aggiunte ad Allenamento, Atleti e Impostazioni.

**Tecnologie:** .NET 10, WPF, CommunityToolkit.Mvvm 8.4.2, ScottPlot.WPF 5.1.59, Microsoft.Data.Sqlite 11.0.0, System.Text.Json, xUnit.

**Documenti di riferimento:** specifica `docs/specifiche/2026-12-07-ergospeed-next-design.md`, soprattutto §3, §9, §10, §11, §12, §13 (schermate 1, 2, 3 e 5), §15 e §18.

Tutti i comandi si eseguono da `C:\Users\matte\Desktop\Spinitalia\ErgoSpeedNext`, sul branch `piano-5` creato da `main`.

**Resta per il piano 6:** report PDF ed Excel (con la nota sulla panca: la forza dipende solo dal carico esterno), esportazione CSV, confronto tra due sessioni, installer.

## Vincoli globali

- **L'originale non si tocca.** Mai scrivere, spostare o cancellare nella cartella `C:\Users\matte\Desktop\Spinitalia\ergospeed_2023`.
- **Piattaforma:** .NET 10, Windows 10/11 a 64 bit, offline. `TreatWarningsAsErrors` resta attivo.
- **Database:** le modifiche allo schema si fanno **solo con un nuovo passo di migrazione** (qui il 4); i passi già esistenti non si toccano, perché il database dell'utente è già alla versione 3.
- **Regole della specifica da rispettare alla lettera:**
  - **profilo carico-velocità:** per ogni carico la ripetizione con la metrica principale più alta, almeno 3 carichi, `v = a + b·carico`, 1RM dove la retta raggiunge la MVT dell'esercizio (§10);
  - **profilo forza-velocità:** per ogni carico la ripetizione con la MPV più alta, con la sua forza media propulsiva; `F = F0 − (F0/V0)·v`; Pmax = F0·V0/4 (§11);
  - **riferimento della perdita:** il profilo più recente dell'atleta per l'esercizio, tranne nei quattro casi del §9 (nessun profilo, R² sotto il minimo, carico fuori dall'intervallo, metrica diversa);
  - **R² sotto il minimo:** il profilo si mostra con un avviso e non si usa come riferimento;
  - **zone:** tabella dal 40% al 100% a passi del 5%; la zona obiettivo della sessione è un intervallo di % 1RM che diventa un intervallo di velocità;
  - **colori:** rosso se la perdita raggiunge la soglia; giallo se è entro 3 punti dalla soglia o se la velocità è fuori zona; verde negli altri casi.
- **Interfaccia:**
  - testi in italiano e tema scuro;
  - pulsanti principali alti almeno 48 px;
  - velocità in m/s con 2 decimali;
  - un valore che manca (NaN) si mostra come "–";
  - nei `DataGrid` con uno stile di riga basato su `DataGridRow` va messo `Background` trasparente, altrimenti le righe diventano bianche (scoperto nel collaudo del piano 4).
- **Thread grafico:** gli eventi che arrivano da altri thread si passano con `Dispatcher.InvokeAsync`, mai con `Invoke`.
- **Codice WPF:** nei file di `ErgoSpeed.App` che usano `File`, `Path` o `IOException` va aggiunto `using System.IO;`.
- **Fine riga dei file:** i file `.cs` di Data, Live, Analysis e dei test sono LF, quelli di App sono CRLF. Dopo le modifiche fatte con uno script controllare con `git diff --stat` che compaiano solo le righe cambiate.
- **Commit:** ogni messaggio di commit termina con la riga `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Cosa controllare in revisione

1. **Sessione con serie importate da un riepilogo** (MPV e forza mancanti, NaN). Con metrica MPV il profilo va rifiutato con un messaggio chiaro; con velocità media il carico-velocità si crea e il forza-velocità manca, con un avviso. Nessun crash, nessun profilo a metà. Test nel Task 2.
2. **Profilo eliminato o sessione di origine eliminata.** Le serie che lo usavano restano, con il riferimento azzerato; il profilo sopravvive alla sua sessione. Test nel Task 1.
3. **Zona obiettivo senza un profilo valido** (nessun profilo, R² basso, metrica diversa): nessuna zona applicata e l'allenatore lo vede scritto. Zona non valida (min ≥ max, sotto 40 o sopra 100): messaggio chiaro, nessuna serie avviata. Test nel Task 2, prova manuale nel Task 5.
4. **Sessione di profilo:** non deve usare il profilo precedente come riferimento, perché si cercano carichi nuovi, anche vicini al massimo. Test nel Task 2.
5. **Ritardo dal vivo:** la ripetizione compare entro 150 ms (orologio simulato) dalla fine della salita, senza ripetizioni fasulle su una salita lenta. Test nel Task 2, prova con il sensore vero nel Task 5.

---

## Struttura dei file

```
src/ErgoSpeed.Data/Modelli.cs                     (modifica) ProfiloSalvato, SessionePerProfilo; R2Minimo in Preferenze;
                                                  ProfiloId in SerieDaSalvare/SerieSalvata; SessioneId in FiltroSessioni;
                                                  zona in RiepilogoSessione
src/ErgoSpeed.Data/Migrazioni.cs                  (modifica) passo 4
src/ErgoSpeed.Data/Archivio.cs                    (modifica) R2Minimo nelle preferenze, ValidaZona
src/ErgoSpeed.Data/Archivio.Serie.cs              (modifica) zona in CreaSessione, ProfiloId in SalvaSerie/LeggiSerie
src/ErgoSpeed.Data/Archivio.Storico.cs            (modifica) LeggiSessione, filtro per Id, zona nel riepilogo
src/ErgoSpeed.Data/Archivio.Profili.cs            salvataggio e lettura dei profili, sessioni utilizzabili
src/ErgoSpeed.Analysis/Profili/CalcoloProfili.cs  (modifica) IntervalloVelocita
src/ErgoSpeed.Analysis/Ripetizioni/ParametriRilevamento.cs (modifica) AttesaCampioneFermoS = 0,10
src/ErgoSpeed.Live/CreazioneProfilo.cs            profili da una sessione salvata
src/ErgoSpeed.Live/SessioneAllenamento.cs         (modifica) tipo, zona, profilo come riferimento
src/ErgoSpeed.App/ViewModels/ProfiliViewModel.cs, Views/ProfiliView.xaml(.cs)
src/ErgoSpeed.App/ViewModels/MainViewModel.cs, MainWindow.xaml          (modifica) sezione Profili
src/ErgoSpeed.App/ViewModels/LiveViewModel.cs, Views/LiveView.xaml       (modifica) tipo, zona, riferimento datato
src/ErgoSpeed.App/ViewModels/AtletiViewModel.cs, Views/AtletiView.xaml   (modifica) profili nella scheda
src/ErgoSpeed.App/ViewModels/ImpostazioniViewModel.cs, Views/ImpostazioniView.xaml (modifica) R² minimo
tests/ErgoSpeed.Tests/ArchivioProfiliTest.cs, CreazioneProfiloTest.cs
tests/ErgoSpeed.Tests/SessioneAllenamentoTest.cs, SerieDalVivoTest.cs, CalcoloProfiliTest.cs (aggiunte)
docs/collaudi/2026-12-collaudo-piano-5.md
```

---

### Task 1: `ErgoSpeed.Data`: migrazione 4, profili salvati, zona della sessione, R² minimo

**File:** quelli di `ErgoSpeed.Data` nella struttura qui sopra; test `tests/ErgoSpeed.Tests/ArchivioProfiliTest.cs`.

**Interfacce:**
- Usa (piano 1): `ProfiloCaricoVelocita`, `ProfiloForzaVelocita`, `PuntoCaricoVelocita`, `PuntoForzaVelocita`, `CalcoloProfili` (namespace `ErgoSpeed.Analysis.Profili`).
- Produce (namespace `ErgoSpeed.Data`):
  - record `ProfiloSalvato(long Id, long AtletaId, long EsercizioId, DateTime Data, long? SessioneId, ProfiloCaricoVelocita CaricoVelocita, ProfiloForzaVelocita? ForzaVelocita)`: un profilo carico-velocità con il forza-velocità calcolato dalla stessa sessione, se c'è;
  - record `SessionePerProfilo(long SessioneId, DateTime DataOra, TipoSessione Tipo, int Carichi, bool ConProfilo)`;
  - `Preferenze(..., double R2Minimo = 0.9)` (ultimo parametro);
  - `SerieDaSalvare(..., string? ImprontaOrigine = null, long? ProfiloId = null)` e `SerieSalvata(..., string? FileOrigine = null, long? ProfiloId = null)`;
  - `FiltroSessioni(..., long? SessioneId = null)`;
  - `RiepilogoSessione(..., bool Importata, double? ZonaMinPercento = null, double? ZonaMaxPercento = null)`;
  - in `Archivio`:
    - `CreaSessione(atletaId, dataOra, massa, tipo = Allenamento, note = null, double? zonaMinPercento = null, double? zonaMaxPercento = null)`;
    - `static ValidaZona(double minPercento, double maxPercento)`;
    - `LeggiSessione(long) : RiepilogoSessione` (`KeyNotFoundException` se manca);
    - `SalvaProfilo(long atletaId, long esercizioId, DateTime data, long? sessioneId, ProfiloCaricoVelocita, ProfiloForzaVelocita?) : long`;
    - `Profili(long atletaId, long esercizioId)`, dal più recente;
    - `UltimoProfilo(long atletaId, long esercizioId) : ProfiloSalvato?`;
    - `UltimiProfili(long atletaId)`, l'ultimo per ogni esercizio;
    - `EliminaProfilo(long)`;
    - `SessioniPerProfilo(long atletaId, long esercizioId)`: sessioni con almeno `CalcoloProfili.CarichiMinimi` carichi distinti per l'esercizio, dalla più recente.
- **Regole:**
  - **data del profilo:** quella della sessione da cui viene (la misura), non quella in cui si preme il pulsante; "più recente" si intende così;
  - **R² minimo valido:** 0,50–0,99; un valore salvato non valido vale come il predefinito;
  - **zona valida:** 40 ≤ min < max ≤ 100 (% 1RM); min e max si danno insieme o nessuno dei due;
  - **eliminazioni:**
    - un profilo eliminato toglie anche il suo forza-velocità; le serie che lo usavano restano con `ProfiloId` null;
    - una sessione eliminata non elimina i profili creati da lei (`SessioneId` diventa null);
    - un atleta eliminato elimina i suoi profili;
  - **carico ottimale NaN** (piano 1: la retta carico-velocità non scende): si salva NULL e si rilegge NaN.

- [ ] **Passo 1: creare il branch e scrivere i test che devono fallire**

```powershell
git switch -c piano-5
```

`tests/ErgoSpeed.Tests/ArchivioProfiliTest.cs`:

```csharp
using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class ArchivioProfiliTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();
    private readonly long _atleta;

    public ArchivioProfiliTest() => _atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");

    public void Dispose() => _db.Dispose();

    private Archivio Archivio => _db.Archivio;

    /// <summary>v = 1,5 − 0,008·carico, carichi 60, 100, 140: R² 1, 1RM a 0,30 m/s = 150 kg.</summary>
    internal static ProfiloCaricoVelocita CaricoVelocita(double a = 1.5) =>
        CalcoloProfili.CaricoVelocita(new[] { 60.0, 100, 140 }.Select(c => new PuntoCaricoVelocita(c, a - 0.008 * c)),
            0.30, MetricaPrincipale.Mpv);

    /// <summary>F0 2000 N, V0 2 m/s: F = 2000 − 1000·v.</summary>
    internal static ProfiloForzaVelocita ForzaVelocita() =>
        CalcoloProfili.ForzaVelocita(new[] { (60.0, 1.0), (100, 0.8), (140, 0.6) }
            .Select(p => new PuntoForzaVelocita(p.Item1, 2000 - 1000 * p.Item2, p.Item2)), 80);

    [Fact]
    public void SalvaProfilo_RilettoConPuntiEForzaVelocita()
    {
        long squat = _db.Esercizio("Squat").Id;
        long sessione = Archivio.CreaSessione(_atleta, new DateTime(2026, 11, 12, 18, 0, 0), 80, TipoSessione.Profilo);

        long id = Archivio.SalvaProfilo(_atleta, squat, new DateTime(2026, 11, 12, 18, 0, 0), sessione, CaricoVelocita(),
            ForzaVelocita());

        var letto = Archivio.Profili(_atleta, squat).Single();
        Assert.Equal((id, _atleta, squat, new DateTime(2026, 11, 12, 18, 0, 0), (long?)sessione),
            (letto.Id, letto.AtletaId, letto.EsercizioId, letto.Data, letto.SessioneId));
        var cv = letto.CaricoVelocita;
        Assert.Equal((MetricaPrincipale.Mpv, 60.0, 140.0), (cv.Metrica, cv.CaricoMinKg, cv.CaricoMaxKg));
        Assert.Equal(150, cv.UnoRmKg, 6);
        Assert.Equal(new[] { 60.0, 100, 140 }, cv.Punti.Select(p => p.CaricoKg));
        var fv = letto.ForzaVelocita!;
        Assert.Equal((2000.0, 2.0, 1000.0, 80.0), (Math.Round(fv.F0N, 6), Math.Round(fv.V0Ms, 6), Math.Round(fv.PmaxW, 6), fv.MassaCorporeaKg));
        Assert.Equal(3, fv.Punti.Count);
    }

    [Fact]
    public void SenzaForzaVelocitaECaricoOttimaleNaN_RilettiCosi()
    {
        long squat = _db.Esercizio("Squat").Id;
        var fv = ForzaVelocita() with { CaricoOttimaleKg = double.NaN };

        long soloCv = Archivio.SalvaProfilo(_atleta, squat, new DateTime(2026, 11, 1), null, CaricoVelocita(), null);
        long conNaN = Archivio.SalvaProfilo(_atleta, squat, new DateTime(2026, 11, 2), null, CaricoVelocita(), fv);

        var profili = Archivio.Profili(_atleta, squat);
        Assert.Null(profili.Single(p => p.Id == soloCv).ForzaVelocita);
        Assert.True(double.IsNaN(profili.Single(p => p.Id == conNaN).ForzaVelocita!.CaricoOttimaleKg));
    }

    [Fact]
    public void Profili_DalPiuRecente_UltimoEUltimiPerEsercizio()
    {
        long squat = _db.Esercizio("Squat").Id, panca = _db.Esercizio("Panca piana").Id;
        long vecchio = Archivio.SalvaProfilo(_atleta, squat, new DateTime(2026, 10, 1), null, CaricoVelocita(1.4), null);
        long recente = Archivio.SalvaProfilo(_atleta, squat, new DateTime(2026, 11, 1), null, CaricoVelocita(1.5), null);
        long diPanca = Archivio.SalvaProfilo(_atleta, panca, new DateTime(2026, 9, 1), null, CaricoVelocita(1.6), null);
        long altro = Archivio.CreaAtleta("Anna", "Bianchi");
        Archivio.SalvaProfilo(altro, squat, new DateTime(2026, 12, 1), null, CaricoVelocita(), null);

        Assert.Equal(new[] { recente, vecchio }, Archivio.Profili(_atleta, squat).Select(p => p.Id));
        Assert.Equal(recente, Archivio.UltimoProfilo(_atleta, squat)!.Id);
        Assert.Null(Archivio.UltimoProfilo(_atleta, _db.Esercizio("Stacco da terra").Id));
        Assert.Equal(new[] { recente, diPanca }.Order(), Archivio.UltimiProfili(_atleta).Select(p => p.Id).Order());
    }

    [Fact]
    public void EliminaProfilo_SerieRestaSenzaRiferimento()
    {
        var squat = _db.Esercizio("Squat");
        long id = Archivio.SalvaProfilo(_atleta, squat.Id, new DateTime(2026, 11, 1), null, CaricoVelocita(), ForzaVelocita());
        long sessione = Archivio.CreaSessione(_atleta, DateTime.Now, 80);
        var campioni = Traiettoria.Squat(2).Campioni();
        var misure = AnalisiSerie.Analizza(campioni, new ParametriRilevamento(), 180);
        long serie = Archivio.SalvaSerie(new SerieDaSalvare(sessione, squat.Id, 100, StatoSerie.Completa, "profilo", 0.1,
            MetricaPrincipale.Mpv, campioni, misure.Select(m => new RipetizioneArchiviata(m, false, 0)).ToList(), ProfiloId: id));
        Assert.Equal(id, Archivio.LeggiSerie(serie).ProfiloId);

        Archivio.EliminaProfilo(id);

        Assert.Empty(Archivio.Profili(_atleta, squat.Id));
        Assert.Null(Archivio.LeggiSerie(serie).ProfiloId);
        Assert.Equal("profilo", Archivio.LeggiSerie(serie).Riferimento);
    }

    [Fact]
    public void SessioneEliminata_ProfiloResta_AtletaEliminato_ProfiloTolto()
    {
        long squat = _db.Esercizio("Squat").Id;
        long sessione = Archivio.CreaSessione(_atleta, DateTime.Now, 80, TipoSessione.Profilo);
        Archivio.SalvaProfilo(_atleta, squat, DateTime.Now, sessione, CaricoVelocita(), ForzaVelocita());

        Archivio.EliminaSessione(sessione);
        Assert.Null(Archivio.UltimoProfilo(_atleta, squat)!.SessioneId);

        Archivio.EliminaAtleta(_atleta);
        Assert.Empty(Archivio.UltimiProfili(_atleta));
    }

    [Fact]
    public void SessioniPerProfilo_SoloConAlmenoTreCarichiDellEsercizio()
    {
        var squat = _db.Esercizio("Squat");
        var panca = _db.Esercizio("Panca piana");
        long tre = Archivio.CreaSessione(_atleta, new DateTime(2026, 11, 2), 80, TipoSessione.Profilo);
        long due = Archivio.CreaSessione(_atleta, new DateTime(2026, 11, 3), 80);
        long misti = Archivio.CreaSessione(_atleta, new DateTime(2026, 11, 4), 80);
        foreach (double c in new[] { 60.0, 80, 100, 100 }) Serie(tre, squat.Id, c);
        foreach (double c in new[] { 60.0, 80 }) Serie(due, squat.Id, c);
        Serie(misti, squat.Id, 60);
        Serie(misti, panca.Id, 70);
        Serie(misti, panca.Id, 80);
        Archivio.SalvaProfilo(_atleta, squat.Id, new DateTime(2026, 11, 2), tre, CaricoVelocita(), null);

        var elenco = Archivio.SessioniPerProfilo(_atleta, squat.Id);

        var unica = Assert.Single(elenco);
        Assert.Equal((tre, new DateTime(2026, 11, 2), TipoSessione.Profilo, 3, true),
            (unica.SessioneId, unica.DataOra, unica.Tipo, unica.Carichi, unica.ConProfilo));
        Assert.Empty(Archivio.SessioniPerProfilo(_atleta, panca.Id));
    }

    [Fact]
    public void Sessione_ZonaSalvataERiletta_ZonaNonValidaRifiutata()
    {
        long id = Archivio.CreaSessione(_atleta, new DateTime(2026, 12, 8, 10, 0, 0), 80, TipoSessione.Allenamento, null, 70, 80);

        var letta = Archivio.LeggiSessione(id);
        Assert.Equal((70.0, 80.0), (letta.ZonaMinPercento!.Value, letta.ZonaMaxPercento!.Value));
        Assert.Throws<KeyNotFoundException>(() => Archivio.LeggiSessione(999));
        Assert.Throws<ArgumentException>(() => Archivio.CreaSessione(_atleta, DateTime.Now, 80, TipoSessione.Allenamento, null, 80, 70));
        Assert.Throws<ArgumentException>(() => Archivio.CreaSessione(_atleta, DateTime.Now, 80, TipoSessione.Allenamento, null, 30, 70));
        Assert.Throws<ArgumentException>(() => Archivio.CreaSessione(_atleta, DateTime.Now, 80, TipoSessione.Allenamento, null, 70, null));
        Assert.Single(Archivio.Sessioni(new FiltroSessioni()));
    }

    [Fact]
    public void Preferenze_R2Minimo_SalvatoERiletto_NonValidoRifiutato()
    {
        Assert.Equal(0.9, Archivio.LeggiPreferenze().R2Minimo);

        Archivio.SalvaPreferenze(new Preferenze(R2Minimo: 0.95));
        Assert.Equal(0.95, Archivio.LeggiPreferenze().R2Minimo);

        Assert.Throws<ArgumentException>(() => Archivio.SalvaPreferenze(new Preferenze(R2Minimo: 1.2)));
        Archivio.ScriviImpostazione("R2Minimo", "0.2");
        Assert.Equal(0.9, Archivio.LeggiPreferenze().R2Minimo);
    }

    private void Serie(long sessione, long esercizio, double carico)
    {
        var campioni = Traiettoria.Squat(2).Campioni();
        var misure = AnalisiSerie.Analizza(campioni, new ParametriRilevamento(), carico + 80);
        Archivio.SalvaSerie(new SerieDaSalvare(sessione, esercizio, carico, StatoSerie.Completa, "serie", 0.1,
            MetricaPrincipale.Mpv, campioni, misure.Select(m => new RipetizioneArchiviata(m, false, 0)).ToList()));
    }
}
```

- [ ] **Passo 2: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~ArchivioProfiliTest"`
Atteso: la compilazione fallisce. Mancano `SalvaProfilo`, `ProfiloSalvato`, `R2Minimo`, `ProfiloId`, `LeggiSessione` e gli altri.

- [ ] **Passo 3: scrivere l'implementazione**

In `src/ErgoSpeed.Data/Modelli.cs`:

- sostituire il record `Preferenze` con:

```csharp
/// <summary>Impostazioni generali. SogliaPerdita come frazione (0,10 = 10%); R2Minimo dei profili (§10, §18).</summary>
public sealed record Preferenze(MetricaPrincipale Metrica = MetricaPrincipale.Mpv, double SogliaPerdita = 0.10,
    bool SegnaleAcustico = true, string? SimulatoreFile = null, double R2Minimo = 0.9);
```

  (rimuovere anche il commento `/// <summary>` che lo precedeva, che diceva solo della soglia);
- nel record `SerieDaSalvare` sostituire `string? FileOrigine = null, string? ImprontaOrigine = null);` con `string? FileOrigine = null, string? ImprontaOrigine = null, long? ProfiloId = null);`;
- nel record `SerieSalvata` sostituire `OrigineSerie Origine = OrigineSerie.Acquisita, string? FileOrigine = null);` con `OrigineSerie Origine = OrigineSerie.Acquisita, string? FileOrigine = null, long? ProfiloId = null);`;
- sostituire il record `FiltroSessioni` con:

```csharp
/// <summary>Filtri dello storico; A comprende tutto il giorno indicato.</summary>
public sealed record FiltroSessioni(long? AtletaId = null, long? EsercizioId = null, DateTime? Da = null, DateTime? A = null,
    long? SessioneId = null);
```

- sostituire il record `RiepilogoSessione` con:

```csharp
public sealed record RiepilogoSessione(long Id, long AtletaId, string NomeAtleta, DateTime DataOra, double MassaCorporeaKg,
    TipoSessione Tipo, string? Note, int NumeroSerie, string Esercizi, bool Importata, double? ZonaMinPercento = null,
    double? ZonaMaxPercento = null);
```

- aggiungere in fondo al file:

```csharp
/// <summary>Profilo carico-velocità con il forza-velocità ricavato dalla stessa sessione (se calcolabile). Data = misura.</summary>
public sealed record ProfiloSalvato(long Id, long AtletaId, long EsercizioId, DateTime Data, long? SessioneId,
    ErgoSpeed.Analysis.Profili.ProfiloCaricoVelocita CaricoVelocita, ErgoSpeed.Analysis.Profili.ProfiloForzaVelocita? ForzaVelocita);

/// <summary>Sessione con abbastanza carichi distinti di un esercizio per crearne il profilo.</summary>
public sealed record SessionePerProfilo(long SessioneId, DateTime DataOra, TipoSessione Tipo, int Carichi, bool ConProfilo);
```

In `src/ErgoSpeed.Data/Migrazioni.cs`, dopo la stringa del passo 3 (che finisce con `CREATE INDEX IX_Serie_ImprontaOrigine ON Serie (ImprontaOrigine);` e `""",`), aggiungere il passo 4:

```csharp
        """
        CREATE TABLE ProfiloCaricoVelocita (
            Id INTEGER PRIMARY KEY,
            AtletaId INTEGER NOT NULL REFERENCES Atleta(Id) ON DELETE CASCADE,
            EsercizioId INTEGER NOT NULL REFERENCES Esercizio(Id) ON DELETE CASCADE,
            Data TEXT NOT NULL,
            SessioneId INTEGER REFERENCES Sessione(Id) ON DELETE SET NULL,
            Metrica INTEGER NOT NULL, A REAL NOT NULL, B REAL NOT NULL, R2 REAL NOT NULL, MvtMs REAL NOT NULL,
            UnoRmKg REAL NOT NULL, CaricoMinKg REAL NOT NULL, CaricoMaxKg REAL NOT NULL, Punti TEXT NOT NULL);
        CREATE INDEX IX_ProfiloCaricoVelocita_Atleta ON ProfiloCaricoVelocita (AtletaId, EsercizioId, Data);
        CREATE TABLE ProfiloForzaVelocita (
            Id INTEGER PRIMARY KEY,
            ProfiloCaricoVelocitaId INTEGER NOT NULL UNIQUE REFERENCES ProfiloCaricoVelocita(Id) ON DELETE CASCADE,
            F0N REAL NOT NULL, V0Ms REAL NOT NULL, PmaxW REAL NOT NULL, Sfv REAL NOT NULL, R2 REAL NOT NULL,
            MassaCorporeaKg REAL NOT NULL, CaricoOttimaleKg REAL, Punti TEXT NOT NULL);
        ALTER TABLE Serie ADD COLUMN ProfiloId INTEGER REFERENCES ProfiloCaricoVelocita(Id) ON DELETE SET NULL;
        """,
```

Nota sulla specifica (§12): la tabella `ProfiloForzaVelocita` non ripete atleta, esercizio, data e sessione. Li prende dal profilo carico-velocità a cui è legata, perché i due profili nascono sempre insieme dalla stessa sessione (§11, "calcolo comune").

In `src/ErgoSpeed.Data/Archivio.cs`:

- dopo `private const string ChiaveSimulatore = "SimulatoreFile";` aggiungere `private const string ChiaveR2 = "R2Minimo";`;
- in `LeggiPreferenze`, prima di `return p;`, aggiungere:

```csharp
        if (double.TryParse(LeggiImpostazione(ChiaveR2), NumberStyles.Float, CultureInfo.InvariantCulture, out var r2)
            && r2 >= 0.5 && r2 <= 0.99)
            p = p with { R2Minimo = r2 };
```

- in `SalvaPreferenze`, dopo `ValidaSoglia(p.SogliaPerdita);`, aggiungere:

```csharp
        if (!(p.R2Minimo >= 0.5 && p.R2Minimo <= 0.99))
            throw new ArgumentException("R² minimo dei profili non valido: inserire un valore tra 0,50 e 0,99.");
```

  e prima della `}` che chiude il metodo:

```csharp
        ScriviImpostazione(ChiaveR2, p.R2Minimo.ToString("R", CultureInfo.InvariantCulture));
```

- dopo il metodo `ValidaMassa` aggiungere:

```csharp
    /// <summary>Zona obiettivo in % 1RM (§10): 40 ≤ min &lt; max ≤ 100.</summary>
    public static void ValidaZona(double minPercento, double maxPercento)
    {
        if (!(minPercento >= 40 && maxPercento <= 100 && minPercento < maxPercento))
            throw new ArgumentException("Zona obiettivo non valida: indicare due percentuali dell'1RM tra 40 e 100, la prima più bassa.");
    }
```

In `src/ErgoSpeed.Data/Archivio.Serie.cs`:

- sostituire l'intestazione e l'inserimento di `CreaSessione`:

```csharp
    public long CreaSessione(long atletaId, DateTime dataOra, double massaCorporeaKg,
        TipoSessione tipo = TipoSessione.Allenamento, string? note = null)
    {
        ValidaMassa(massaCorporeaKg);
        using var c = Apri();
        using var t = c.BeginTransaction();
        using var cmd = Comando(c, t,
            "INSERT INTO Sessione (AtletaId, DataOra, MassaCorporeaKg, Tipo, Note) VALUES ($a, $d, $m, $t, $n) RETURNING Id",
            ("$a", atletaId), ("$d", dataOra.ToString(FormatoDataOra, CultureInfo.InvariantCulture)),
            ("$m", massaCorporeaKg), ("$t", (int)tipo), ("$n", Vuoto(note)));
```

  con:

```csharp
    public long CreaSessione(long atletaId, DateTime dataOra, double massaCorporeaKg,
        TipoSessione tipo = TipoSessione.Allenamento, string? note = null, double? zonaMinPercento = null,
        double? zonaMaxPercento = null)
    {
        ValidaMassa(massaCorporeaKg);
        if (zonaMinPercento is not null || zonaMaxPercento is not null)
        {
            if (zonaMinPercento is not { } zMin || zonaMaxPercento is not { } zMax)
                throw new ArgumentException("Zona obiettivo incompleta: indicare sia il minimo sia il massimo.");
            ValidaZona(zMin, zMax);
        }
        using var c = Apri();
        using var t = c.BeginTransaction();
        using var cmd = Comando(c, t,
            "INSERT INTO Sessione (AtletaId, DataOra, MassaCorporeaKg, Tipo, Note, ZonaMinPercento, ZonaMaxPercento) " +
            "VALUES ($a, $d, $m, $t, $n, $zmin, $zmax) RETURNING Id",
            ("$a", atletaId), ("$d", dataOra.ToString(FormatoDataOra, CultureInfo.InvariantCulture)),
            ("$m", massaCorporeaKg), ("$t", (int)tipo), ("$n", Vuoto(note)), ("$zmin", zonaMinPercento),
            ("$zmax", zonaMaxPercento));
```

- in `SalvaSerie` sostituire `"Origine, FileOrigine, ImprontaOrigine) VALUES ($s, $e, $c, $o, $st, $r, $so, $m, $or, $f, $h) RETURNING Id",` con `"Origine, FileOrigine, ImprontaOrigine, ProfiloId) VALUES ($s, $e, $c, $o, $st, $r, $so, $m, $or, $f, $h, $p) RETURNING Id",`, e `("$f", s.FileOrigine), ("$h", s.ImprontaOrigine));` con `("$f", s.FileOrigine), ("$h", s.ImprontaOrigine), ("$p", s.ProfiloId));`;
- in `LeggiSerie` sostituire `"k.Dati, k.VersioneFormato, s.Origine, s.FileOrigine " +` con `"k.Dati, k.VersioneFormato, s.Origine, s.FileOrigine, s.ProfiloId " +`, e `(OrigineSerie)r.GetInt32(10), r.IsDBNull(11) ? null : r.GetString(11));` con `(OrigineSerie)r.GetInt32(10), r.IsDBNull(11) ? null : r.GetString(11), r.IsDBNull(12) ? null : r.GetInt64(12));`.

In `src/ErgoSpeed.Data/Archivio.Storico.cs`, nel metodo `Sessioni`:

- sostituire `EXISTS (SELECT 1 FROM Serie s WHERE s.SessioneId = se.Id AND s.Origine <> 0)` con `EXISTS (SELECT 1 FROM Serie s WHERE s.SessioneId = se.Id AND s.Origine <> 0), se.ZonaMinPercento, se.ZonaMaxPercento`;
- sostituire `WHERE ($a IS NULL OR se.AtletaId = $a)` con `WHERE ($a IS NULL OR se.AtletaId = $a) AND ($id IS NULL OR se.Id = $id)`;
- sostituire `("$limite", limite ?? -1));` con `("$limite", limite ?? -1), ("$id", f.SessioneId));`;
- sostituire `r.GetInt64(9) != 0));` con `r.GetInt64(9) != 0, r.IsDBNull(10) ? null : r.GetDouble(10), r.IsDBNull(11) ? null : r.GetDouble(11)));`;
- dopo il metodo `Sessioni` aggiungere:

```csharp
    public RiepilogoSessione LeggiSessione(long sessioneId) =>
        Sessioni(new FiltroSessioni(SessioneId: sessioneId)).SingleOrDefault()
        ?? throw new KeyNotFoundException($"Sessione {sessioneId} non trovata.");
```

`src/ErgoSpeed.Data/Archivio.Profili.cs`:

```csharp
using System.Globalization;
using System.Text.Json;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.Data;

public sealed partial class Archivio
{
    private const string SelezioneProfili =
        "SELECT p.Id, p.AtletaId, p.EsercizioId, p.Data, p.SessioneId, p.Metrica, p.A, p.B, p.R2, p.MvtMs, p.UnoRmKg, " +
        "p.CaricoMinKg, p.CaricoMaxKg, p.Punti, f.F0N, f.V0Ms, f.PmaxW, f.Sfv, f.R2, f.MassaCorporeaKg, " +
        "f.CaricoOttimaleKg, f.Punti " +
        "FROM ProfiloCaricoVelocita p LEFT JOIN ProfiloForzaVelocita f ON f.ProfiloCaricoVelocitaId = p.Id ";

    /// <summary>Salva i due profili in una sola transazione; restituisce l'Id del profilo carico-velocità.</summary>
    public long SalvaProfilo(long atletaId, long esercizioId, DateTime data, long? sessioneId,
        ProfiloCaricoVelocita caricoVelocita, ProfiloForzaVelocita? forzaVelocita)
    {
        using var c = Apri();
        using var t = c.BeginTransaction();
        using var cv = Comando(c, t,
            "INSERT INTO ProfiloCaricoVelocita (AtletaId, EsercizioId, Data, SessioneId, Metrica, A, B, R2, MvtMs, UnoRmKg, " +
            "CaricoMinKg, CaricoMaxKg, Punti) VALUES ($a, $e, $d, $s, $m, $pa, $pb, $r2, $mvt, $rm, $min, $max, $punti) " +
            "RETURNING Id",
            ("$a", atletaId), ("$e", esercizioId), ("$d", data.ToString(FormatoDataOra, CultureInfo.InvariantCulture)),
            ("$s", sessioneId), ("$m", (int)caricoVelocita.Metrica), ("$pa", caricoVelocita.A), ("$pb", caricoVelocita.B),
            ("$r2", caricoVelocita.R2), ("$mvt", caricoVelocita.MvtMs), ("$rm", caricoVelocita.UnoRmKg),
            ("$min", caricoVelocita.CaricoMinKg), ("$max", caricoVelocita.CaricoMaxKg),
            ("$punti", JsonSerializer.Serialize(caricoVelocita.Punti)));
        long id = (long)cv.ExecuteScalar()!;
        if (forzaVelocita is { } fv)
        {
            using var f = Comando(c, t,
                "INSERT INTO ProfiloForzaVelocita (ProfiloCaricoVelocitaId, F0N, V0Ms, PmaxW, Sfv, R2, MassaCorporeaKg, " +
                "CaricoOttimaleKg, Punti) VALUES ($p, $f0, $v0, $pmax, $sfv, $r2, $mc, $ott, $punti)",
                ("$p", id), ("$f0", fv.F0N), ("$v0", fv.V0Ms), ("$pmax", fv.PmaxW), ("$sfv", fv.Sfv), ("$r2", fv.R2),
                ("$mc", fv.MassaCorporeaKg),
                ("$ott", double.IsFinite(fv.CaricoOttimaleKg) ? fv.CaricoOttimaleKg : (double?)null),
                ("$punti", JsonSerializer.Serialize(fv.Punti)));
            f.ExecuteNonQuery();
        }
        t.Commit();
        return id;
    }

    /// <summary>Profili dell'atleta per l'esercizio, dal più recente.</summary>
    public IReadOnlyList<ProfiloSalvato> Profili(long atletaId, long esercizioId) =>
        LeggiProfili("WHERE p.AtletaId = $a AND p.EsercizioId = $e ORDER BY p.Data DESC, p.Id DESC",
            ("$a", atletaId), ("$e", esercizioId));

    public ProfiloSalvato? UltimoProfilo(long atletaId, long esercizioId) =>
        LeggiProfili("WHERE p.AtletaId = $a AND p.EsercizioId = $e ORDER BY p.Data DESC, p.Id DESC LIMIT 1",
            ("$a", atletaId), ("$e", esercizioId)).SingleOrDefault();

    /// <summary>L'ultimo profilo dell'atleta per ogni esercizio (confronto tra esercizi, scheda atleta).</summary>
    public IReadOnlyList<ProfiloSalvato> UltimiProfili(long atletaId) =>
        LeggiProfili(
            "WHERE p.AtletaId = $a AND p.Id = (SELECT q.Id FROM ProfiloCaricoVelocita q WHERE q.AtletaId = p.AtletaId " +
            "AND q.EsercizioId = p.EsercizioId ORDER BY q.Data DESC, q.Id DESC LIMIT 1) ORDER BY p.EsercizioId",
            ("$a", atletaId));

    /// <summary>Elimina il profilo e il suo forza-velocità; le serie che lo usavano restano con ProfiloId null.</summary>
    public void EliminaProfilo(long profiloId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, "DELETE FROM ProfiloCaricoVelocita WHERE Id = $id", ("$id", profiloId));
        cmd.ExecuteNonQuery();
    }

    /// <summary>Sessioni dell'atleta con almeno CarichiMinimi carichi distinti dell'esercizio, dalla più recente.</summary>
    public IReadOnlyList<SessionePerProfilo> SessioniPerProfilo(long atletaId, long esercizioId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            """
            SELECT se.Id, se.DataOra, se.Tipo, COUNT(DISTINCT ROUND(s.CaricoKg, 2)),
                   EXISTS (SELECT 1 FROM ProfiloCaricoVelocita p WHERE p.SessioneId = se.Id AND p.EsercizioId = $e)
            FROM Sessione se JOIN Serie s ON s.SessioneId = se.Id AND s.EsercizioId = $e
            WHERE se.AtletaId = $a
            GROUP BY se.Id
            HAVING COUNT(DISTINCT ROUND(s.CaricoKg, 2)) >= $min
            ORDER BY se.DataOra DESC, se.Id DESC
            """,
            ("$a", atletaId), ("$e", esercizioId), ("$min", CalcoloProfili.CarichiMinimi));
        using var r = cmd.ExecuteReader();
        var elenco = new List<SessionePerProfilo>();
        while (r.Read())
        {
            elenco.Add(new SessionePerProfilo(r.GetInt64(0), LeggiDataOra(r.GetString(1)), (TipoSessione)r.GetInt32(2),
                r.GetInt32(3), r.GetInt64(4) != 0));
        }
        return elenco;
    }

    private IReadOnlyList<ProfiloSalvato> LeggiProfili(string condizione, params (string, object?)[] parametri)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, SelezioneProfili + condizione, parametri);
        using var r = cmd.ExecuteReader();
        var elenco = new List<ProfiloSalvato>();
        while (r.Read()) elenco.Add(LeggiProfilo(r));
        return elenco;
    }

    private static ProfiloSalvato LeggiProfilo(SqliteDataReader r)
    {
        var cv = new ProfiloCaricoVelocita((MetricaPrincipale)r.GetInt32(5), r.GetDouble(6), r.GetDouble(7), r.GetDouble(8),
            r.GetDouble(9), r.GetDouble(10), r.GetDouble(11), r.GetDouble(12),
            JsonSerializer.Deserialize<List<PuntoCaricoVelocita>>(r.GetString(13)) ?? []);
        ProfiloForzaVelocita? fv = r.IsDBNull(14)
            ? null
            : new ProfiloForzaVelocita(r.GetDouble(14), r.GetDouble(15), r.GetDouble(16), r.GetDouble(17), r.GetDouble(18),
                r.GetDouble(19), r.IsDBNull(20) ? double.NaN : r.GetDouble(20),
                JsonSerializer.Deserialize<List<PuntoForzaVelocita>>(r.GetString(21)) ?? []);
        return new ProfiloSalvato(r.GetInt64(0), r.GetInt64(1), r.GetInt64(2), LeggiDataOra(r.GetString(3)),
            r.IsDBNull(4) ? null : r.GetInt64(4), cv, fv);
    }
}
```

- [ ] **Passo 4: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~ArchivioProfiliTest"`, poi `dotnet test` e `dotnet build`.
Atteso: 8 test superati, suite completa verde, 0 avvisi.

- [ ] **Passo 5: commit**

```powershell
git add -A
git commit -m "ErgoSpeed.Data: migrazione 4 con i profili carico-velocità e forza-velocità, zona della sessione, R² minimo" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 2: Analisi e `ErgoSpeed.Live`: creazione dei profili, profilo come riferimento, zone, ritardo dal vivo

**File:**
- Modificare: `src/ErgoSpeed.Analysis/Profili/CalcoloProfili.cs`, `src/ErgoSpeed.Analysis/Ripetizioni/ParametriRilevamento.cs`, `src/ErgoSpeed.Live/SessioneAllenamento.cs`.
- Creare: `src/ErgoSpeed.Live/CreazioneProfilo.cs`.
- Test: `tests/ErgoSpeed.Tests/CreazioneProfiloTest.cs`; aggiunte in `CalcoloProfiliTest.cs`, `SerieDalVivoTest.cs`, `SessioneAllenamentoTest.cs`.

**Interfacce:**
- Usa: Task 1 (`SalvaProfilo`, `Profili`, `UltimoProfilo`, `LeggiSessione`, `SerieDellaSessione`, `LeggiSerie`, `ValidaZona`, `R2Minimo`, `ProfiloId`); piano 1 (`CalcoloProfili`, `PerditaVelocita`, `ImpostazioniPerdita(Soglia, MargineGiallo, R2Minimo)`).
- Produce:
  - `ProfiloCaricoVelocita.IntervalloVelocita(double minPercento, double maxPercento) : (double MinMs, double MaxMs)`;
  - `ParametriRilevamento.AttesaCampioneFermoS` predefinito 0,10 s;
  - `EsitoProfilo(ProfiloSalvato Profilo, string? AvvisoForzaVelocita)` e `CreazioneProfilo(Archivio).Crea(long sessioneId, Esercizio esercizio, MetricaPrincipale metrica) : EsitoProfilo`;
  - in `SessioneAllenamento`:
    - nuovi parametri finali del costruttore `TipoSessione tipo = TipoSessione.Allenamento, (double MinPercento, double MaxPercento)? zonaObiettivo = null`;
    - proprietà `Tipo`, `ZonaObiettivoPercento`, `ProfiloSerieCorrente : ProfiloSalvato?`.
- **Regole:**
  - **punti del profilo** (§10, §11): solo le ripetizioni non escluse delle serie dell'esercizio scelto. Carico-velocità: la metrica principale, se c'è (non NaN). Forza-velocità: MPV e forza media propulsiva, se ci sono. La scelta della ripetizione migliore per carico la fa già `CalcoloProfili`;
  - **errore del carico-velocità** (meno di 3 carichi, retta che non scende, 1RM non valido): `ArgumentException` con il motivo, niente salvato;
  - **errore del solo forza-velocità:** si salva il carico-velocità e l'avviso spiega perché manca il forza-velocità;
  - **riferimento:** in una sessione di allenamento la serie riceve l'ultimo profilo dell'atleta per l'esercizio. `PerditaVelocita` (piano 1) decide se usarlo, con le regole del §9 e l'R² minimo delle preferenze. In una sessione di profilo non si passa nessun profilo;
  - **zona:** si applica solo con un profilo con la stessa metrica e R² non sotto il minimo. Al carico più alto corrisponde la velocità più bassa;
  - **serie salvata:** con `ProfiloId` se il riferimento usato è stato il profilo; la sessione si salva con tipo e zona.

- [ ] **Passo 1: scrivere i test che devono fallire**

Aggiungere in fondo alla classe `CalcoloProfiliTest` (`tests/ErgoSpeed.Tests/CalcoloProfiliTest.cs`):

```csharp
    [Fact]
    public void IntervalloVelocita_DallaPercentualePiuAltaAllaPiuBassa()
    {
        // v = 1,5 − 0,01·carico; MVT 0,30 → 1RM 120 kg; 70–80% = 84–96 kg → 0,54–0,66 m/s
        var profilo = new ProfiloCaricoVelocita(MetricaPrincipale.Mpv, 1.5, -0.01, 1, 0.30, 120, 60, 100, []);

        var (min, max) = profilo.IntervalloVelocita(70, 80);

        Assert.Equal(0.54, min, 9);
        Assert.Equal(0.66, max, 9);
    }
```

Se nel file mancano, aggiungere in cima `using ErgoSpeed.Analysis.Profili;` e `using ErgoSpeed.Analysis.Ripetizioni;`.

Aggiungere in fondo alla classe `SerieDalVivoTest`:

```csharp
    [Fact]
    public async Task RitardoDalVivo_RipetizioneVisibileEntro150msDallaFineDellaSalita()
    {
        // §3: valore mostrato entro 200 ms dalla fine della ripetizione; aggiornamento ogni 50 ms come nell'interfaccia
        var sensore = new SensoreFinto();
        double adesso = 0;
        var serie = new SerieDalVivo(sensore, Impostazioni, () => adesso);
        await serie.AvviaAsync();
        var campioni = Traiettoria.Squat(3).Campioni();
        var ritardi = new List<double>();
        double inviatoFinoA = double.NegativeInfinity;
        for (int passo = 1; passo <= 150; passo++)
        {
            double t = passo * 0.05;
            inviatoFinoA = sensore.EmettiFinoA(campioni, t, inviatoFinoA);
            adesso = t;
            serie.Aggiorna();
            int viste = serie.Ripetizioni.Count;
            // la salita della ripetizione k (da 0) finisce a 2,2 + 2,2k secondi
            while (ritardi.Count < viste) ritardi.Add(t - (2.2 + 2.2 * ritardi.Count));
        }

        Assert.Equal(3, ritardi.Count);
        Assert.All(ritardi, r => Assert.InRange(r, 0, 0.15));
    }
```

`tests/ErgoSpeed.Tests/CreazioneProfiloTest.cs`:

```csharp
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class CreazioneProfiloTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();
    private readonly long _atleta;
    private readonly long _sessione;

    public CreazioneProfiloTest()
    {
        _atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        _sessione = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 11, 12, 18, 0, 0), 80, TipoSessione.Profilo);
    }

    public void Dispose() => _db.Dispose();

    private Esercizio Squat => _db.Esercizio("Squat");

    /// <summary>Ripetizione con MPV e velocità media date; forza media propulsiva da F = 2000 − 1000·MPV.</summary>
    private static Ripetizione Rip(int numero, double mpv, double vMedia, bool conPropulsiva = true) =>
        new(numero,
            new MisureFase(VersoFase.Concentrica, 0, 500, 0.5, vMedia, vMedia * 1.8, 0.2, 300),
            conPropulsiva
                ? new MisurePropulsive(0.4, 0.8, mpv, 2000 - 1000 * mpv, 1000, 2000)
                : new MisurePropulsive(double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN),
            null);

    private void Serie(double carico, params (Ripetizione Rip, bool Esclusa)[] ripetizioni) =>
        Serie(Squat.Id, carico, ripetizioni);

    private void Serie(long esercizio, double carico, params (Ripetizione Rip, bool Esclusa)[] ripetizioni) =>
        _db.Archivio.SalvaSerie(new SerieDaSalvare(_sessione, esercizio, carico, StatoSerie.Completa, "serie", 0.1,
            MetricaPrincipale.Mpv, [], ripetizioni.Select(r => new RipetizioneArchiviata(r.Rip, r.Esclusa, 0)).ToList()));

    [Fact]
    public void TreCarichi_ProfiliCaricoEForzaVelocitaSalvatiConLaDataDellaSessione()
    {
        // MPV migliore per carico: 60 → 1,0; 100 → 0,8; 140 → 0,6 (v = 1,3 − 0,005·carico; 1RM a 0,30 = 200 kg)
        Serie(60, (Rip(1, 0.95, 0.80), false), (Rip(2, 1.0, 0.85), false));
        Serie(100, (Rip(1, 0.8, 0.70), false), (Rip(2, 0.95, 0.9), true));
        Serie(140, (Rip(1, 0.6, 0.50), false));

        var esito = new CreazioneProfilo(_db.Archivio).Crea(_sessione, Squat, MetricaPrincipale.Mpv);

        Assert.Null(esito.AvvisoForzaVelocita);
        var p = esito.Profilo;
        Assert.Equal((_atleta, Squat.Id, new DateTime(2026, 11, 12, 18, 0, 0), (long?)_sessione),
            (p.AtletaId, p.EsercizioId, p.Data, p.SessioneId));
        Assert.Equal(-0.005, p.CaricoVelocita.B, 9);
        Assert.Equal(200, p.CaricoVelocita.UnoRmKg, 6);
        Assert.Equal(1, p.CaricoVelocita.R2, 9);
        Assert.Equal(2000, p.ForzaVelocita!.F0N, 6);
        Assert.Equal(2, p.ForzaVelocita.V0Ms, 6);
        Assert.Equal(80, p.ForzaVelocita.MassaCorporeaKg);
        Assert.Equal(p.Id, _db.Archivio.UltimoProfilo(_atleta, Squat.Id)!.Id);
    }

    [Fact]
    public void MenoDiTreCarichi_ErroreENienteSalvato()
    {
        Serie(60, (Rip(1, 1.0, 0.85), false));
        Serie(100, (Rip(1, 0.8, 0.70), false));
        Serie(_db.Esercizio("Panca piana").Id, 140, (Rip(1, 0.6, 0.5), false));

        var errore = Assert.Throws<ArgumentException>(
            () => new CreazioneProfilo(_db.Archivio).Crea(_sessione, Squat, MetricaPrincipale.Mpv));

        Assert.Contains("almeno 3 carichi", errore.Message);
        Assert.Empty(_db.Archivio.Profili(_atleta, Squat.Id));
    }

    [Fact]
    public void SerieDaRiepilogoSenzaMpv_ConVelocitaMediaSoloCaricoVelocitaConAvviso()
    {
        Serie(60, (Rip(1, 0, 0.85, conPropulsiva: false), false));
        Serie(100, (Rip(1, 0, 0.65, conPropulsiva: false), false));
        Serie(140, (Rip(1, 0, 0.45, conPropulsiva: false), false));
        var creazione = new CreazioneProfilo(_db.Archivio);

        Assert.Throws<ArgumentException>(() => creazione.Crea(_sessione, Squat, MetricaPrincipale.Mpv));
        var esito = creazione.Crea(_sessione, Squat, MetricaPrincipale.VelocitaMedia);

        Assert.Equal(MetricaPrincipale.VelocitaMedia, esito.Profilo.CaricoVelocita.Metrica);
        Assert.Null(esito.Profilo.ForzaVelocita);
        Assert.StartsWith("Profilo forza-velocità non calcolato", esito.AvvisoForzaVelocita);
        Assert.Single(_db.Archivio.Profili(_atleta, Squat.Id));
    }
}
```

Aggiungere in fondo alla classe `SessioneAllenamentoTest`:

```csharp
    /// <summary>Profilo dello squat di _atleta: v = 1,5 − 0,008·carico su 60–140 kg, R² 1, 1RM 150 kg.</summary>
    private ProfiloSalvato ProfiloSquat(MetricaPrincipale metrica = MetricaPrincipale.Mpv)
    {
        var cv = ErgoSpeed.Analysis.Profili.CalcoloProfili.CaricoVelocita(
            new[] { 60.0, 100, 140 }.Select(c => new ErgoSpeed.Analysis.Profili.PuntoCaricoVelocita(c, 1.5 - 0.008 * c)),
            0.30, metrica);
        _db.Archivio.SalvaProfilo(_atleta.Id, _db.Esercizio("Squat").Id, new DateTime(2026, 11, 12), null, cv, null);
        return _db.Archivio.UltimoProfilo(_atleta.Id, _db.Esercizio("Squat").Id)!;
    }

    [Fact]
    public async Task ConProfiloValido_RiferimentoDalProfiloESalvatoNellaSerie()
    {
        var profilo = ProfiloSquat();
        var sessione = Crea();

        var serie = await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze());
        _sensore.EmettiFinoA(Traiettoria.Squat(2).Campioni(), double.MaxValue);
        var registrata = await sessione.FermaSerieAsync();

        Assert.Equal(profilo.Id, sessione.ProfiloSerieCorrente!.Id);
        Assert.NotNull(serie.Impostazioni.Profilo);
        var salvata = _db.Archivio.LeggiSerie(registrata!.SerieId);
        Assert.Equal(("profilo", (long?)profilo.Id), (salvata.Riferimento, salvata.ProfiloId));
    }

    [Fact]
    public async Task CaricoFuoriDalProfilo_RiferimentoSerieENessunProfiloId()
    {
        ProfiloSquat();
        var sessione = Crea();

        await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 180, new Preferenze());
        _sensore.EmettiFinoA(Traiettoria.Squat(2).Campioni(), double.MaxValue);
        var registrata = await sessione.FermaSerieAsync();

        var salvata = _db.Archivio.LeggiSerie(registrata!.SerieId);
        Assert.Equal(("serie", (long?)null), (salvata.Riferimento, salvata.ProfiloId));
    }

    [Fact]
    public async Task SessioneDiProfilo_NessunProfiloComeRiferimentoETipoSalvato()
    {
        ProfiloSquat();
        var sessione = new SessioneAllenamento(_db.Archivio, _sensore, _atleta, 80, _emergenza,
            () => new DateTime(2026, 12, 7, 18, 0, 0), () => 100, tipo: TipoSessione.Profilo);

        var serie = await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze());
        _sensore.EmettiFinoA(Traiettoria.Squat(2).Campioni(), double.MaxValue);
        await sessione.FermaSerieAsync();

        Assert.Null(serie.Impostazioni.Profilo);
        Assert.Null(sessione.ProfiloSerieCorrente);
        Assert.Equal(TipoSessione.Profilo, _db.Archivio.LeggiSessione(sessione.SessioneId!.Value).Tipo);
    }

    [Fact]
    public async Task ZonaObiettivo_TrasformataInVelocitaDalProfiloESalvataNellaSessione()
    {
        var profilo = ProfiloSquat();
        var sessione = new SessioneAllenamento(_db.Archivio, _sensore, _atleta, 80, _emergenza,
            () => new DateTime(2026, 12, 7, 18, 0, 0), () => 100, zonaObiettivo: (70, 80));

        var serie = await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze());
        _sensore.EmettiFinoA(Traiettoria.Squat(2).Campioni(), double.MaxValue);
        await sessione.FermaSerieAsync();

        Assert.Equal(profilo.CaricoVelocita.IntervalloVelocita(70, 80), serie.Impostazioni.ZonaObiettivo);
        var letta = _db.Archivio.LeggiSessione(sessione.SessioneId!.Value);
        Assert.Equal((70.0, 80.0), (letta.ZonaMinPercento!.Value, letta.ZonaMaxPercento!.Value));
    }

    [Fact]
    public async Task ZonaSenzaProfiloUtilizzabile_NessunaZona_R2MinimoDallePreferenze()
    {
        ProfiloSquat(MetricaPrincipale.VelocitaMedia);
        var sessione = new SessioneAllenamento(_db.Archivio, _sensore, _atleta, 80, _emergenza,
            () => new DateTime(2026, 12, 7, 18, 0, 0), () => 100, zonaObiettivo: (70, 80));

        var serie = await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze(R2Minimo: 0.97));

        Assert.Null(serie.Impostazioni.ZonaObiettivo);
        Assert.Equal(0.97, serie.Impostazioni.Perdita.R2Minimo);
    }

    [Theory]
    [InlineData(80, 70)]
    [InlineData(30, 70)]
    [InlineData(70, 110)]
    public void ZonaNonValida_RifiutataSubito(double min, double max)
    {
        Assert.Throws<ArgumentException>(() => new SessioneAllenamento(_db.Archivio, _sensore, _atleta, 80,
            zonaObiettivo: (min, max)));
    }
```

- [ ] **Passo 2: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~CreazioneProfiloTest|FullyQualifiedName~CalcoloProfiliTest|FullyQualifiedName~SerieDalVivoTest|FullyQualifiedName~SessioneAllenamentoTest"`
Atteso: la compilazione fallisce, perché mancano `CreazioneProfilo`, `IntervalloVelocita`, `ProfiloSerieCorrente` e i parametri `tipo` e `zonaObiettivo`.

Il test del ritardo da solo compilerebbe già, ma il progetto di test non compila finché mancano le altre parti. Il suo RED si vede così:
1. scrivere per primo il test del ritardo, da solo;
2. eseguire `dotnet test --filter "FullyQualifiedName~RitardoDalVivo"`. Atteso: fallisce con ritardi di circa 0,2 s (`AttesaCampioneFermoS` ancora a 0,20);
3. scrivere gli altri test e andare avanti.

- [ ] **Passo 3: scrivere l'implementazione**

In `src/ErgoSpeed.Analysis/Ripetizioni/ParametriRilevamento.cs` sostituire `public double AttesaCampioneFermoS { get; init; } = 0.20;` con `public double AttesaCampioneFermoS { get; init; } = 0.10;`. Il sensore manda un campione per ogni millimetro: 0,1 s senza campioni vuol dire meno di 1 cm/s, sotto la soglia di movimento di 0,05 m/s.

In `src/ErgoSpeed.Analysis/Profili/CalcoloProfili.cs`, nel record `ProfiloCaricoVelocita`, dopo il metodo `Contiene` aggiungere:

```csharp
    /// <summary>Velocità della zona tra minPercento e maxPercento dell'1RM (§10): al carico più alto la velocità più bassa.</summary>
    public (double MinMs, double MaxMs) IntervalloVelocita(double minPercento, double maxPercento) =>
        (VelocitaPrevista(UnoRmKg * maxPercento / 100), VelocitaPrevista(UnoRmKg * minPercento / 100));
```

`src/ErgoSpeed.Live/CreazioneProfilo.cs`:

```csharp
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;

namespace ErgoSpeed.Live;

/// <summary>AvvisoForzaVelocita: perché manca il profilo forza-velocità (null se c'è).</summary>
public sealed record EsitoProfilo(ProfiloSalvato Profilo, string? AvvisoForzaVelocita);

/// <summary>
/// Profili carico-velocità e forza-velocità da una sessione salvata (§10, §11, "calcolo comune"): punti dalle ripetizioni
/// non escluse delle serie dell'esercizio; la ripetizione migliore per carico la sceglie CalcoloProfili.
/// </summary>
public sealed class CreazioneProfilo(Archivio archivio)
{
    public EsitoProfilo Crea(long sessioneId, Esercizio esercizio, MetricaPrincipale metrica)
    {
        var sessione = archivio.LeggiSessione(sessioneId);
        var puntiCv = new List<PuntoCaricoVelocita>();
        var puntiFv = new List<PuntoForzaVelocita>();
        foreach (var riepilogo in archivio.SerieDellaSessione(sessioneId).Where(s => s.EsercizioId == esercizio.Id))
        {
            var serie = archivio.LeggiSerie(riepilogo.Id);
            foreach (var misure in serie.Ripetizioni.Where(r => !r.Esclusa).Select(r => r.Misure))
            {
                double valore = misure.Valore(metrica);
                if (double.IsFinite(valore)) puntiCv.Add(new PuntoCaricoVelocita(serie.CaricoKg, valore));
                var p = misure.Propulsiva;
                if (double.IsFinite(p.MpvMs) && double.IsFinite(p.ForzaMediaN))
                    puntiFv.Add(new PuntoForzaVelocita(serie.CaricoKg, p.ForzaMediaN, p.MpvMs));
            }
        }

        // ArgumentException con il motivo (meno di 3 carichi, retta che non scende, 1RM non valido): niente salvato
        var caricoVelocita = CalcoloProfili.CaricoVelocita(puntiCv, esercizio.MvtMs, metrica);
        ProfiloForzaVelocita? forzaVelocita = null;
        string? avviso = null;
        try
        {
            forzaVelocita = CalcoloProfili.ForzaVelocita(puntiFv, sessione.MassaCorporeaKg);
        }
        catch (ArgumentException e)
        {
            avviso = $"Profilo forza-velocità non calcolato: {e.Message}";
        }

        long id = archivio.SalvaProfilo(sessione.AtletaId, esercizio.Id, sessione.DataOra, sessioneId, caricoVelocita,
            forzaVelocita);
        return new EsitoProfilo(archivio.Profili(sessione.AtletaId, esercizio.Id).Single(p => p.Id == id), avviso);
    }
}
```

In `src/ErgoSpeed.Live/SessioneAllenamento.cs`:

- sostituire la firma e il corpo del costruttore:

```csharp
    public SessioneAllenamento(Archivio archivio, ISensore sensore, Atleta atleta, double massaCorporeaKg,
        string? cartellaEmergenza = null, Func<DateTime>? adesso = null, Func<double>? orologioSerie = null,
        ILogDiagnostica? log = null)
    {
        _log = log ?? LogNullo.Istanza;
        Archivio.ValidaMassa(massaCorporeaKg);
```

  con:

```csharp
    public SessioneAllenamento(Archivio archivio, ISensore sensore, Atleta atleta, double massaCorporeaKg,
        string? cartellaEmergenza = null, Func<DateTime>? adesso = null, Func<double>? orologioSerie = null,
        ILogDiagnostica? log = null, TipoSessione tipo = TipoSessione.Allenamento,
        (double MinPercento, double MaxPercento)? zonaObiettivo = null)
    {
        _log = log ?? LogNullo.Istanza;
        Archivio.ValidaMassa(massaCorporeaKg);
        if (zonaObiettivo is { } z) Archivio.ValidaZona(z.MinPercento, z.MaxPercento);
        Tipo = tipo;
        ZonaObiettivoPercento = zonaObiettivo;
```

- dopo `public double MassaCorporeaKg { get; }` aggiungere:

```csharp
    public TipoSessione Tipo { get; }

    /// <summary>Zona obiettivo in % 1RM; diventa un intervallo di velocità solo con un profilo utilizzabile.</summary>
    public (double MinPercento, double MaxPercento)? ZonaObiettivoPercento { get; }

    /// <summary>Profilo passato alla serie corrente (null: nessun profilo o sessione di profilo).</summary>
    public ProfiloSalvato? ProfiloSerieCorrente { get; private set; }
```

- in `AvviaSerieAsync` sostituire:

```csharp
        var impostazioni = new ImpostazioniSerie(parametri, caricoKg,
            caricoKg + esercizio.QuotaMassaCorporea * MassaCorporeaKg, preferenze.Metrica, new ImpostazioniPerdita(soglia));
```

  con:

```csharp
        // in una sessione di profilo si cercano carichi nuovi: il riferimento è la serie, non il profilo precedente
        var profilo = Tipo == TipoSessione.Profilo ? null : _archivio.UltimoProfilo(Atleta.Id, esercizio.Id);
        (double MinMs, double MaxMs)? zona = null;
        if (ZonaObiettivoPercento is { } z && profilo?.CaricoVelocita is { } cv && cv.Metrica == preferenze.Metrica
            && cv.R2 >= preferenze.R2Minimo)
            zona = cv.IntervalloVelocita(z.MinPercento, z.MaxPercento);
        var impostazioni = new ImpostazioniSerie(parametri, caricoKg,
            caricoKg + esercizio.QuotaMassaCorporea * MassaCorporeaKg, preferenze.Metrica,
            new ImpostazioniPerdita(soglia, R2Minimo: preferenze.R2Minimo), profilo?.CaricoVelocita, zona);
        long? profiloId = profilo?.Id;
```

- sempre in `AvviaSerieAsync` sostituire `_salvataggi.ContinueWith(_ => Salva(serie, esercizio, esito), TaskScheduler.Default);` con `_salvataggi.ContinueWith(_ => Salva(serie, esercizio, esito, profiloId), TaskScheduler.Default);`, e `_esercizioCorrente = esercizio;` con:

```csharp
        _esercizioCorrente = esercizio;
        ProfiloSerieCorrente = profilo;
```

- in `FermaSerieAsync` sostituire `return Salva(serie, _esercizioCorrente!, esito);` con `return Salva(serie, _esercizioCorrente!, esito, ProfiloSerieCorrente?.Id);`;
- sostituire la firma `private SerieRegistrata? Salva(SerieDalVivo serie, Esercizio esercizio, EsitoSerie esito)` con `private SerieRegistrata? Salva(SerieDalVivo serie, Esercizio esercizio, EsitoSerie esito, long? profiloId)`;
- in `Salva` sostituire `_sessioneId ??= _archivio.CreaSessione(Atleta.Id, _adesso(), MassaCorporeaKg);` con:

```csharp
                _sessioneId ??= _archivio.CreaSessione(Atleta.Id, _adesso(), MassaCorporeaKg, Tipo, null,
                    ZonaObiettivoPercento?.MinPercento, ZonaObiettivoPercento?.MaxPercento);
```

- e `esito.Ripetizioni.Select(r => new RipetizioneArchiviata(r.Misure, r.Esclusa, r.Perdita?.Perdita)).ToList()));` con:

```csharp
                    esito.Ripetizioni.Select(r => new RipetizioneArchiviata(r.Misure, r.Esclusa, r.Perdita?.Perdita)).ToList(),
                    ProfiloId: riferimento == "profilo" ? profiloId : null));
```

- [ ] **Passo 4: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~CreazioneProfiloTest|FullyQualifiedName~CalcoloProfiliTest|FullyQualifiedName~SerieDalVivoTest|FullyQualifiedName~SessioneAllenamentoTest"`, poi `dotnet test` tre volte (test che dipendono dai tempi).
Atteso: tutti verdi, compresi i test esistenti di rilevamento con il nuovo `AttesaCampioneFermoS`. Se un test esistente fallisce per il nuovo valore, **non** si cambia il test: si guarda perché (systematic-debugging) e si decide con un Ruling nel registro.

- [ ] **Passo 5: commit**

```powershell
git add -A
git commit -m "Profili da una sessione salvata, profilo come riferimento della perdita, zona obiettivo, ritardo dal vivo sotto i 150 ms" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 3: App: Allenamento con tipo e zona, scheda atleta con i profili, R² minimo

**File:** modificare `ViewModels/LiveViewModel.cs`, `Views/LiveView.xaml`, `ViewModels/AtletiViewModel.cs`, `Views/AtletiView.xaml`, `ViewModels/ImpostazioniViewModel.cs`, `Views/ImpostazioniView.xaml` (tutti in `src/ErgoSpeed.App`); creare `ViewModels/RigaProfilo.cs`.

**Interfacce:**
- Usa: Task 1 (`UltimiProfili`, `R2Minimo`); Task 2 (`SessioneAllenamento(..., tipo, zonaObiettivo)`, `ProfiloSerieCorrente`, `ImpostazioniSerie.ZonaObiettivo`).
- Produce: `RigaProfilo(ProfiloSalvato, double r2Minimo, IReadOnlyDictionary<long, string> nomiEsercizi)`, la riga di tabella usata anche dalla schermata Profili (Task 4).
- **Comportamento:**
  - **Allenamento:**
    - casella "Sessione di profilo (carichi crescenti)" e zona obiettivo facoltativa "da … a … % 1RM";
    - una zona scritta a metà o non valida dà un messaggio rosso e non avvia la serie;
    - cambiare tipo o zona apre una sessione nuova alla serie successiva;
    - **intestazione:** zona in % e in m/s quando è applicata; scritta "sessione di profilo" per quel tipo;
    - **zona richiesta ma non applicabile** (nessun profilo utilizzabile): messaggio che lo dice;
    - **riferimento:** "rif. profilo gg/mm/aaaa" con la data del profilo usato.
  - **Atleti:** il riquadro "1RM e profili" mostra, per ogni esercizio, l'ultimo profilo con data, metrica, 1RM, R² (⚠ sotto il minimo), F0 in N/kg, V0 e Pmax in W/kg.
  - **Impostazioni:** campo "R² minimo dei profili" (0,50–0,99) nella sezione Misure, salvato con le altre preferenze.

- [ ] **Passo 1: scrivere il codice**

`src/ErgoSpeed.App/ViewModels/RigaProfilo.cs`:

```csharp
using System.Globalization;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;

namespace ErgoSpeed.App.ViewModels;

/// <summary>Un profilo salvato in una tabella (scheda atleta, schermata Profili).</summary>
public sealed class RigaProfilo(ProfiloSalvato p, double r2Minimo, IReadOnlyDictionary<long, string> nomiEsercizi)
{
    public ProfiloSalvato Dati => p;
    public string Data => p.Data.ToString("dd/MM/yyyy", CultureInfo.CurrentCulture);
    public string Esercizio => nomiEsercizi.TryGetValue(p.EsercizioId, out var nome) ? nome : "";
    public string Metrica => p.CaricoVelocita.Metrica == MetricaPrincipale.Mpv ? "MPV" : "V media";
    public string UnoRm => Formato.Kg(p.CaricoVelocita.UnoRmKg);
    public string R2 => Formato.Num(p.CaricoVelocita.R2, "0.000") + (p.CaricoVelocita.R2 < r2Minimo ? "  ⚠" : "");
    public string F0 => p.ForzaVelocita is { } f ? $"{Formato.Num(f.F0NKg, "0.0")} N/kg" : "–";
    public string V0 => p.ForzaVelocita is { } f ? $"{Formato.Num(f.V0Ms, "0.00")} m/s" : "–";
    public string Pmax => p.ForzaVelocita is { } f ? $"{Formato.Num(f.PmaxWKg, "0.0")} W/kg" : "–";
}
```

In `src/ErgoSpeed.App/ViewModels/LiveViewModel.cs`:

1. Dopo `[ObservableProperty] private string _caricoTesto = "";` aggiungere:

```csharp
    [ObservableProperty] private bool _sessioneProfilo;
    [ObservableProperty] private string _zonaMinTesto = "";
    [ObservableProperty] private string _zonaMaxTesto = "";
```

2. In `AvviaAsync`, subito dopo il blocco che legge `CaricoTesto` (quello che termina con il messaggio `"Inserisci il carico in kg (0 se a corpo libero)."` e `return;` `}`), aggiungere:

```csharp
        (double MinPercento, double MaxPercento)? zona = null;
        if (!string.IsNullOrWhiteSpace(ZonaMinTesto) || !string.IsNullOrWhiteSpace(ZonaMaxTesto))
        {
            if (!Numeri.ProvaLeggi(ZonaMinTesto, out double zonaMin) || !Numeri.ProvaLeggi(ZonaMaxTesto, out double zonaMax))
            {
                MostraMessaggio("Zona obiettivo: scrivi due percentuali dell'1RM, ad esempio 70 e 80, oppure lasciale vuote.",
                    errore: true);
                return;
            }
            zona = (zonaMin, zonaMax);
        }
        var tipo = SessioneProfilo ? TipoSessione.Profilo : TipoSessione.Allenamento;
```

3. Sostituire:

```csharp
            if (_sessione is null || _sessione.Atleta != atleta || _sessione.MassaCorporeaKg != massa)
            {
                var sessione = new SessioneAllenamento(_servizi.Archivio, _servizi.Sensore, atleta, massa, log: _servizi.Log);
```

   con:

```csharp
            if (_sessione is null || _sessione.Atleta != atleta || _sessione.MassaCorporeaKg != massa
                || _sessione.Tipo != tipo || _sessione.ZonaObiettivoPercento != zona)
            {
                var sessione = new SessioneAllenamento(_servizi.Archivio, _servizi.Sensore, atleta, massa, log: _servizi.Log,
                    tipo: tipo, zonaObiettivo: zona);
```

4. Sostituire:

```csharp
            Intestazione = $"{atleta.NomeCompleto} · {esercizio.Nome} · {carico.ToString("0.#", CultureInfo.CurrentCulture)} kg · " +
                           $"serie {_sessione.SerieSalvate + 1}";
            SerieInCorso = true;
            MostraMessaggio("Serie in corso: premi FERMA SERIE o la barra spaziatrice alla fine.", errore: false);
```

   con:

```csharp
            string zonaTesto = zona is { } zp && serie.Impostazioni.ZonaObiettivo is { } zv
                ? $" · zona {Formato.Num(zp.MinPercento, "0")}–{Formato.Num(zp.MaxPercento, "0")}% 1RM = " +
                  $"{Formato.Num(zv.MinMs, "0.00")}–{Formato.Num(zv.MaxMs, "0.00")} m/s"
                : "";
            Intestazione = $"{atleta.NomeCompleto} · {esercizio.Nome} · {carico.ToString("0.#", CultureInfo.CurrentCulture)} kg · " +
                           $"serie {_sessione.SerieSalvate + 1}{zonaTesto}" +
                           (tipo == TipoSessione.Profilo ? " · sessione di profilo" : "");
            SerieInCorso = true;
            MostraMessaggio(zona is not null && serie.Impostazioni.ZonaObiettivo is null
                    ? "Zona obiettivo non applicata: serve un profilo carico-velocità valido per questo esercizio (schermata Profili)."
                    : "Serie in corso: premi FERMA SERIE o la barra spaziatrice alla fine.", errore: false);
```

5. Sostituire `RiferimentoTesto = ultima.Perdita?.Tipo == TipoRiferimento.Profilo ? "rif. profilo" : "rif. serie";` con:

```csharp
            RiferimentoTesto = ultima.Perdita?.Tipo == TipoRiferimento.Profilo
                ? $"rif. profilo {_sessione?.ProfiloSerieCorrente?.Data.ToString("dd/MM/yyyy", CultureInfo.CurrentCulture)}"
                : "rif. serie";
```

In `src/ErgoSpeed.App/Views/LiveView.xaml`, dentro il `WrapPanel` della configurazione, dopo lo `StackPanel` del campo "Carico (kg)", aggiungere:

```xml
                <StackPanel Style="{StaticResource Campo}">
                    <TextBlock Style="{StaticResource Etichetta}" Text="Zona obiettivo (% 1RM, facoltativa)" />
                    <StackPanel Orientation="Horizontal">
                        <TextBox Width="70" Text="{Binding ZonaMinTesto, UpdateSourceTrigger=PropertyChanged}" />
                        <TextBlock Text="–" FontSize="18" VerticalAlignment="Center" Margin="6,0,6,0" />
                        <TextBox Width="70" Text="{Binding ZonaMaxTesto, UpdateSourceTrigger=PropertyChanged}" />
                    </StackPanel>
                </StackPanel>
                <CheckBox Content="Sessione di profilo (carichi crescenti)" IsChecked="{Binding SessioneProfilo}"
                          FontSize="16" VerticalAlignment="Bottom" Margin="0,0,18,18" />
```

In `src/ErgoSpeed.App/ViewModels/AtletiViewModel.cs`:

1. dopo `public ObservableCollection<Esercizio> Esercizi { get; } = [];` aggiungere `public ObservableCollection<RigaProfilo> ProfiliAtleta { get; } = [];`;
2. in `CaricaDettagli` sostituire:

```csharp
        StoricoMassa.Clear();
        UltimeSessioni.Clear();
```

   con:

```csharp
        StoricoMassa.Clear();
        UltimeSessioni.Clear();
        ProfiliAtleta.Clear();
```

   e, dentro il `try`, prima di `CaricaSogliaPersonale();`, aggiungere:

```csharp
            double r2Minimo = _servizi.Archivio.LeggiPreferenze().R2Minimo;
            var nomi = _servizi.Archivio.Esercizi().ToDictionary(e => e.Id, e => e.Nome);
            foreach (var p in _servizi.Archivio.UltimiProfili(atleta.Id)) ProfiliAtleta.Add(new RigaProfilo(p, r2Minimo, nomi));
```

In `src/ErgoSpeed.App/Views/AtletiView.xaml` sostituire:

```xml
                    <TextBlock Style="{StaticResource Titolo}" Text="1RM e profili" />
                    <TextBlock FontSize="16" Foreground="{StaticResource TestoSecondario}" TextWrapping="Wrap"
                               Text="1RM stimato e indicatori forza-velocità per esercizio, con l'andamento nel tempo, arrivano con i profili nel prossimo aggiornamento." />
```

con:

```xml
                    <TextBlock Style="{StaticResource Titolo}" Text="1RM e profili (ultimo per esercizio)" />
                    <TextBlock Style="{StaticResource Etichetta}"
                               Text="Andamento nel tempo, grafici e creazione dei profili: schermata Profili. ⚠ = R² sotto il minimo." />
                    <DataGrid ItemsSource="{Binding ProfiliAtleta}" IsReadOnly="True" AutoGenerateColumns="False" FontSize="16"
                              HeadersVisibility="Column" MaxHeight="260">
                        <DataGrid.Columns>
                            <DataGridTextColumn Header="Esercizio" Binding="{Binding Esercizio}" />
                            <DataGridTextColumn Header="Data" Binding="{Binding Data}" />
                            <DataGridTextColumn Header="Metrica" Binding="{Binding Metrica}" />
                            <DataGridTextColumn Header="1RM stimato" Binding="{Binding UnoRm}" />
                            <DataGridTextColumn Header="R²" Binding="{Binding R2}" />
                            <DataGridTextColumn Header="F0" Binding="{Binding F0}" />
                            <DataGridTextColumn Header="V0" Binding="{Binding V0}" />
                            <DataGridTextColumn Header="Pmax" Binding="{Binding Pmax}" />
                        </DataGrid.Columns>
                    </DataGrid>
```

In `src/ErgoSpeed.App/ViewModels/ImpostazioniViewModel.cs`:

1. dopo `[ObservableProperty] private string _sogliaPercentuale = "";` aggiungere `[ObservableProperty] private string _r2MinimoTesto = "";`;
2. in `Attivata`, dopo `SogliaPercentuale = Formato.Num(p.SogliaPerdita * 100, "0.#");`, aggiungere `R2MinimoTesto = Formato.Num(p.R2Minimo, "0.00");`;
3. in `Salva`, prima di `if (!Numeri.ProvaLeggi(DurataMinimaTesto, ...`, aggiungere:

```csharp
        if (!Numeri.ProvaLeggi(R2MinimoTesto, out double r2Minimo))
        {
            Mostra("R² minimo dei profili: scrivi un numero tra 0,50 e 0,99, ad esempio 0,90.", errore: true);
            return;
        }
```

4. sostituire `new Preferenze(Metrica.Valore, percentuale / 100, SegnaleAcustico, file)` con `new Preferenze(Metrica.Valore, percentuale / 100, SegnaleAcustico, file, r2Minimo)`.

Nota: `SalvaPreferenze` controlla l'intervallo 0,50–0,99 e dà il messaggio. Il rilevamento è già scritto in quel momento: è il problema minore rimandato dal piano 4 ("Salva impostazioni non atomico"), che qui non si corregge.

In `src/ErgoSpeed.App/Views/ImpostazioniView.xaml`, dopo il `TextBox` della soglia (`Text="{Binding SogliaPercentuale, ...}"`), aggiungere:

```xml
                <TextBlock Style="{StaticResource Etichetta}"
                           Text="R² minimo dei profili (sotto questo valore il profilo non si usa come riferimento)" />
                <TextBox Width="120" HorizontalAlignment="Left" Text="{Binding R2MinimoTesto, UpdateSourceTrigger=PropertyChanged}" />
```

- [ ] **Passo 2: compilare e provare**

Comandi: `dotnet build`, poi `dotnet test`. Atteso: 0 avvisi, suite verde. Avviare l'app con il simulatore e verificare che si apra e si chiuda. Le prove dell'interfaccia si fanno con l'utente nel Task 5.

- [ ] **Passo 3: commit**

```powershell
git add -A
git commit -m "Allenamento con sessione di profilo, zona obiettivo e riferimento datato; profili nella scheda atleta; R² minimo nelle impostazioni" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 4: Schermata Profili

**File:** creare `src/ErgoSpeed.App/ViewModels/ProfiliViewModel.cs`, `src/ErgoSpeed.App/Views/ProfiliView.xaml`, `src/ErgoSpeed.App/Views/ProfiliView.xaml.cs`; modificare `ViewModels/MainViewModel.cs`, `MainWindow.xaml`.

**Interfacce:**
- Usa: Task 1 (`Profili`, `UltimiProfili`, `SessioniPerProfilo`, `EliminaProfilo`, `LeggiPreferenze`); Task 2 (`CreazioneProfilo`); Task 3 (`RigaProfilo`); `Formato`, `Colori`, `ISezioneAttivabile`.
- Produce: `ProfiliViewModel : ISezioneAttivabile`, con la proprietà `Grafico` e l'evento `GraficoAggiornato(DatiGraficoProfili)`; la vista ridisegna `Grafico` quando si collega, perché viene ricreata a ogni apertura della sezione (lezione del piano 4).
- **Schermata** (§13, punto 3):
  - **in alto:** atleta ed esercizio;
  - **a sinistra:**
    - profili salvati (data, metrica, 1RM, R², F0, V0, Pmax) con "Elimina profilo";
    - sessioni con almeno 3 carichi (data, tipo, carichi, "profilo già creato") con "Crea profilo dalla sessione". Se il profilo è già stato creato chiede conferma;
    - confronto tra esercizi: ultimo profilo di ciascun esercizio (§11, "confronti");
  - **a destra:**
    - dettaglio carico-velocità e forza-velocità del profilo selezionato;
    - avvisi: R² sotto il minimo, quota di massa corporea 0%;
    - casella "Mostra i profili precedenti";
    - grafico carico-velocità: retta e punti del profilo, MVT e 1RM tratteggiati, fino a 4 profili precedenti in grigio con la data in legenda;
    - grafico forza-velocità: retta da F0 a V0 e punti;
    - tabella delle zone.

- [ ] **Passo 1: scrivere il codice**

`src/ErgoSpeed.App/ViewModels/ProfiliViewModel.cs`:

```csharp
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.App.ViewModels;

public sealed class RigaSessioneProfilo(SessionePerProfilo s)
{
    public SessionePerProfilo Dati => s;
    public string Data => Formato.Data(s.DataOra);
    public string Tipo => s.Tipo == TipoSessione.Profilo ? "Profilo" : "Allenamento";
    public int Carichi => s.Carichi;
    public string Stato => s.ConProfilo ? "profilo già creato" : "";
}

public sealed record RigaZona(string Percentuale, string Carico, string Velocita);

/// <summary>Profilo da disegnare e i precedenti dello stesso esercizio (confronto nel tempo).</summary>
public sealed record DatiGraficoProfili(ProfiloSalvato? Selezionato, IReadOnlyList<ProfiloSalvato> Precedenti);

public sealed partial class ProfiliViewModel : ObservableObject, ISezioneAttivabile
{
    public const int PrecedentiNelGrafico = 4;

    private readonly Servizi _servizi;
    private bool _caricamento;
    private double _r2Minimo = 0.9;

    [ObservableProperty] private Atleta? _atletaSelezionato;
    [ObservableProperty] private Esercizio? _esercizioSelezionato;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProfiloAperto))]
    private RigaProfilo? _profiloSelezionato;

    [ObservableProperty] private RigaSessioneProfilo? _sessioneSelezionata;
    [ObservableProperty] private bool _mostraPrecedenti = true;
    [ObservableProperty] private string _dettaglioCaricoVelocita = "";
    [ObservableProperty] private string _dettaglioForzaVelocita = "";
    [ObservableProperty] private string _avvisoProfilo = "";
    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio;

    public ProfiliViewModel(Servizi servizi)
    {
        _servizi = servizi;
        _coloreMessaggio = Colori.TestoSecondario;
    }

    public ObservableCollection<Atleta> Atleti { get; } = [];
    public ObservableCollection<Esercizio> Esercizi { get; } = [];
    public ObservableCollection<RigaProfilo> Profili { get; } = [];
    public ObservableCollection<RigaSessioneProfilo> SessioniUtilizzabili { get; } = [];
    public ObservableCollection<RigaProfilo> ConfrontoEsercizi { get; } = [];
    public ObservableCollection<RigaZona> Zone { get; } = [];

    public bool ProfiloAperto => ProfiloSelezionato is not null;

    /// <summary>Ultimo grafico calcolato: la vista lo ridisegna quando si collega.</summary>
    public DatiGraficoProfili Grafico { get; private set; } = new(null, []);

    public event EventHandler<DatiGraficoProfili>? GraficoAggiornato;

    public void Attivata()
    {
        try
        {
            _caricamento = true;
            long? atleta = AtletaSelezionato?.Id, esercizio = EsercizioSelezionato?.Id;
            _r2Minimo = _servizi.Archivio.LeggiPreferenze().R2Minimo;
            Atleti.Clear();
            foreach (var a in _servizi.Archivio.Atleti()) Atleti.Add(a);
            Esercizi.Clear();
            foreach (var e in _servizi.Archivio.Esercizi()) Esercizi.Add(e);
            AtletaSelezionato = Atleti.FirstOrDefault(a => a.Id == atleta) ?? Atleti.FirstOrDefault();
            EsercizioSelezionato = Esercizi.FirstOrDefault(e => e.Id == esercizio) ?? Esercizi.FirstOrDefault();
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
        }
        finally
        {
            _caricamento = false;
        }
        Carica(ProfiloSelezionato?.Dati.Id);
    }

    partial void OnAtletaSelezionatoChanged(Atleta? value) => Carica(null);

    partial void OnEsercizioSelezionatoChanged(Esercizio? value) => Carica(null);

    partial void OnProfiloSelezionatoChanged(RigaProfilo? value) => MostraProfilo();

    partial void OnMostraPrecedentiChanged(bool value) => MostraProfilo();

    [RelayCommand]
    private void CreaProfilo()
    {
        if (SessioneSelezionata is not { } s || EsercizioSelezionato is not { } esercizio) return;
        if (s.Dati.ConProfilo && MessageBox.Show(
                "Da questa sessione è già stato creato un profilo per questo esercizio. Crearne un altro?",
                "Crea profilo", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        try
        {
            var metrica = _servizi.Archivio.LeggiPreferenze().Metrica;
            var esito = new CreazioneProfilo(_servizi.Archivio).Crea(s.Dati.SessioneId, esercizio, metrica);
            Carica(esito.Profilo.Id);
            var cv = esito.Profilo.CaricoVelocita;
            Mostra($"Profilo creato: 1RM stimato {Formato.Kg(cv.UnoRmKg)}, R² {Formato.Num(cv.R2, "0.000")}." +
                   (esito.AvvisoForzaVelocita is { } avviso ? $" {avviso}" : ""), errore: false);
        }
        catch (ArgumentException e)
        {
            Mostra($"Profilo non creato: {e.Message}", errore: true);
        }
        catch (Exception e) when (e is SqliteException or KeyNotFoundException or NotSupportedException)
        {
            Mostra($"Profilo non creato: {e.Message}", errore: true);
        }
    }

    [RelayCommand]
    private void EliminaProfilo()
    {
        if (ProfiloSelezionato is not { } riga) return;
        if (MessageBox.Show(
                $"Eliminare il profilo del {riga.Data} ({riga.Esercizio})?\n\nLe serie che lo usavano come riferimento restano, " +
                "senza il collegamento al profilo. L'operazione non si può annullare.",
                "Elimina profilo", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        try
        {
            _servizi.Archivio.EliminaProfilo(riga.Dati.Id);
            Carica(null);
            Mostra("Profilo eliminato.", errore: false);
        }
        catch (SqliteException e)
        {
            Mostra(e.Message, errore: true);
        }
    }

    private void Carica(long? daSelezionare)
    {
        if (_caricamento) return;
        Profili.Clear();
        SessioniUtilizzabili.Clear();
        ConfrontoEsercizi.Clear();
        try
        {
            if (AtletaSelezionato is { } atleta)
            {
                var nomi = Esercizi.ToDictionary(e => e.Id, e => e.Nome);
                foreach (var p in _servizi.Archivio.UltimiProfili(atleta.Id)) ConfrontoEsercizi.Add(new RigaProfilo(p, _r2Minimo, nomi));
                if (EsercizioSelezionato is { } esercizio)
                {
                    foreach (var p in _servizi.Archivio.Profili(atleta.Id, esercizio.Id)) Profili.Add(new RigaProfilo(p, _r2Minimo, nomi));
                    foreach (var s in _servizi.Archivio.SessioniPerProfilo(atleta.Id, esercizio.Id))
                        SessioniUtilizzabili.Add(new RigaSessioneProfilo(s));
                }
            }
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
        }
        var nuovo = Profili.FirstOrDefault(r => r.Dati.Id == daSelezionare) ?? Profili.FirstOrDefault();
        if (ReferenceEquals(nuovo, ProfiloSelezionato)) MostraProfilo();
        else ProfiloSelezionato = nuovo;
        SessioneSelezionata = SessioniUtilizzabili.FirstOrDefault();
    }

    private void MostraProfilo()
    {
        Zone.Clear();
        if (ProfiloSelezionato is not { } riga)
        {
            DettaglioCaricoVelocita = DettaglioForzaVelocita = AvvisoProfilo = "";
            Aggiorna(new DatiGraficoProfili(null, []));
            return;
        }
        var p = riga.Dati;
        var cv = p.CaricoVelocita;
        DettaglioCaricoVelocita =
            $"1RM stimato {Formato.Kg(cv.UnoRmKg)} · MVT {Formato.Num(cv.MvtMs, "0.00")} m/s · R² {Formato.Num(cv.R2, "0.000")} · " +
            $"carichi {Formato.Num(cv.CaricoMinKg, "0.#")}–{Formato.Num(cv.CaricoMaxKg, "0.#")} kg · {riga.Metrica}";
        DettaglioForzaVelocita = p.ForzaVelocita is { } f
            ? $"F0 {Formato.Num(f.F0N, "0")} N ({Formato.Num(f.F0NKg, "0.0")} N/kg) · V0 {Formato.Num(f.V0Ms, "0.00")} m/s · " +
              $"Pmax {Formato.Num(f.PmaxW, "0")} W ({Formato.Num(f.PmaxWKg, "0.0")} W/kg) · Sfv {Formato.Num(f.Sfv, "0")} N·s/m · " +
              $"carico ottimale {Formato.Kg(f.CaricoOttimaleKg)} · R² {Formato.Num(f.R2, "0.000")}"
            : "Profilo forza-velocità non disponibile: servono MPV e forza media propulsiva di almeno 3 carichi.";

        var avvisi = new List<string>();
        if (cv.R2 < _r2Minimo)
            avvisi.Add($"R² carico-velocità sotto {Formato.Num(_r2Minimo, "0.00")}: il profilo è mostrato ma non si usa come riferimento.");
        if (p.ForzaVelocita is { } fv && fv.R2 < _r2Minimo)
            avvisi.Add($"R² forza-velocità sotto {Formato.Num(_r2Minimo, "0.00")}: indicatori poco affidabili.");
        if (EsercizioSelezionato is { QuotaMassaCorporea: 0 })
            avvisi.Add("Quota di massa corporea 0%: la forza dipende solo dal carico esterno.");
        AvvisoProfilo = string.Join("\n", avvisi);

        foreach (var z in cv.TabellaZone())
            Zone.Add(new RigaZona($"{z.Percentuale}%", Formato.Kg(z.CaricoKg), $"{Formato.Num(z.VelocitaMs, "0.00")} m/s"));

        var precedenti = MostraPrecedenti
            ? Profili.Select(r => r.Dati).Where(x => x.Id != p.Id && x.Data <= p.Data).Take(PrecedentiNelGrafico).ToList()
            : [];
        Aggiorna(new DatiGraficoProfili(p, precedenti));
    }

    private void Aggiorna(DatiGraficoProfili dati)
    {
        Grafico = dati;
        GraficoAggiornato?.Invoke(this, dati);
    }

    private void Mostra(string testo, bool errore)
    {
        Messaggio = testo;
        ColoreMessaggio = errore ? Colori.Rosso : Colori.TestoSecondario;
    }
}
```

`src/ErgoSpeed.App/Views/ProfiliView.xaml`:

```xml
<UserControl x:Class="ErgoSpeed.App.Views.ProfiliView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:sp="clr-namespace:ScottPlot.WPF;assembly=ScottPlot.WPF">
    <UserControl.Resources>
        <Style TargetType="Button" BasedOn="{StaticResource {x:Type Button}}">
            <Setter Property="MinHeight" Value="48" />
            <Setter Property="Padding" Value="16,6" />
            <Setter Property="FontSize" Value="16" />
            <Setter Property="Margin" Value="0,8,8,0" />
            <Setter Property="HorizontalAlignment" Value="Left" />
        </Style>
        <Style TargetType="ComboBox" BasedOn="{StaticResource {x:Type ComboBox}}">
            <Setter Property="MinHeight" Value="44" />
            <Setter Property="FontSize" Value="17" />
            <Setter Property="Margin" Value="0,0,12,0" />
        </Style>
        <Style TargetType="DataGrid" BasedOn="{StaticResource {x:Type DataGrid}}">
            <Setter Property="IsReadOnly" Value="True" />
            <Setter Property="AutoGenerateColumns" Value="False" />
            <Setter Property="FontSize" Value="15" />
            <Setter Property="HeadersVisibility" Value="Column" />
            <Setter Property="SelectionMode" Value="Single" />
        </Style>
        <Style x:Key="Titolo" TargetType="TextBlock">
            <Setter Property="FontSize" Value="19" />
            <Setter Property="FontWeight" Value="SemiBold" />
            <Setter Property="Margin" Value="0,18,0,6" />
        </Style>
    </UserControl.Resources>
    <Grid>
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="*" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>
        <Grid.ColumnDefinitions>
            <ColumnDefinition Width="560" />
            <ColumnDefinition Width="*" />
        </Grid.ColumnDefinitions>

        <StackPanel Grid.Row="0" Grid.ColumnSpan="2">
            <TextBlock Text="Profili" FontSize="32" FontWeight="SemiBold" />
            <StackPanel Orientation="Horizontal" Margin="0,12,0,8">
                <ComboBox Width="260" ItemsSource="{Binding Atleti}" SelectedItem="{Binding AtletaSelezionato}"
                          DisplayMemberPath="NomeCompleto" />
                <ComboBox Width="240" ItemsSource="{Binding Esercizi}" SelectedItem="{Binding EsercizioSelezionato}"
                          DisplayMemberPath="Nome" />
            </StackPanel>
        </StackPanel>

        <ScrollViewer Grid.Row="1" Grid.Column="0" VerticalScrollBarVisibility="Auto" Margin="0,0,16,0">
            <StackPanel>
                <TextBlock Style="{StaticResource Titolo}" Text="Profili salvati" Margin="0,4,0,6" />
                <DataGrid ItemsSource="{Binding Profili}" SelectedItem="{Binding ProfiloSelezionato}" MaxHeight="220">
                    <DataGrid.Columns>
                        <DataGridTextColumn Header="Data" Binding="{Binding Data}" />
                        <DataGridTextColumn Header="Metrica" Binding="{Binding Metrica}" />
                        <DataGridTextColumn Header="1RM" Binding="{Binding UnoRm}" />
                        <DataGridTextColumn Header="R²" Binding="{Binding R2}" />
                        <DataGridTextColumn Header="F0" Binding="{Binding F0}" />
                        <DataGridTextColumn Header="V0" Binding="{Binding V0}" />
                        <DataGridTextColumn Header="Pmax" Binding="{Binding Pmax}" />
                    </DataGrid.Columns>
                </DataGrid>
                <Button Content="Elimina profilo" Command="{Binding EliminaProfiloCommand}"
                        Visibility="{Binding ProfiloAperto, Converter={StaticResource Visibile}}" />

                <TextBlock Style="{StaticResource Titolo}" Text="Sessioni con almeno 3 carichi" />
                <DataGrid ItemsSource="{Binding SessioniUtilizzabili}" SelectedItem="{Binding SessioneSelezionata}" MaxHeight="200">
                    <DataGrid.Columns>
                        <DataGridTextColumn Header="Data" Binding="{Binding Data}" />
                        <DataGridTextColumn Header="Tipo" Binding="{Binding Tipo}" />
                        <DataGridTextColumn Header="Carichi" Binding="{Binding Carichi}" />
                        <DataGridTextColumn Header="" Binding="{Binding Stato}" Width="*" />
                    </DataGrid.Columns>
                </DataGrid>
                <Button Content="Crea profilo dalla sessione" Command="{Binding CreaProfiloCommand}"
                        Background="{StaticResource Accento}" Foreground="{StaticResource TestoSuColore}" />

                <TextBlock Style="{StaticResource Titolo}" Text="Confronto tra esercizi (ultimo profilo)" />
                <DataGrid ItemsSource="{Binding ConfrontoEsercizi}" MaxHeight="220">
                    <DataGrid.Columns>
                        <DataGridTextColumn Header="Esercizio" Binding="{Binding Esercizio}" />
                        <DataGridTextColumn Header="Data" Binding="{Binding Data}" />
                        <DataGridTextColumn Header="1RM" Binding="{Binding UnoRm}" />
                        <DataGridTextColumn Header="F0" Binding="{Binding F0}" />
                        <DataGridTextColumn Header="V0" Binding="{Binding V0}" />
                        <DataGridTextColumn Header="Pmax" Binding="{Binding Pmax}" />
                    </DataGrid.Columns>
                </DataGrid>
            </StackPanel>
        </ScrollViewer>

        <Grid Grid.Row="1" Grid.Column="1" Visibility="{Binding ProfiloAperto, Converter={StaticResource Visibile}}">
            <Grid.RowDefinitions>
                <RowDefinition Height="Auto" />
                <RowDefinition Height="*" />
                <RowDefinition Height="*" />
            </Grid.RowDefinitions>
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="*" />
                <ColumnDefinition Width="230" />
            </Grid.ColumnDefinitions>
            <StackPanel Grid.Row="0" Grid.ColumnSpan="2">
                <TextBlock Text="{Binding DettaglioCaricoVelocita}" FontSize="16" TextWrapping="Wrap" />
                <TextBlock Text="{Binding DettaglioForzaVelocita}" FontSize="16" TextWrapping="Wrap" Margin="0,4,0,0" />
                <TextBlock Text="{Binding AvvisoProfilo}" FontSize="15" TextWrapping="Wrap" Foreground="{StaticResource Giallo}"
                           Margin="0,4,0,0" />
                <CheckBox Content="Mostra i profili precedenti (confronto nel tempo)" IsChecked="{Binding MostraPrecedenti}"
                          FontSize="15" Margin="0,8,0,8" />
            </StackPanel>
            <sp:WpfPlot x:Name="GraficoCaricoVelocita" Grid.Row="1" Grid.Column="0" Margin="0,0,0,8" />
            <sp:WpfPlot x:Name="GraficoForzaVelocita" Grid.Row="2" Grid.Column="0" />
            <DataGrid Grid.Row="1" Grid.RowSpan="2" Grid.Column="1" ItemsSource="{Binding Zone}" Margin="12,0,0,0"
                      SelectionMode="Single">
                <DataGrid.Columns>
                    <DataGridTextColumn Header="% 1RM" Binding="{Binding Percentuale}" />
                    <DataGridTextColumn Header="Carico" Binding="{Binding Carico}" />
                    <DataGridTextColumn Header="Velocità" Binding="{Binding Velocita}" />
                </DataGrid.Columns>
            </DataGrid>
        </Grid>

        <TextBlock Grid.Row="2" Grid.ColumnSpan="2" Text="{Binding Messaggio}" Foreground="{Binding ColoreMessaggio}"
                   FontSize="16" TextWrapping="Wrap" Margin="0,10,0,0" />
    </Grid>
</UserControl>
```

`src/ErgoSpeed.App/Views/ProfiliView.xaml.cs`:

```csharp
using System.Globalization;
using System.Windows.Controls;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.App.ViewModels;

namespace ErgoSpeed.App.Views;

public partial class ProfiliView : UserControl
{
    private static readonly ScottPlot.Color Accento = ScottPlot.Color.FromHex("#2D9CDB");
    private static readonly ScottPlot.Color Rosso = ScottPlot.Color.FromHex("#EB5757");
    private static readonly ScottPlot.Color[] Grigi =
        [ScottPlot.Color.FromHex("#9AA0A6"), ScottPlot.Color.FromHex("#7A8088"), ScottPlot.Color.FromHex("#5F6368"),
         ScottPlot.Color.FromHex("#4A4E54")];

    private ProfiliViewModel? _vm;

    public ProfiliView()
    {
        InitializeComponent();
        Stile(GraficoCaricoVelocita.Plot, "Carico-velocità", "Carico (kg)", "m/s");
        Stile(GraficoForzaVelocita.Plot, "Forza-velocità", "Velocità (m/s)", "Forza (N)");
        Loaded += (_, _) => Attacca(DataContext as ProfiliViewModel);
        Unloaded += (_, _) => Attacca(null);
        DataContextChanged += (_, e) => { if (IsLoaded) Attacca(e.NewValue as ProfiliViewModel); };
    }

    private void Attacca(ProfiliViewModel? vm)
    {
        if (_vm is not null) _vm.GraficoAggiornato -= Disegna;
        _vm = vm;
        if (_vm is null) return;
        _vm.GraficoAggiornato += Disegna;
        Disegna(this, _vm.Grafico);
    }

    private static void Stile(ScottPlot.Plot plot, string titolo, string asseX, string asseY)
    {
        plot.FigureBackground.Color = ScottPlot.Color.FromHex("#1F2227");
        plot.DataBackground.Color = ScottPlot.Color.FromHex("#15171A");
        plot.Axes.Color(ScottPlot.Color.FromHex("#9AA0A6"));
        plot.Grid.MajorLineColor = ScottPlot.Color.FromHex("#2C3036");
        plot.Legend.BackgroundColor = ScottPlot.Color.FromHex("#1F2227");
        plot.Legend.FontColor = ScottPlot.Color.FromHex("#E8EAED");
        plot.Legend.OutlineColor = ScottPlot.Color.FromHex("#5F6368");
        plot.Title(titolo);
        plot.XLabel(asseX);
        plot.YLabel(asseY);
    }

    private void Disegna(object? sender, DatiGraficoProfili dati)
    {
        var cv = GraficoCaricoVelocita.Plot;
        var fv = GraficoForzaVelocita.Plot;
        cv.Clear();
        fv.Clear();
        if (dati.Selezionato is { } p)
        {
            for (int i = dati.Precedenti.Count - 1; i >= 0; i--)
            {
                var vecchio = dati.Precedenti[i];
                Retta(cv, vecchio.CaricoVelocita, Grigi[i % Grigi.Length], Data(vecchio.Data));
            }
            var c = p.CaricoVelocita;
            Retta(cv, c, Accento, Data(p.Data));
            var punti = cv.Add.Scatter(c.Punti.Select(x => x.CaricoKg).ToArray(), c.Punti.Select(x => x.VelocitaMs).ToArray());
            punti.LineWidth = 0;
            punti.MarkerSize = 10;
            punti.Color = Accento;
            var mvt = cv.Add.HorizontalLine(c.MvtMs);
            mvt.Color = Rosso;
            mvt.LinePattern = ScottPlot.LinePattern.Dashed;
            var unoRm = cv.Add.VerticalLine(c.UnoRmKg);
            unoRm.Color = Rosso;
            unoRm.LinePattern = ScottPlot.LinePattern.Dashed;
            double massimoV = Math.Max(c.A, c.Punti.Select(x => x.VelocitaMs).DefaultIfEmpty(0).Max());
            cv.Axes.SetLimits(0, c.UnoRmKg * 1.1, 0, massimoV * 1.1);
            if (dati.Precedenti.Count > 0) cv.ShowLegend();
            else cv.HideLegend();

            if (p.ForzaVelocita is { } f)
            {
                var retta = fv.Add.Line(0, f.F0N, f.V0Ms, 0);
                retta.Color = Accento;
                retta.LineWidth = 2;
                var puntiF = fv.Add.Scatter(f.Punti.Select(x => x.VelocitaMs).ToArray(), f.Punti.Select(x => x.ForzaN).ToArray());
                puntiF.LineWidth = 0;
                puntiF.MarkerSize = 10;
                puntiF.Color = Accento;
                fv.Axes.SetLimits(0, f.V0Ms * 1.05, 0, f.F0N * 1.1);
            }
        }
        GraficoCaricoVelocita.Refresh();
        GraficoForzaVelocita.Refresh();
    }

    /// <summary>Retta carico-velocità da carico 0 all'1RM, con la data in legenda.</summary>
    private static void Retta(ScottPlot.Plot plot, ProfiloCaricoVelocita c, ScottPlot.Color colore, string etichetta)
    {
        var linea = plot.Add.Line(0, c.A, c.UnoRmKg, c.VelocitaPrevista(c.UnoRmKg));
        linea.Color = colore;
        linea.LineWidth = 2;
        linea.LegendText = etichetta;
    }

    private static string Data(DateTime d) => d.ToString("dd/MM/yyyy", CultureInfo.CurrentCulture);
}
```

Se `plot.Legend.BackgroundColor`, `FontColor` o `OutlineColor` non esistono in ScottPlot 5.1.59, togliere le tre righe e annotare un Ruling: la legenda resta con i colori predefiniti.

In `src/ErgoSpeed.App/ViewModels/MainViewModel.cs` sostituire:

```csharp
            new Sezione("Profili", new SegnapostoViewModel("Profili",
                "Profili carico-velocità e forza-velocità, 1RM stimato e zone: arrivano con il prossimo aggiornamento.")),
```

con:

```csharp
            new Sezione("Profili", new ProfiliViewModel(servizi)),
```

In `src/ErgoSpeed.App/MainWindow.xaml`, dentro `<Window.Resources>`, aggiungere:

```xml
        <DataTemplate DataType="{x:Type vm:ProfiliViewModel}">
            <v:ProfiliView />
        </DataTemplate>
```

- [ ] **Passo 2: compilare e provare**

Comandi: `dotnet build`, poi `dotnet test`. Atteso: 0 avvisi, suite verde. Avviare l'app e verificare che si apra e si chiuda. Le prove si fanno con l'utente nel Task 5.

- [ ] **Passo 3: commit**

```powershell
git add -A
git commit -m "Schermata Profili: profili salvati, grafici carico-velocità e forza-velocità, zone, confronto nel tempo e tra esercizi" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 5: Collaudo con l'utente

**File:** creare `docs/collaudi/2026-12-collaudo-piano-5.md`.

Programma avviato senza argomenti, con il sensore vero collegato.

- [ ] **Passo 1: prova con l'utente**

1. **Sessione di profilo.** In Allenamento spuntare "Sessione di profilo" e fare 3–4 serie di squat a carichi crescenti, 2–3 ripetizioni ciascuna. L'intestazione deve dire "sessione di profilo" e il riferimento "rif. serie".
2. **Creazione.** In Profili scegliere atleta e Squat; la sessione compare tra quelle con almeno 3 carichi. Premere "Crea profilo dalla sessione". Atteso:
   - 1RM stimato plausibile, R², F0, V0 e Pmax;
   - grafici con retta, punti, MVT e 1RM;
   - tabella delle zone.
3. **Riferimento dal profilo.** Tornare in Allenamento, togliere la spunta e fare una serie a un carico dentro l'intervallo del profilo. Atteso: "rif. profilo gg/mm/aaaa". A un carico fuori dall'intervallo: "rif. serie".
4. **Zona obiettivo.** Impostare una zona 60–70 e fare una serie. Atteso: l'intestazione mostra la zona in m/s e le ripetizioni fuori zona diventano gialle. Con una zona 80–70: messaggio rosso, nessuna serie avviata.
5. **Ritardo.** Durante una serie, il numero grande deve comparire subito dopo la salita, senza un'attesa percepibile.
6. **Scheda atleta.** In Atleti la scheda mostra l'ultimo profilo dello squat.
7. **R² minimo.** In Impostazioni portarlo a 0,99. Atteso: se l'R² del profilo è più basso, il profilo compare con ⚠ e la serie successiva usa "rif. serie". Poi rimettere 0,90.
8. **Confronto nel tempo.** Creare un secondo profilo da un'altra sessione o dalla stessa. Le due rette devono comparire insieme, con le date in legenda.
9. **Eliminazione.** Eliminare un profilo: chiede conferma e sparisce dall'elenco.

- [ ] **Passo 2: annotare e fare il commit**

Scrivere in `docs/collaudi/2026-12-collaudo-piano-5.md` una tabella con prova ed esito, più i difetti trovati e come sono stati corretti.

```powershell
git add -A
git commit -m "Collaudo del piano 5" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

## Come il piano copre la specifica

| Specifica | Dove |
|---|---|
| §3.2 ritardo entro 200 ms | Task 2 (test del ritardo, `AttesaCampioneFermoS`), Task 5 (prova vera) |
| §9 riferimento dal profilo più recente e i quattro casi di ripiego; riferimento salvato | Task 2 (profilo passato alla serie, `ProfiloId`; i casi li decide `PerditaVelocita` del piano 1, già testato) |
| §9 riferimento mostrato con la data | Task 3 |
| §10 profilo carico-velocità, 1RM con la MVT dell'esercizio, avviso R², zone, zona obiettivo, colori | Task 1, Task 2, Task 3, Task 4 |
| §11 profilo forza-velocità con F0, V0, Pmax (N/kg, W/kg), Sfv, carico ottimale, R²; calcolo comune; confronti | Task 2, Task 4 |
| §11 nota sulla panca (quota 0) | Task 4 (avviso a schermo); nel report: piano 6 |
| §12 tabelle `ProfiloCaricoVelocita` e `ProfiloForzaVelocita`, zona nella sessione, profilo usato dalla serie | Task 1 |
| §13.1 1RM e indicatori forza-velocità per esercizio nella scheda atleta | Task 3 (andamento nel tempo: schermata Profili) |
| §13.3 schermata Profili | Task 4 |
| §18 R² minimo modificabile | Task 1, Task 3 |

**Restano aperti:**
- **minori del piano 4:**
  - stesso lock per catena dei salvataggi e salvataggio;
  - massa lasciata da un'importazione fallita;
  - ordine di GROUP_CONCAT;
  - righe scartate del riepilogo non segnalate;
  - filtri che nascondono la sessione importata;
  - impostazioni salvate in modo non atomico;
  - backup manuali tra i 10 conservati;
  - nome esercizio vuoto nel riepilogo;
- **minori dei piani 1–2:** `Elabora` con campioni non ordinati, `PercentualePropulsiva` espressa come frazione, thread degli eventi di `SensoreSimulato`, `SegnaleFiltrato.Vuoto` con Fs fissa. `CaricoOttimaleKg` NaN ora si salva e si mostra come "–";
- **piano 6:** report, esportazioni, confronto tra due sessioni, installer.
