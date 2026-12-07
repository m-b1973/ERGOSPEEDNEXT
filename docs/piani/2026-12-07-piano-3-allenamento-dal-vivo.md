# ErgoSpeed Next — Piano 3: allenamento dal vivo e salvataggio delle serie

> **Per chi esegue (agenti):** SKILL RICHIESTA: superpowers:subagent-driven-development (consigliata) oppure superpowers:executing-plans per eseguire il piano un task alla volta. I passi usano le caselle (`- [ ]`) per tenere traccia dell'avanzamento.

**Obiettivo:** avere il primo programma Windows usabile. L'allenatore sceglie atleta, esercizio e carico, preme AVVIA (o la barra spaziatrice) e vede durante la serie:
- la velocità di ogni ripetizione in grande, colorata secondo la perdita di velocità;
- il grafico a barre delle ripetizioni;
- la traccia dal vivo di posizione e velocità;
- la tabella delle misure.

A fine serie (anche quando il sensore si scollega) la serie viene salvata da sola nel database SQLite.

**Architettura:**
- **`ErgoSpeed.Data`** (nuovo): archivio SQLite con migrazioni, backup giornaliero, atleti, esercizi, preferenze, sessioni e serie. Ogni serie si salva in una sola transazione.
- **`ErgoSpeed.Live`** (nuovo, senza WPF, quindi testabile):
  - `SerieDalVivo` raccoglie i campioni dal sensore, ricalcola le ripetizioni e la perdita di velocità e chiude la serie alla fine o allo scollegamento;
  - `SessioneAllenamento` crea la sessione, imposta ogni serie a partire dall'esercizio e la salva. Se il database non risponde, scrive i campioni in un CSV di emergenza.
- **`ErgoSpeed.App`** (nuovo, WPF con tema scuro Fluent):
  - finestra con barra laterale e barra di stato del sensore;
  - schermata Allenamento, schermata Impostazioni;
  - segnaposti per Atleti, Profili e Storico, che arrivano nel piano 4.
- **Velocità dal vivo** (specifica §6): si aggiunge in `ErgoSpeed.Analysis`.
- **Correzioni rimandate dal piano 2** su `SensoreUsb` e `LogSuFile`.

**Tecnologie:**
- .NET 10, C#, WPF (`ThemeMode="Dark"`);
- CommunityToolkit.Mvvm, ScottPlot.WPF 5, Microsoft.Data.Sqlite;
- xUnit per i test.

**Documenti di riferimento:**
- **Specifica:** `docs/specifiche/2026-12-07-ergospeed-next-design.md`, soprattutto §5.3, §6, §7, §9, §12, §13 e §18.
- **Protocollo:** `docs/protocollo/note-protocollo.md`.

Tutti i comandi si eseguono dalla cartella `C:\Users\matte\Desktop\Spinitalia\ErgoSpeedNext`, sul branch `piano-3` creato da `main`.

## Vincoli globali

- **L'originale non si tocca.** Mai scrivere, spostare o cancellare nella cartella `C:\Users\matte\Desktop\Spinitalia\ergospeed_2023`.
- **Piattaforma:** .NET 10, Windows 10/11 a 64 bit. Niente ActiveX o COM. Funziona offline.
- **Pacchetti NuGet:** si aggiungono con `dotnet add package <nome>` (ultima versione stabile). La versione installata si annota nel registro. `TreatWarningsAsErrors` resta attivo per tutti i progetti.
- **Database:** `%LOCALAPPDATA%\ErgoSpeedNext\ergospeed.db`. Backup giornaliero in `backup\`, si tengono gli ultimi 10 (§12). Ogni serie si salva con ripetizioni e campioni in un'unica transazione.
- **Interfaccia:**
  - testi in italiano, tema scuro, un solo colore di accento;
  - pulsanti principali alti almeno 48 px;
  - velocità in m/s con 2 decimali, ampiezze in mm (§8);
  - barra spaziatrice per avviare o fermare la serie, Ctrl+Z per annullare l'ultima ripetizione (§13).
- **Colori della perdita di velocità (§10):** rosso con perdita ≥ soglia; giallo entro 3 punti dalla soglia; verde negli altri casi. Soglia predefinita 10%.
- **Sensore comandato solo con `$T`, `$D`, `$F`.** Gli eventi del sensore arrivano da altri thread: nell'interfaccia si passano al thread grafico **sempre** con `Dispatcher.InvokeAsync`, **mai** con `Invoke`, che può bloccare.
- **Commit:** ogni messaggio di commit termina con la riga `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Cosa controllare in revisione

1. **Sensore scollegato durante una serie.** La serie va chiusa come "interrotta" e salvata con i campioni raccolti. L'interfaccia torna pronta e mostra un messaggio rosso; il programma non si blocca né va in crash. Test nei Task 5 e 6, prova manuale nel Task 9.
2. **Salvataggio nel database non riuscito** (file bloccato, disco pieno, dato non valido). I campioni non vanno persi: si scrivono in un CSV di emergenza e l'utente vede dove. Test nel Task 6.
3. **Dati inseriti non validi** (carico vuoto, "abc", carico negativo, massa 0, nessun atleta). Serve un messaggio chiaro e la serie non deve partire. Test di `Numeri` e `SessioneAllenamento` nel Task 6, prova manuale nel Task 9.
4. **Finestra chiusa durante una serie.** Prima di uscire la serie va fermata e salvata. Prova manuale nel Task 9.
5. **Barra spaziatrice premuta mentre si scrive** un nome o un carico. Non deve avviare la serie. Prova manuale nel Task 9.

---

## Struttura dei file

```
src/ErgoSpeed.Analysis/Segnale/VelocitaDalVivo.cs        velocità per la traccia dal vivo (§6)
src/ErgoSpeed.Device/Usb/SensoreUsb.cs                   (modifica) avvio nel ciclo, log limitato, doppia chiusura
src/ErgoSpeed.Device/Diagnostica/LogDiagnostica.cs       (modifica) nessuna eccezione per nessun errore
src/ErgoSpeed.Data/ErgoSpeed.Data.csproj
src/ErgoSpeed.Data/Modelli.cs                            Atleta, Esercizio, Preferenze, SerieDaSalvare, ...
src/ErgoSpeed.Data/Migrazioni.cs                         schema e dati iniziali
src/ErgoSpeed.Data/Archivio.cs                           atleti, massa, esercizi, soglie, impostazioni
src/ErgoSpeed.Data/Archivio.Serie.cs                     sessioni e serie (transazione)
src/ErgoSpeed.Data/CodificaCampioni.cs                   campioni compressi
src/ErgoSpeed.Data/Backup.cs                             backup giornaliero
src/ErgoSpeed.Live/ErgoSpeed.Live.csproj
src/ErgoSpeed.Live/SerieDalVivo.cs
src/ErgoSpeed.Live/SessioneAllenamento.cs
src/ErgoSpeed.Live/Numeri.cs
src/ErgoSpeed.Live/OpzioniAvvio.cs
src/ErgoSpeed.App/ErgoSpeed.App.csproj                   WPF, nome dell'eseguibile ErgoSpeedNext
src/ErgoSpeed.App/App.xaml(.cs), Tema.xaml, Servizi.cs, Colori.cs
src/ErgoSpeed.App/MainWindow.xaml(.cs)
src/ErgoSpeed.App/ViewModels/MainViewModel.cs, LiveViewModel.cs, ImpostazioniViewModel.cs, SegnapostoViewModel.cs
src/ErgoSpeed.App/Views/LiveView.xaml(.cs), ImpostazioniView.xaml(.cs)
tests/ErgoSpeed.Tests/...                                VelocitaDalVivoTest, ArchivioTest, BackupTest, ArchivioSerieTest,
                                                         SerieDalVivoTest, SessioneAllenamentoTest, NumeriTest, OpzioniAvvioTest
tests/ErgoSpeed.Tests/Supporto/DatabaseTemporaneo.cs, SensoreFinto.cs
```

---

### Task 1: Velocità dal vivo (§6)

**File:**
- Creare: `src/ErgoSpeed.Analysis/Segnale/VelocitaDalVivo.cs`
- Test: `tests/ErgoSpeed.Tests/VelocitaDalVivoTest.cs`

**Interfacce:**
- Usa: `Campione`; per i test `SegnaliSintetici.DaFunzione` e `Traiettoria` (piano 1).
- Produce (namespace `ErgoSpeed.Analysis.Segnale`):
  - `readonly record struct PuntoTraccia(double TempoS, double PosizioneMm, double VelocitaMs)`;
  - `VelocitaDalVivo.Calcola(IReadOnlyList<Campione>) : IReadOnlyList<PuntoTraccia>`, che restituisce un punto per campione.
- **Calcolo:** differenza centrata su ±2 campioni, poi media mobile sui 20 ms precedenti. La media guarda solo indietro, così la traccia non aspetta i campioni futuri.

- [ ] **Passo 1: creare il branch e scrivere i test che devono fallire**

```powershell
git switch -c piano-3
```

`tests/ErgoSpeed.Tests/VelocitaDalVivoTest.cs`:

```csharp
using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public class VelocitaDalVivoTest
{
    [Fact]
    public void VelocitaCostante_StessoValoreOvunque()
    {
        // 1 mm ogni 2 ms = 0,5 m/s
        var campioni = Enumerable.Range(0, 200).Select(i => new Campione(i * 0.002, 100 + i)).ToList();

        var traccia = VelocitaDalVivo.Calcola(campioni);

        Assert.Equal(200, traccia.Count);
        Assert.All(traccia, p => Assert.InRange(p.VelocitaMs, 0.4999, 0.5001));
        Assert.Equal(campioni.Select(c => c.PosizioneMm), traccia.Select(p => p.PosizioneMm));
    }

    [Fact]
    public void Fermo_VelocitaZero()
    {
        var traccia = VelocitaDalVivo.Calcola(new Traiettoria(400).Fermo(2).Campioni());

        Assert.All(traccia, p => Assert.Equal(0, p.VelocitaMs));
    }

    [Fact]
    public void Sinusoide_PiccoEntroIlTrePercento()
    {
        // ampiezza 300 mm, periodo 2 s: picco teorico 0,3 · 2π / 2 = 0,9425 m/s
        var campioni = SegnaliSintetici.DaFunzione(t => 400 + 300 * Math.Sin(Math.PI * t), 4);

        double picco = VelocitaDalVivo.Calcola(campioni).Max(p => Math.Abs(p.VelocitaMs));

        Assert.InRange(picco, 0.9425 * 0.97, 0.9425 * 1.03);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void PochiCampioni_NessunaEccezione(int quanti)
    {
        var campioni = Enumerable.Range(0, quanti).Select(i => new Campione(i * 0.01, 100)).ToList();

        var traccia = VelocitaDalVivo.Calcola(campioni);

        Assert.Equal(quanti, traccia.Count);
        Assert.All(traccia, p => Assert.Equal(0, p.VelocitaMs));
    }
}
```

- [ ] **Passo 2: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~VelocitaDalVivoTest"`
Atteso: la compilazione fallisce, perché `VelocitaDalVivo` non esiste.

- [ ] **Passo 3: scrivere l'implementazione**

`src/ErgoSpeed.Analysis/Segnale/VelocitaDalVivo.cs`:

```csharp
namespace ErgoSpeed.Analysis.Segnale;

/// <summary>Punto della traccia dal vivo: posizione in mm, velocità in m/s.</summary>
public readonly record struct PuntoTraccia(double TempoS, double PosizioneMm, double VelocitaMs);

/// <summary>
/// Velocità per la traccia mostrata durante la serie (specifica §6): differenza centrata su ±2 campioni, poi media
/// mobile sui 20 ms precedenti. Le misure delle ripetizioni non la usano: usano il segnale filtrato di
/// ElaborazioneSegnale.
/// </summary>
public static class VelocitaDalVivo
{
    public const int Semiampiezza = 2;
    public const double FinestraMediaS = 0.020;

    public static IReadOnlyList<PuntoTraccia> Calcola(IReadOnlyList<Campione> campioni)
    {
        int n = campioni.Count;
        var grezza = new double[n];
        for (int i = 0; i < n; i++)
        {
            int a = Math.Max(0, i - Semiampiezza), b = Math.Min(n - 1, i + Semiampiezza);
            double dt = campioni[b].TempoS - campioni[a].TempoS;
            grezza[i] = dt > 0 ? (campioni[b].PosizioneMm - campioni[a].PosizioneMm) / 1000 / dt : 0;
        }

        var punti = new PuntoTraccia[n];
        double somma = 0;
        int inizio = 0;
        for (int i = 0; i < n; i++)
        {
            somma += grezza[i];
            while (campioni[i].TempoS - campioni[inizio].TempoS > FinestraMediaS) somma -= grezza[inizio++];
            punti[i] = new PuntoTraccia(campioni[i].TempoS, campioni[i].PosizioneMm, somma / (i - inizio + 1));
        }
        return punti;
    }
}
```

- [ ] **Passo 4: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~VelocitaDalVivoTest"`
Atteso: 5 test superati.

- [ ] **Passo 5: commit**

```powershell
git add -A
git commit -m "Velocità dal vivo per la traccia (specifica §6)" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 2: `SensoreUsb` e log: correzioni rimandate dal piano 2

**File:**
- Modificare: `src/ErgoSpeed.Device/Usb/SensoreUsb.cs` (sostituire tutto il contenuto)
- Modificare: `src/ErgoSpeed.Device/Diagnostica/LogDiagnostica.cs` (il filtro del `catch`)
- Test: `tests/ErgoSpeed.Tests/SensoreUsbTest.cs`, `tests/ErgoSpeed.Tests/LogSuFileTest.cs` (aggiunte)

**Interfacce:**
- Usa: `CanaleFinto` (con `UltimoReportDopoStop`, `FlussoDopoAvvio`), `FornitoreFinto`, `LogInMemoria` e `ReportReali` (piano 2).
- Produce: la stessa interfaccia pubblica di `SensoreUsb`, con questi comportamenti nuovi:
  - **`AvviaAsync` affida l'avvio al ciclo in background.** Il ciclo invia `$T`, smaltisce i report ancora in arrivo (fino a 500 ms), azzera il decodificatore e invia `$F`. Il Task termina quando `$F` è stato inviato. Così l'ultimo report che il sensore manda dopo `$T` non finisce nella serie nuova: il collaudo del piano 2 ha confermato che quel report esiste.
  - **`DisposeAsync` chiamato due volte** non dà errore. `Collega()` dopo `DisposeAsync` lancia `ObjectDisposedException`.
  - **Report scartati nel log:** al massimo 20 righe per acquisizione. Allo stop si scrive una riga di riepilogo se ce ne sono stati di più.
  - **Thread degli eventi:** lo stato `Acquisizione` arriva dal thread del ciclo, il ritorno a `Collegato` dopo lo stop dal chiamante di `FermaAsync`.
- **`LogSuFile.Scrivi`** non lascia uscire nessuna eccezione, nemmeno su un percorso non valido.

- [ ] **Passo 1: scrivere i test che devono fallire**

Aggiungere in fondo alla classe `SensoreUsbTest` (prima della `}` finale):

```csharp
    [Fact]
    public async Task UltimoReportDopoStopAllAvvio_NonEntraNellaSerie()
    {
        var canale = new CanaleFinto { UltimoReportDopoStop = true, FlussoDopoAvvio = [ReportReali.Dati2] };
        await using var sensore = Crea(new FornitoreFinto(canale));
        var ricevuti = new List<Campione>();
        sensore.CampioniRicevuti += (_, lotto) => { lock (ricevuti) ricevuti.AddRange(lotto); };
        sensore.Collega();
        await Attendi(() => sensore.Stato == StatoSensore.Collegato, "collegato");

        await sensore.AvviaAsync();
        await Attendi(() => { lock (ricevuti) return ricevuti.Count >= 8; }, "8 campioni");
        await Task.Delay(50);

        lock (ricevuti)
        {
            Assert.Equal(8, ricevuti.Count);
            Assert.Equal(317, ricevuti[0].PosizioneMm);
            Assert.Equal(18120 / 12e6, ricevuti[0].TempoS, 12);
        }
    }

    [Fact]
    public async Task ChiusuraDoppia_NessunErrore_CollegaDopoLaChiusuraVieta()
    {
        var sensore = Crea(new FornitoreFinto(new CanaleFinto()));
        sensore.Collega();
        await Attendi(() => sensore.Stato == StatoSensore.Collegato, "collegato");

        await sensore.DisposeAsync();
        var errore = await Record.ExceptionAsync(() => sensore.DisposeAsync().AsTask());

        Assert.Null(errore);
        Assert.Throws<ObjectDisposedException>(() => sensore.Collega());
    }

    [Fact]
    public async Task MoltiReportScartati_NelLogSoloIPrimiVentiEUnRiepilogo()
    {
        var log = new LogInMemoria();
        var flusso = Enumerable.Repeat<byte[]?>(ReportReali.RispostaIdentificazione, 30).Append(ReportReali.Dati1).ToList();
        var canale = new CanaleFinto { FlussoDopoAvvio = flusso };
        await using var sensore = Crea(new FornitoreFinto(canale), log);
        int campioni = 0;
        sensore.CampioniRicevuti += (_, lotto) => Interlocked.Add(ref campioni, lotto.Count);
        sensore.Collega();
        await Attendi(() => sensore.Stato == StatoSensore.Collegato, "collegato");

        await sensore.AvviaAsync();
        await Attendi(() => Volatile.Read(ref campioni) == 8, "8 campioni");
        await sensore.FermaAsync();

        Assert.Equal(20, log.Righe.Count(r => r.StartsWith("Report scartato:", StringComparison.Ordinal)));
        Assert.Contains(log.Righe, r => r.Contains("30") && r.Contains("scartati", StringComparison.OrdinalIgnoreCase));
    }
```

Aggiungere in fondo alla classe `LogSuFileTest`:

```csharp
    [Fact]
    public void PercorsoNonValido_NessunaEccezione()
    {
        var log = new LogSuFile("C:\\cartella\0non valida");

        Assert.Null(Record.Exception(() => log.Scrivi("messaggio")));
    }
```

- [ ] **Passo 2: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~SensoreUsbTest|FullyQualifiedName~LogSuFileTest"`
Atteso: 4 test non superati:
- `UltimoReportDopoStopAllAvvio`: il primo campione è 325, non 317;
- `ChiusuraDoppia`: `ObjectDisposedException` dal secondo `Cancel`;
- `MoltiReportScartati`: 30 righe nel log invece di 20;
- `PercorsoNonValido`: `ArgumentException`.

Se `PercorsoNonValido` passa già, `Directory.CreateDirectory` su questo sistema dà `IOException`: annotarlo nel registro come ruling, il test resta.

- [ ] **Passo 3: scrivere l'implementazione**

In `src/ErgoSpeed.Device/Diagnostica/LogDiagnostica.cs` sostituire:

```csharp
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // il log è solo diagnostica: si ignora l'errore
        }
```

con:

```csharp
        catch (Exception)
        {
            // il log è solo diagnostica: nessun errore (disco, permessi, percorso non valido) deve uscire da qui
        }
```

`src/ErgoSpeed.Device/Usb/SensoreUsb.cs` (contenuto completo):

```csharp
using ErgoSpeed.Analysis;
using ErgoSpeed.Device.Diagnostica;
using ErgoSpeed.Device.Protocollo;

namespace ErgoSpeed.Device.Usb;

/// <summary>
/// Sensore ErgoSpeed reale. Collega() avvia un ciclo in background che cerca il sensore, lo identifica, esegue gli
/// avvii e legge i report. StatoCambiato e CampioniRicevuti arrivano da quel thread, tranne il ritorno a Collegato
/// dopo uno stop, che arriva dal chiamante di FermaAsync. Gli eventi partono dentro un lock: chi ascolta non deve
/// bloccarsi in attesa di un altro thread (nell'interfaccia: Dispatcher.InvokeAsync, mai Invoke).
/// </summary>
public sealed class SensoreUsb(IFornitoreCanale fornitore, ILogDiagnostica? log = null, TimeSpan? intervalloRicerca = null)
    : ISensore
{
    private const int TimeoutLetturaMs = 100;
    private const int TimeoutSvuotamentoMs = 50;
    private const int MassimoScartatiNelLog = 20;
    private static readonly TimeSpan AttesaIdentificazione = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan IntervalloControlloPresenza = TimeSpan.FromSeconds(1);

    private readonly ILogDiagnostica _log = log ?? LogNullo.Istanza;
    private readonly TimeSpan _intervalloRicerca = intervalloRicerca ?? TimeSpan.FromSeconds(2);
    private readonly DecodificatoreReport _decodificatore = new();
    private readonly object _lock = new();
    private readonly System.Diagnostics.Stopwatch _senzaDati = new();
    private ICanaleHid? _canale;
    private CancellationTokenSource? _cts;
    private Task? _ciclo;
    private TaskCompletionSource? _avvio;
    private volatile bool _acquisizione;
    private int _scartati;
    private bool _chiuso;

    public StatoSensore Stato { get; private set; } = StatoSensore.NonCollegato;

    public int? TipoScheda { get; private set; }

    public event EventHandler<StatoSensore>? StatoCambiato;
    public event EventHandler<IReadOnlyList<Campione>>? CampioniRicevuti;

    public void Collega()
    {
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_chiuso, this);
            if (_ciclo is not null) return;
            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            _ciclo = Task.Factory.StartNew(() => Ciclo(token), token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }
    }

    /// <summary>
    /// Chiede al ciclo di avviare l'acquisizione ($T, smaltimento dell'ultimo report, $F). Il Task termina quando $F
    /// è stato inviato; se l'avvio non riesce termina con InvalidOperationException.
    /// </summary>
    public Task AvviaAsync(CancellationToken ct = default)
    {
        lock (_lock)
        {
            if (_canale is null) throw new InvalidOperationException("Sensore non collegato.");
            if (_acquisizione) return Task.CompletedTask;
            _avvio ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            return _avvio.Task;
        }
    }

    public async Task FermaAsync()
    {
        Task? avvioInCorso;
        lock (_lock) avvioInCorso = _avvio?.Task;
        if (avvioInCorso is not null)
        {
            try { await avvioInCorso; }
            catch (InvalidOperationException) { /* l'avvio non è riuscito: non c'è niente da fermare */ }
        }

        lock (_lock)
        {
            if (!_acquisizione) return;
            _acquisizione = false;
            try { _canale?.Scrivi(ProtocolloErgoSpeed.Stop); }
            catch (Exception e)
            {
                // un eventuale scollegamento lo gestisce il ciclo
                _log.Scrivi($"Stop non inviato: {e.GetType().Name}: {e.Message}");
            }
            if (_scartati > MassimoScartatiNelLog)
                _log.Scrivi($"Report scartati in questa acquisizione: {_scartati} (nel log solo i primi {MassimoScartatiNelLog}).");
            if (_canale is not null) CambiaStato(StatoSensore.Collegato);
        }
    }

    public async ValueTask DisposeAsync()
    {
        lock (_lock)
        {
            if (_chiuso) return;
            _chiuso = true;
        }
        await FermaAsync();
        _cts?.Cancel();
        if (_ciclo is not null) await _ciclo;
        lock (_lock)
        {
            _canale?.Dispose();
            _canale = null;
        }
        _cts?.Dispose();
    }

    private void Ciclo(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                Passo(ct);
            }
            catch (Exception e)
            {
                // nessun errore deve fermare il ciclo: si chiude il canale e si ricomincia la ricerca
                _log.Scrivi($"Errore imprevisto nel ciclo del sensore: {e}");
                GestisciScollegamento(e);
                ct.WaitHandle.WaitOne(_intervalloRicerca);
            }
        }
        lock (_lock)
        {
            _avvio?.TrySetException(new InvalidOperationException("Sensore chiuso."));
            _avvio = null;
        }
    }

    private void Passo(CancellationToken ct)
    {
        var canale = _canale;
        if (canale is null)
        {
            if (!ProvaACollegare()) ct.WaitHandle.WaitOne(_intervalloRicerca);
            return;
        }

        TaskCompletionSource? avvio;
        lock (_lock) avvio = _avvio;
        if (avvio is not null)
        {
            EseguiAvvio(canale, avvio);
            return;
        }

        byte[]? report;
        try
        {
            report = canale.Leggi(TimeoutLetturaMs);
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException)
        {
            GestisciScollegamento(e);
            return;
        }
        if (report is null)
        {
            ControllaPresenza(canale);
            return;
        }
        _senzaDati.Restart();

        // controllo, decodifica e consegna sotto il lock: Avvia/Ferma non si intrecciano con un lotto a metà
        lock (_lock)
        {
            if (!_acquisizione || !ReferenceEquals(canale, _canale)) return;
            var campioni = _decodificatore.Decodifica(report);
            if (campioni is null)
            {
                if (++_scartati <= MassimoScartatiNelLog) _log.Scrivi($"Report scartato: {Esadecimale.Formatta(report)}");
                return;
            }
            Notifica(() => CampioniRicevuti?.Invoke(this, campioni));
        }
    }

    private void EseguiAvvio(ICanaleHid canale, TaskCompletionSource avvio)
    {
        try
        {
            canale.Scrivi(ProtocolloErgoSpeed.Stop);
            // dopo $T il sensore manda un ultimo report di dati: non deve finire nella serie nuova
            var limite = DateTime.UtcNow + AttesaIdentificazione;
            while (canale.Leggi(TimeoutSvuotamentoMs) is not null && DateTime.UtcNow < limite)
            {
            }
            lock (_lock)
            {
                _decodificatore.Azzera();
                _scartati = 0;
                _acquisizione = true;
                canale.Scrivi(ProtocolloErgoSpeed.Avvio);
                _avvio = null;
                CambiaStato(StatoSensore.Acquisizione);
            }
            _senzaDati.Restart();
            avvio.TrySetResult();
        }
        catch (Exception e)
        {
            lock (_lock)
            {
                _acquisizione = false;
                _avvio = null;
            }
            _log.Scrivi($"Avvio non riuscito: {e.GetType().Name}: {e.Message}");
            avvio.TrySetException(new InvalidOperationException($"Avvio del sensore non riuscito: {e.Message}", e));
            if (e is IOException or ObjectDisposedException) GestisciScollegamento(e);
        }
    }

    /// <summary>Dopo un secondo senza report (e poi ogni secondo) verifica che il sensore sia ancora collegato.</summary>
    private void ControllaPresenza(ICanaleHid canale)
    {
        if (_senzaDati.Elapsed < IntervalloControlloPresenza) return;
        _senzaDati.Restart();
        if (!canale.Presente()) GestisciScollegamento(new IOException("il sensore non risulta più collegato"));
    }

    private bool ProvaACollegare()
    {
        ICanaleHid? canale;
        try
        {
            canale = fornitore.TryApri();
        }
        catch (Exception e)
        {
            _log.Scrivi($"Errore nella ricerca del sensore: {e.Message}");
            return false;
        }
        if (canale is null) return false;

        try
        {
            canale.Scrivi(ProtocolloErgoSpeed.Stop);
            // dopo $T il sensore manda un ultimo report di dati: va smaltito, altrimenti sembrerebbe la risposta a $D
            var limiteSvuotamento = DateTime.UtcNow + AttesaIdentificazione;
            while (canale.Leggi(TimeoutLetturaMs) is not null && DateTime.UtcNow < limiteSvuotamento)
            {
            }
            canale.Scrivi(ProtocolloErgoSpeed.Identificazione);
            var limite = DateTime.UtcNow + AttesaIdentificazione;
            byte[]? risposta = null;
            while (risposta is null && DateTime.UtcNow < limite) risposta = canale.Leggi(TimeoutLetturaMs);
            TipoScheda = risposta is null ? null : ProtocolloErgoSpeed.TipoScheda(risposta);
        }
        catch (Exception e)
        {
            _log.Scrivi($"Sensore trovato ma non risponde: {e.GetType().Name}: {e.Message}");
            canale.Dispose();
            return false;
        }

        _log.Scrivi($"Sensore collegato, scheda tipo {TipoScheda?.ToString() ?? "sconosciuto"}.");
        lock (_lock)
        {
            _acquisizione = false;
            _canale = canale;
            _senzaDati.Restart();
            CambiaStato(StatoSensore.Collegato);
        }
        return true;
    }

    private void GestisciScollegamento(Exception e)
    {
        bool eraInAcquisizione;
        lock (_lock)
        {
            eraInAcquisizione = _acquisizione;
            _acquisizione = false;
            _avvio?.TrySetException(new InvalidOperationException("Sensore non collegato: scollegato durante l'avvio."));
            _avvio = null;
            try { _canale?.Dispose(); }
            catch (Exception chiusura) { _log.Scrivi($"Chiusura del canale non riuscita: {chiusura.Message}"); }
            _canale = null;
            if (Stato != StatoSensore.NonCollegato) CambiaStato(StatoSensore.NonCollegato);
        }
        _log.Scrivi($"Sensore scollegato{(eraInAcquisizione ? " durante l'acquisizione" : "")}: {e.Message}");
    }

    /// <summary>Sempre chiamato dentro _lock: le transizioni di stato restano in ordine.</summary>
    private void CambiaStato(StatoSensore nuovo)
    {
        Stato = nuovo;
        Notifica(() => StatoCambiato?.Invoke(this, nuovo));
    }

    /// <summary>Un errore di chi ascolta finisce nel log e non ferma il sensore.</summary>
    private void Notifica(Action evento)
    {
        try
        {
            evento();
        }
        catch (Exception e)
        {
            _log.Scrivi($"Errore in un gestore di eventi del sensore: {e}");
        }
    }
}
```

- [ ] **Passo 4: eseguire i test e verificare che passino**

Comando: `dotnet test`. Poi ripetere 5 volte `dotnet test --no-build --filter "FullyQualifiedName~SensoreUsbTest"`, perché i test dipendono dai tempi.
Atteso: suite completa verde, e `SensoreUsbTest` sempre tutto verde (17 test).

- [ ] **Passo 5: commit**

```powershell
git add -A
git commit -m "SensoreUsb: avvio nel ciclo senza l'ultimo report, log limitato, doppia chiusura; log mai bloccante" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 3: `ErgoSpeed.Data`: database, atleti, esercizi, preferenze, backup

**File:**
- Creare il progetto: `src/ErgoSpeed.Data/ErgoSpeed.Data.csproj`
- Creare: `src/ErgoSpeed.Data/Modelli.cs`, `Migrazioni.cs`, `Archivio.cs`, `Backup.cs`
- Creare: `tests/ErgoSpeed.Tests/Supporto/DatabaseTemporaneo.cs`
- Test: `tests/ErgoSpeed.Tests/ArchivioTest.cs`, `tests/ErgoSpeed.Tests/BackupTest.cs`

**Interfacce:**
- Usa: `MetricaPrincipale` (`ErgoSpeed.Analysis.Ripetizioni`).
- Produce (namespace `ErgoSpeed.Data`):
  - record `Atleta(long Id, string Nome, string Cognome, string? Squadra, DateOnly? DataNascita, string? Note)`, con la proprietà `NomeCompleto`;
  - record `Esercizio(long Id, string Nome, bool ConcentricaVersoAlto, bool IniziaConEccentrica, double QuotaMassaCorporea, double MvtMs, double AmpiezzaMinimaMm, double? SogliaPerdita)`;
  - record `Preferenze(MetricaPrincipale Metrica = Mpv, double SogliaPerdita = 0.10, bool SegnaleAcustico = true, string? SimulatoreFile = null)`;
  - classe `Archivio(string percorsoDb)`, con:
    - `PercorsoDb`, `static CartellaPredefinita`, `static Predefinito()`, `Inizializza()`;
    - `CreaAtleta`, `Atleti()`, `RegistraMassaCorporea`, `UltimaMassaCorporea`, `static ValidaMassa(double)`;
    - `Esercizi()`, `AggiornaEsercizio(Esercizio)`, `ImpostaSogliaAtletaEsercizio`, `SogliaPerdita(long atletaId, Esercizio, double sogliaGlobale)`;
    - `LeggiImpostazione`, `ScriviImpostazione`, `CancellaImpostazione`, `LeggiPreferenze()`, `SalvaPreferenze(Preferenze)`;
    - `CopiaIn(string file)`, che salva una copia coerente con `VACUUM INTO`;
  - `Backup.SeNecessario(Archivio, DateTime adesso) : string?`, con la costante `Backup.DaConservare = 10`;
  - per i test (namespace `ErgoSpeed.Tests.Supporto`): `DatabaseTemporaneo`, con `Archivio`, `Cartella` ed `Esercizio(nome)`.
- **Errori:** i dati non validi danno `ArgumentException` con un messaggio in italiano senza nome del parametro, perché finisce così com'è nell'interfaccia.
- **Esercizi iniziali** (§18):
  - Squat: MVT 0,30, quota 100%;
  - Panca piana: MVT 0,17, quota 0%;
  - Stacco da terra: MVT 0,15, quota 100%, inizia con concentrica;
  - Salto (CMJ): quota 100%;
  - Trazioni alla sbarra: quota 100%, inizia con concentrica.

  Per salto e trazioni la specifica non dà una MVT: si usano 0,30 e 0,20 come valori provvisori, modificabili.

  Tutti hanno ampiezza minima 100 mm e concentrica verso l'alto, cioè filo che esce. Le tabelle dei profili arrivano con il piano 4, come migrazione 2.

- [ ] **Passo 1: creare il progetto**

```powershell
dotnet new classlib -n ErgoSpeed.Data -o src/ErgoSpeed.Data
Remove-Item src/ErgoSpeed.Data/Class1.cs
dotnet add src/ErgoSpeed.Data reference src/ErgoSpeed.Analysis
dotnet add src/ErgoSpeed.Data package Microsoft.Data.Sqlite
dotnet sln ErgoSpeed.slnx add src/ErgoSpeed.Data/ErgoSpeed.Data.csproj --solution-folder src
dotnet add tests/ErgoSpeed.Tests reference src/ErgoSpeed.Data
```

- [ ] **Passo 2: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/Supporto/DatabaseTemporaneo.cs`:

```csharp
using ErgoSpeed.Data;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.Tests.Supporto;

/// <summary>Database nuovo in una cartella temporanea, cancellata alla fine del test.</summary>
public sealed class DatabaseTemporaneo : IDisposable
{
    public DatabaseTemporaneo()
    {
        Archivio = new Archivio(Path.Combine(Cartella, "ergospeed.db"));
        Archivio.Inizializza();
    }

    public string Cartella { get; } = Path.Combine(Path.GetTempPath(), $"ergospeed-db-{Guid.NewGuid():N}");

    public Archivio Archivio { get; }

    public Esercizio Esercizio(string nome) => Archivio.Esercizi().Single(e => e.Nome == nome);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(Cartella, recursive: true); }
        catch (IOException) { /* file ancora aperto da un test fallito: resta nella cartella temporanea */ }
    }
}
```

`tests/ErgoSpeed.Tests/ArchivioTest.cs`:

```csharp
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class ArchivioTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();

    private Archivio Archivio => _db.Archivio;

    public void Dispose() => _db.Dispose();

    [Fact]
    public void NuovoDatabase_EserciziPredefiniti()
    {
        var esercizi = Archivio.Esercizi();

        Assert.Equal(new[] { "Squat", "Panca piana", "Stacco da terra", "Salto (CMJ)", "Trazioni alla sbarra" },
            esercizi.Select(e => e.Nome));
        var squat = _db.Esercizio("Squat");
        Assert.Equal((0.30, 1.0, 100.0, true, true), (squat.MvtMs, squat.QuotaMassaCorporea, squat.AmpiezzaMinimaMm,
            squat.ConcentricaVersoAlto, squat.IniziaConEccentrica));
        Assert.Equal((0.17, 0.0), (_db.Esercizio("Panca piana").MvtMs, _db.Esercizio("Panca piana").QuotaMassaCorporea));
        Assert.False(_db.Esercizio("Stacco da terra").IniziaConEccentrica);
        Assert.Equal(0.15, _db.Esercizio("Stacco da terra").MvtMs);
    }

    [Fact]
    public void InizializzaDueVolte_NessunDuplicato()
    {
        Archivio.Inizializza();

        Assert.Equal(5, Archivio.Esercizi().Count);
    }

    [Fact]
    public void Atleti_OrdinatiPerCognome()
    {
        Archivio.CreaAtleta("Mario", "Rossi", "Juniores");
        Archivio.CreaAtleta("Anna", "Bianchi", dataNascita: new DateOnly(2005, 3, 14));

        var atleti = Archivio.Atleti();

        Assert.Equal(new[] { "Anna Bianchi", "Mario Rossi" }, atleti.Select(a => a.NomeCompleto));
        Assert.Equal(new DateOnly(2005, 3, 14), atleti[0].DataNascita);
        Assert.Equal("Juniores", atleti[1].Squadra);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AtletaSenzaNome_Errore(string nome)
    {
        var errore = Assert.Throws<ArgumentException>(() => Archivio.CreaAtleta(nome, "Rossi"));

        Assert.Equal("Il nome dell'atleta è obbligatorio.", errore.Message);
    }

    [Fact]
    public void MassaCorporea_RestituisceLUltima()
    {
        long id = Archivio.CreaAtleta("Mario", "Rossi");
        Assert.Null(Archivio.UltimaMassaCorporea(id));

        Archivio.RegistraMassaCorporea(id, new DateTime(2026, 12, 1), 80);
        Archivio.RegistraMassaCorporea(id, new DateTime(2026, 12, 7), 81.5);

        Assert.Equal(81.5, Archivio.UltimaMassaCorporea(id));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(double.NaN)]
    [InlineData(500)]
    public void MassaNonValida_Errore(double kg)
    {
        long id = Archivio.CreaAtleta("Mario", "Rossi");

        var errore = Assert.Throws<ArgumentException>(() => Archivio.RegistraMassaCorporea(id, DateTime.Now, kg));

        Assert.StartsWith("Massa corporea non valida", errore.Message);
    }

    [Fact]
    public void SogliaPerdita_PrimaAtletaEsercizioPoiEsercizioPoiGlobale()
    {
        long id = Archivio.CreaAtleta("Mario", "Rossi");
        var squat = _db.Esercizio("Squat");
        Assert.Equal(0.10, Archivio.SogliaPerdita(id, squat, 0.10));

        Archivio.AggiornaEsercizio(squat with { SogliaPerdita = 0.12 });
        Assert.Equal(0.12, Archivio.SogliaPerdita(id, _db.Esercizio("Squat"), 0.10));

        Archivio.ImpostaSogliaAtletaEsercizio(id, squat.Id, 0.15);
        Assert.Equal(0.15, Archivio.SogliaPerdita(id, _db.Esercizio("Squat"), 0.10));

        Archivio.ImpostaSogliaAtletaEsercizio(id, squat.Id, null);
        Assert.Equal(0.12, Archivio.SogliaPerdita(id, _db.Esercizio("Squat"), 0.10));
    }

    [Fact]
    public void Preferenze_PredefiniteSalvateERilette()
    {
        Assert.Equal(new Preferenze(), Archivio.LeggiPreferenze());

        var nuove = new Preferenze(MetricaPrincipale.VelocitaMedia, 0.2, false, "C:\\prove\\serie.csv");
        Archivio.SalvaPreferenze(nuove);

        Assert.Equal(nuove, Archivio.LeggiPreferenze());
        Archivio.SalvaPreferenze(nuove with { SimulatoreFile = null });
        Assert.Null(Archivio.LeggiPreferenze().SimulatoreFile);
    }

    [Fact]
    public void Preferenze_ValoriNonValidiNelDatabase_SiUsanoIPredefiniti()
    {
        Archivio.ScriviImpostazione("MetricaPrincipale", "7");
        Archivio.ScriviImpostazione("SogliaPerdita", "abc");
        Archivio.ScriviImpostazione("SegnaleAcustico", "forse");

        Assert.Equal(new Preferenze(), Archivio.LeggiPreferenze());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(-0.1)]
    public void SogliaNonValida_Errore(double soglia)
    {
        Assert.Throws<ArgumentException>(() => Archivio.SalvaPreferenze(new Preferenze(SogliaPerdita: soglia)));
    }
}
```

`tests/ErgoSpeed.Tests/BackupTest.cs`:

```csharp
using ErgoSpeed.Data;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class BackupTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();

    private string CartellaBackup => Path.Combine(_db.Cartella, "backup");

    public void Dispose() => _db.Dispose();

    [Fact]
    public void PrimoAvvio_CreaUnaCopiaApribile()
    {
        _db.Archivio.CreaAtleta("Mario", "Rossi");

        string? copia = Backup.SeNecessario(_db.Archivio, new DateTime(2026, 12, 7, 10, 0, 0));

        Assert.Equal(Path.Combine(CartellaBackup, "ergospeed_20261207_100000.db"), copia);
        Assert.Single(new Archivio(copia!).Atleti());
    }

    [Fact]
    public void MenoDiUnGiornoDopo_NessunaCopia_UnGiornoDopo_NuovaCopia()
    {
        Backup.SeNecessario(_db.Archivio, new DateTime(2026, 12, 7, 10, 0, 0));

        Assert.Null(Backup.SeNecessario(_db.Archivio, new DateTime(2026, 12, 7, 20, 0, 0)));
        Assert.NotNull(Backup.SeNecessario(_db.Archivio, new DateTime(2026, 12, 8, 10, 0, 1)));
        Assert.Equal(2, Directory.GetFiles(CartellaBackup).Length);
    }

    [Fact]
    public void Dodici_SiTengonoLeUltimeDieci()
    {
        for (int giorno = 1; giorno <= 12; giorno++)
            Backup.SeNecessario(_db.Archivio, new DateTime(2026, 11, giorno, 9, 0, 0));

        var rimasti = Directory.GetFiles(CartellaBackup).Select(Path.GetFileName).Order().ToList();

        Assert.Equal(Backup.DaConservare, rimasti.Count);
        Assert.Equal("ergospeed_20261103_090000.db", rimasti[0]);
        Assert.Equal("ergospeed_20261112_090000.db", rimasti[^1]);
    }
}
```

- [ ] **Passo 3: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~ArchivioTest|FullyQualifiedName~BackupTest"`
Atteso: la compilazione fallisce, perché `Archivio`, `Esercizio`, `Preferenze` e `Backup` non esistono.

- [ ] **Passo 4: scrivere l'implementazione**

`src/ErgoSpeed.Data/Modelli.cs`:

```csharp
using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Data;

public sealed record Atleta(long Id, string Nome, string Cognome, string? Squadra, DateOnly? DataNascita, string? Note)
{
    public string NomeCompleto => $"{Nome} {Cognome}".Trim();
}

/// <summary>Parametri di un esercizio (specifica §7, §10, §11). Soglia di perdita come frazione, null = globale.</summary>
public sealed record Esercizio(long Id, string Nome, bool ConcentricaVersoAlto, bool IniziaConEccentrica,
    double QuotaMassaCorporea, double MvtMs, double AmpiezzaMinimaMm, double? SogliaPerdita);

/// <summary>Impostazioni generali. SogliaPerdita come frazione (0,10 = 10%).</summary>
public sealed record Preferenze(MetricaPrincipale Metrica = MetricaPrincipale.Mpv, double SogliaPerdita = 0.10,
    bool SegnaleAcustico = true, string? SimulatoreFile = null);

public enum TipoSessione { Allenamento, Profilo }

public enum StatoSerie { Completa, Interrotta }

/// <summary>Una ripetizione con il suo stato: Perdita come frazione, null se esclusa.</summary>
public sealed record RipetizioneArchiviata(Ripetizione Misure, bool Esclusa, double? Perdita);

/// <summary>Riferimento: "serie" oppure "profilo" (con l'id del profilo dal piano 4).</summary>
public sealed record SerieDaSalvare(long SessioneId, long EsercizioId, double CaricoKg, StatoSerie Stato,
    string Riferimento, double SogliaUsata, MetricaPrincipale Metrica, IReadOnlyList<Campione> Campioni,
    IReadOnlyList<RipetizioneArchiviata> Ripetizioni);

public sealed record SerieSalvata(long Id, long SessioneId, long EsercizioId, double CaricoKg, int Ordine,
    StatoSerie Stato, string Riferimento, double SogliaUsata, MetricaPrincipale Metrica,
    IReadOnlyList<Campione> Campioni, IReadOnlyList<RipetizioneArchiviata> Ripetizioni);
```

`src/ErgoSpeed.Data/Migrazioni.cs`:

```csharp
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.Data;

/// <summary>Schema del database, un passo per versione (PRAGMA user_version). I passi già applicati non cambiano mai.</summary>
internal static class Migrazioni
{
    private static readonly string[] Passi =
    [
        """
        CREATE TABLE Atleta (
            Id INTEGER PRIMARY KEY, Nome TEXT NOT NULL, Cognome TEXT NOT NULL DEFAULT '',
            Squadra TEXT, DataNascita TEXT, Note TEXT);
        CREATE TABLE MassaCorporea (
            Id INTEGER PRIMARY KEY, AtletaId INTEGER NOT NULL REFERENCES Atleta(Id) ON DELETE CASCADE,
            Data TEXT NOT NULL, Kg REAL NOT NULL);
        CREATE TABLE Esercizio (
            Id INTEGER PRIMARY KEY, Nome TEXT NOT NULL UNIQUE, ConcentricaVersoAlto INTEGER NOT NULL,
            IniziaConEccentrica INTEGER NOT NULL, QuotaMassaCorporea REAL NOT NULL, MvtMs REAL NOT NULL,
            AmpiezzaMinimaMm REAL NOT NULL, SogliaPerdita REAL);
        CREATE TABLE SogliaAtletaEsercizio (
            AtletaId INTEGER NOT NULL REFERENCES Atleta(Id) ON DELETE CASCADE,
            EsercizioId INTEGER NOT NULL REFERENCES Esercizio(Id) ON DELETE CASCADE,
            Soglia REAL NOT NULL, PRIMARY KEY (AtletaId, EsercizioId));
        CREATE TABLE Sessione (
            Id INTEGER PRIMARY KEY, AtletaId INTEGER NOT NULL REFERENCES Atleta(Id) ON DELETE CASCADE,
            DataOra TEXT NOT NULL, MassaCorporeaKg REAL NOT NULL, Tipo INTEGER NOT NULL,
            ZonaMinPercento REAL, ZonaMaxPercento REAL, Note TEXT);
        CREATE TABLE Serie (
            Id INTEGER PRIMARY KEY, SessioneId INTEGER NOT NULL REFERENCES Sessione(Id) ON DELETE CASCADE,
            EsercizioId INTEGER NOT NULL REFERENCES Esercizio(Id), CaricoKg REAL NOT NULL, Ordine INTEGER NOT NULL,
            Stato INTEGER NOT NULL, Riferimento TEXT NOT NULL, SogliaUsata REAL NOT NULL, Metrica INTEGER NOT NULL,
            UNIQUE (SessioneId, Ordine));
        CREATE TABLE CampioniSerie (
            SerieId INTEGER PRIMARY KEY REFERENCES Serie(Id) ON DELETE CASCADE,
            Dati BLOB NOT NULL, VersioneFormato INTEGER NOT NULL);
        CREATE TABLE Ripetizione (
            Id INTEGER PRIMARY KEY, SerieId INTEGER NOT NULL REFERENCES Serie(Id) ON DELETE CASCADE,
            Numero INTEGER NOT NULL, Esclusa INTEGER NOT NULL, Perdita REAL,
            ConInizioS REAL, ConAmpiezzaMm REAL, ConDurataS REAL, ConVelocitaMediaMs REAL, ConVelocitaPiccoMs REAL,
            ConTempoAlPiccoS REAL, ConPosizionePiccoMm REAL,
            EccInizioS REAL, EccAmpiezzaMm REAL, EccDurataS REAL, EccVelocitaMediaMs REAL, EccVelocitaPiccoMs REAL,
            EccTempoAlPiccoS REAL, EccPosizionePiccoMm REAL,
            PropDurataS REAL, PropPercentuale REAL, MpvMs REAL, ForzaMediaN REAL, PotenzaMediaW REAL, PotenzaPiccoW REAL,
            UNIQUE (SerieId, Numero));
        CREATE TABLE Impostazioni (Chiave TEXT PRIMARY KEY, Valore TEXT NOT NULL);
        INSERT INTO Esercizio (Nome, ConcentricaVersoAlto, IniziaConEccentrica, QuotaMassaCorporea, MvtMs, AmpiezzaMinimaMm)
        VALUES ('Squat', 1, 1, 1.0, 0.30, 100),
               ('Panca piana', 1, 1, 0.0, 0.17, 100),
               ('Stacco da terra', 1, 0, 1.0, 0.15, 100),
               ('Salto (CMJ)', 1, 1, 1.0, 0.30, 100),
               ('Trazioni alla sbarra', 1, 0, 1.0, 0.20, 100);
        """,
    ];

    public static int VersioneCorrente => Passi.Length;

    public static void Applica(SqliteConnection connessione)
    {
        for (long v = Versione(connessione); v < Passi.Length; v++)
        {
            using var transazione = connessione.BeginTransaction();
            using var comando = connessione.CreateCommand();
            comando.Transaction = transazione;
            comando.CommandText = Passi[v] + $"\nPRAGMA user_version = {v + 1};";
            comando.ExecuteNonQuery();
            transazione.Commit();
        }
    }

    public static long Versione(SqliteConnection connessione)
    {
        using var comando = connessione.CreateCommand();
        comando.CommandText = "PRAGMA user_version";
        return (long)comando.ExecuteScalar()!;
    }
}
```

Le misure delle ripetizioni sono colonne che accettano NULL: un valore non finito (NaN) si salva come NULL e si rilegge come NaN. In questo modo una misura strana non fa fallire il salvataggio della serie.

`src/ErgoSpeed.Data/Archivio.cs`:

```csharp
using System.Globalization;
using ErgoSpeed.Analysis.Ripetizioni;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.Data;

/// <summary>
/// Archivio SQLite (specifica §12). Ogni operazione apre e chiude la propria connessione; le scritture di più tabelle
/// sono in un'unica transazione. Gli errori di validazione sono ArgumentException con messaggio per l'utente.
/// </summary>
public sealed partial class Archivio
{
    private const string FormatoData = "yyyy-MM-dd";
    private const string FormatoDataOra = "yyyy-MM-ddTHH:mm:ss";
    private const string ChiaveMetrica = "MetricaPrincipale";
    private const string ChiaveSoglia = "SogliaPerdita";
    private const string ChiaveSegnale = "SegnaleAcustico";
    private const string ChiaveSimulatore = "SimulatoreFile";

    private readonly string _stringaConnessione;

    public Archivio(string percorsoDb)
    {
        PercorsoDb = Path.GetFullPath(percorsoDb);
        _stringaConnessione = new SqliteConnectionStringBuilder
        {
            DataSource = PercorsoDb,
            ForeignKeys = true,
            Pooling = false,
        }.ToString();
    }

    public string PercorsoDb { get; }

    public static string CartellaPredefinita => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ErgoSpeedNext");

    public static Archivio Predefinito() => new(Path.Combine(CartellaPredefinita, "ergospeed.db"));

    /// <summary>Crea il database se non esiste e applica le migrazioni mancanti.</summary>
    public void Inizializza()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PercorsoDb)!);
        using var c = Apri();
        Migrazioni.Applica(c);
    }

    /// <summary>Copia coerente del database in un nuovo file (che non deve esistere).</summary>
    public void CopiaIn(string file)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, "VACUUM INTO $file", ("$file", file));
        cmd.ExecuteNonQuery();
    }

    // ---- atleti e massa corporea

    public long CreaAtleta(string nome, string cognome, string? squadra = null, DateOnly? dataNascita = null,
        string? note = null)
    {
        if (string.IsNullOrWhiteSpace(nome)) throw new ArgumentException("Il nome dell'atleta è obbligatorio.");
        using var c = Apri();
        using var cmd = Comando(c, null,
            "INSERT INTO Atleta (Nome, Cognome, Squadra, DataNascita, Note) VALUES ($n, $c, $s, $d, $note) RETURNING Id",
            ("$n", nome.Trim()), ("$c", (cognome ?? "").Trim()), ("$s", Vuoto(squadra)),
            ("$d", dataNascita?.ToString(FormatoData, CultureInfo.InvariantCulture)), ("$note", Vuoto(note)));
        return (long)cmd.ExecuteScalar()!;
    }

    public IReadOnlyList<Atleta> Atleti()
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "SELECT Id, Nome, Cognome, Squadra, DataNascita, Note FROM Atleta " +
            "ORDER BY Cognome COLLATE NOCASE, Nome COLLATE NOCASE, Id");
        using var r = cmd.ExecuteReader();
        var elenco = new List<Atleta>();
        while (r.Read())
        {
            elenco.Add(new Atleta(r.GetInt64(0), r.GetString(1), r.GetString(2), Testo(r, 3),
                Testo(r, 4) is { } d ? DateOnly.ParseExact(d, FormatoData, CultureInfo.InvariantCulture) : null,
                Testo(r, 5)));
        }
        return elenco;
    }

    public static void ValidaMassa(double kg)
    {
        if (!double.IsFinite(kg) || kg < 1 || kg > 400)
            throw new ArgumentException("Massa corporea non valida: inserire un valore tra 1 e 400 kg.");
    }

    public void RegistraMassaCorporea(long atletaId, DateTime data, double kg)
    {
        ValidaMassa(kg);
        using var c = Apri();
        InserisciMassa(c, null, atletaId, data, kg);
    }

    public double? UltimaMassaCorporea(long atletaId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "SELECT Kg FROM MassaCorporea WHERE AtletaId = $a ORDER BY Data DESC, Id DESC LIMIT 1", ("$a", atletaId));
        return cmd.ExecuteScalar() is double kg ? kg : null;
    }

    // ---- esercizi e soglie

    public IReadOnlyList<Esercizio> Esercizi()
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "SELECT Id, Nome, ConcentricaVersoAlto, IniziaConEccentrica, QuotaMassaCorporea, MvtMs, AmpiezzaMinimaMm, " +
            "SogliaPerdita FROM Esercizio ORDER BY Id");
        using var r = cmd.ExecuteReader();
        var elenco = new List<Esercizio>();
        while (r.Read())
        {
            elenco.Add(new Esercizio(r.GetInt64(0), r.GetString(1), r.GetInt64(2) != 0, r.GetInt64(3) != 0,
                r.GetDouble(4), r.GetDouble(5), r.GetDouble(6), r.IsDBNull(7) ? null : r.GetDouble(7)));
        }
        return elenco;
    }

    public void AggiornaEsercizio(Esercizio e)
    {
        if (string.IsNullOrWhiteSpace(e.Nome)) throw new ArgumentException("Il nome dell'esercizio è obbligatorio.");
        if (!(e.MvtMs > 0 && e.MvtMs < 2)) throw new ArgumentException("MVT non valida: inserire un valore tra 0 e 2 m/s.");
        if (!(e.QuotaMassaCorporea >= 0 && e.QuotaMassaCorporea <= 1))
            throw new ArgumentException("Quota di massa corporea non valida: inserire un valore tra 0% e 100%.");
        if (!(e.AmpiezzaMinimaMm > 0)) throw new ArgumentException("L'ampiezza minima deve essere maggiore di zero.");
        if (e.SogliaPerdita is { } s) ValidaSoglia(s);
        using var c = Apri();
        using var cmd = Comando(c, null,
            "UPDATE Esercizio SET Nome = $n, ConcentricaVersoAlto = $cv, IniziaConEccentrica = $ie, " +
            "QuotaMassaCorporea = $q, MvtMs = $mvt, AmpiezzaMinimaMm = $amp, SogliaPerdita = $s WHERE Id = $id",
            ("$n", e.Nome.Trim()), ("$cv", e.ConcentricaVersoAlto), ("$ie", e.IniziaConEccentrica),
            ("$q", e.QuotaMassaCorporea), ("$mvt", e.MvtMs), ("$amp", e.AmpiezzaMinimaMm), ("$s", e.SogliaPerdita),
            ("$id", e.Id));
        cmd.ExecuteNonQuery();
    }

    /// <summary>Soglia di perdita per la coppia atleta-esercizio; null la toglie.</summary>
    public void ImpostaSogliaAtletaEsercizio(long atletaId, long esercizioId, double? soglia)
    {
        using var c = Apri();
        if (soglia is not { } s)
        {
            using var elimina = Comando(c, null,
                "DELETE FROM SogliaAtletaEsercizio WHERE AtletaId = $a AND EsercizioId = $e",
                ("$a", atletaId), ("$e", esercizioId));
            elimina.ExecuteNonQuery();
            return;
        }
        ValidaSoglia(s);
        using var cmd = Comando(c, null,
            "INSERT INTO SogliaAtletaEsercizio (AtletaId, EsercizioId, Soglia) VALUES ($a, $e, $s) " +
            "ON CONFLICT (AtletaId, EsercizioId) DO UPDATE SET Soglia = excluded.Soglia",
            ("$a", atletaId), ("$e", esercizioId), ("$s", s));
        cmd.ExecuteNonQuery();
    }

    /// <summary>Soglia da usare (§9): atleta-esercizio, altrimenti esercizio, altrimenti quella globale.</summary>
    public double SogliaPerdita(long atletaId, Esercizio esercizio, double sogliaGlobale)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "SELECT Soglia FROM SogliaAtletaEsercizio WHERE AtletaId = $a AND EsercizioId = $e",
            ("$a", atletaId), ("$e", esercizio.Id));
        return cmd.ExecuteScalar() is double s ? s : esercizio.SogliaPerdita ?? sogliaGlobale;
    }

    // ---- impostazioni

    public string? LeggiImpostazione(string chiave)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, "SELECT Valore FROM Impostazioni WHERE Chiave = $k", ("$k", chiave));
        return cmd.ExecuteScalar() as string;
    }

    public void ScriviImpostazione(string chiave, string valore)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "INSERT INTO Impostazioni (Chiave, Valore) VALUES ($k, $v) ON CONFLICT (Chiave) DO UPDATE SET Valore = excluded.Valore",
            ("$k", chiave), ("$v", valore));
        cmd.ExecuteNonQuery();
    }

    public void CancellaImpostazione(string chiave)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, "DELETE FROM Impostazioni WHERE Chiave = $k", ("$k", chiave));
        cmd.ExecuteNonQuery();
    }

    /// <summary>Preferenze salvate; un valore mancante o non valido vale come il predefinito.</summary>
    public Preferenze LeggiPreferenze()
    {
        var p = new Preferenze();
        if (Enum.TryParse<MetricaPrincipale>(LeggiImpostazione(ChiaveMetrica), out var m) && Enum.IsDefined(m)
            && !int.TryParse(LeggiImpostazione(ChiaveMetrica), out _))
            p = p with { Metrica = m };
        if (double.TryParse(LeggiImpostazione(ChiaveSoglia), NumberStyles.Float, CultureInfo.InvariantCulture, out var s)
            && s > 0 && s < 1)
            p = p with { SogliaPerdita = s };
        if (bool.TryParse(LeggiImpostazione(ChiaveSegnale), out var b)) p = p with { SegnaleAcustico = b };
        if (LeggiImpostazione(ChiaveSimulatore) is { Length: > 0 } file) p = p with { SimulatoreFile = file };
        return p;
    }

    public void SalvaPreferenze(Preferenze p)
    {
        ValidaSoglia(p.SogliaPerdita);
        ScriviImpostazione(ChiaveMetrica, p.Metrica.ToString());
        ScriviImpostazione(ChiaveSoglia, p.SogliaPerdita.ToString("R", CultureInfo.InvariantCulture));
        ScriviImpostazione(ChiaveSegnale, p.SegnaleAcustico.ToString());
        if (string.IsNullOrWhiteSpace(p.SimulatoreFile)) CancellaImpostazione(ChiaveSimulatore);
        else ScriviImpostazione(ChiaveSimulatore, p.SimulatoreFile.Trim());
    }

    private static void ValidaSoglia(double soglia)
    {
        if (!(soglia >= 0.01 && soglia <= 0.99))
            throw new ArgumentException("Soglia di perdita non valida: inserire un valore tra 1% e 99%.");
    }

    // ---- supporto

    internal SqliteConnection Apri()
    {
        var c = new SqliteConnection(_stringaConnessione);
        c.Open();
        return c;
    }

    internal static SqliteCommand Comando(SqliteConnection c, SqliteTransaction? t, string sql,
        params (string Nome, object? Valore)[] parametri)
    {
        var cmd = c.CreateCommand();
        cmd.Transaction = t;
        cmd.CommandText = sql;
        foreach (var (nome, valore) in parametri) cmd.Parameters.AddWithValue(nome, valore ?? DBNull.Value);
        return cmd;
    }

    internal static void InserisciMassa(SqliteConnection c, SqliteTransaction? t, long atletaId, DateTime data, double kg)
    {
        using var cmd = Comando(c, t, "INSERT INTO MassaCorporea (AtletaId, Data, Kg) VALUES ($a, $d, $kg)",
            ("$a", atletaId), ("$d", data.ToString(FormatoDataOra, CultureInfo.InvariantCulture)), ("$kg", kg));
        cmd.ExecuteNonQuery();
    }

    private static string? Vuoto(string? testo) => string.IsNullOrWhiteSpace(testo) ? null : testo.Trim();

    private static string? Testo(SqliteDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);
}
```

`src/ErgoSpeed.Data/Backup.cs`:

```csharp
using System.Globalization;

namespace ErgoSpeed.Data;

/// <summary>Backup giornaliero (specifica §12): copia in &lt;cartella del db&gt;\backup, si tengono le ultime 10.</summary>
public static class Backup
{
    public const int DaConservare = 10;
    private const string Prefisso = "ergospeed_";
    private const string FormatoNome = "yyyyMMdd_HHmmss";

    /// <summary>Crea una copia se l'ultima ha più di un giorno. Restituisce il file creato, oppure null.</summary>
    public static string? SeNecessario(Archivio archivio, DateTime adesso)
    {
        if (!File.Exists(archivio.PercorsoDb)) return null;
        string cartella = Path.Combine(Path.GetDirectoryName(archivio.PercorsoDb)!, "backup");
        Directory.CreateDirectory(cartella);

        var esistenti = Directory.GetFiles(cartella, Prefisso + "*.db").Order(StringComparer.Ordinal).ToList();
        if (esistenti.Count > 0 && DataDa(esistenti[^1]) is { } ultima && adesso - ultima < TimeSpan.FromDays(1))
            return null;

        string file = Path.Combine(cartella,
            Prefisso + adesso.ToString(FormatoNome, CultureInfo.InvariantCulture) + ".db");
        archivio.CopiaIn(file);
        esistenti.Add(file);
        foreach (var vecchio in esistenti.Order(StringComparer.Ordinal).SkipLast(DaConservare)) File.Delete(vecchio);
        return file;
    }

    private static DateTime? DataDa(string percorso)
    {
        string nome = Path.GetFileNameWithoutExtension(percorso);
        return DateTime.TryParseExact(nome[Prefisso.Length..], FormatoNome, CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var data) ? data : null;
    }
}
```

- [ ] **Passo 5: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~ArchivioTest|FullyQualifiedName~BackupTest"`
Atteso: 21 test superati. Poi `dotnet build` senza avvisi.

- [ ] **Passo 6: commit**

```powershell
git add -A
git commit -m "ErgoSpeed.Data: database SQLite, atleti, esercizi, soglie, preferenze e backup" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 4: `ErgoSpeed.Data`: sessioni, serie e campioni compressi

**File:**
- Creare: `src/ErgoSpeed.Data/CodificaCampioni.cs`, `src/ErgoSpeed.Data/Archivio.Serie.cs`
- Test: `tests/ErgoSpeed.Tests/ArchivioSerieTest.cs`

**Interfacce:**
- Usa:
  - dal Task 3: `Archivio` (`Apri`, `Comando`, `InserisciMassa`, `ValidaMassa`), `SerieDaSalvare`, `SerieSalvata`, `RipetizioneArchiviata`, `StatoSerie`, `TipoSessione`;
  - dal piano 1: `Ripetizione`, `MisureFase`, `MisurePropulsive`, `VersoFase`, `AnalisiSerie`, `ParametriRilevamento`; per i test `Traiettoria`.
- Produce:
  - `CodificaCampioni.Versione = 1`, `Comprimi(IReadOnlyList<Campione>) : byte[]`, `Decomprimi(byte[], int versione) : IReadOnlyList<Campione>`;
  - in `Archivio`:
    - `CreaSessione(long atletaId, DateTime dataOra, double massaCorporeaKg, TipoSessione tipo = Allenamento, string? note = null) : long`, che registra anche la massa corporea, nella stessa transazione;
    - `SalvaSerie(SerieDaSalvare) : long`, in una sola transazione; l'ordine nella sessione si calcola da solo (1, 2, …);
    - `LeggiSerie(long id) : SerieSalvata`;
    - `NumeroSerie(long sessioneId) : int`.

- [ ] **Passo 1: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/ArchivioSerieTest.cs`:

```csharp
using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Tests.Supporto;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.Tests;

public sealed class ArchivioSerieTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();

    private Archivio Archivio => _db.Archivio;

    public void Dispose() => _db.Dispose();

    private (long Sessione, long Esercizio) Sessione()
    {
        long atleta = Archivio.CreaAtleta("Mario", "Rossi");
        return (Archivio.CreaSessione(atleta, new DateTime(2026, 12, 7, 18, 0, 0), 80), _db.Esercizio("Squat").Id);
    }

    private static (List<Campione> Campioni, IReadOnlyList<Ripetizione> Ripetizioni) SerieDiProva()
    {
        var campioni = Traiettoria.Squat(3).Campioni();
        return (campioni, AnalisiSerie.Analizza(campioni, new ParametriRilevamento(), massaSistemaKg: 180));
    }

    [Fact]
    public void Campioni_CompressiERilettiUguali()
    {
        var campioni = Traiettoria.Squat(2).Campioni();

        var dati = CodificaCampioni.Comprimi(campioni);

        Assert.Equal(campioni, CodificaCampioni.Decomprimi(dati, CodificaCampioni.Versione));
        Assert.True(dati.Length < campioni.Count * 16);
    }

    [Fact]
    public void VersioneSconosciuta_Errore()
    {
        Assert.Throws<NotSupportedException>(() => CodificaCampioni.Decomprimi([1, 2, 3], 99));
    }

    [Fact]
    public void CreaSessione_RegistraAncheLaMassa()
    {
        long atleta = Archivio.CreaAtleta("Mario", "Rossi");

        Archivio.CreaSessione(atleta, DateTime.Now, 82.5);

        Assert.Equal(82.5, Archivio.UltimaMassaCorporea(atleta));
    }

    [Fact]
    public void SalvaSerie_RilettaUgualeConOrdineProgressivo()
    {
        var (sessione, esercizio) = Sessione();
        var (campioni, ripetizioni) = SerieDiProva();
        var archiviate = ripetizioni.Select((r, i) => new RipetizioneArchiviata(r, i == 1, i == 1 ? null : 0.02 * i)).ToList();
        var daSalvare = new SerieDaSalvare(sessione, esercizio, 100, StatoSerie.Completa, "serie", 0.10,
            MetricaPrincipale.Mpv, campioni, archiviate);

        long primo = Archivio.SalvaSerie(daSalvare);
        long secondo = Archivio.SalvaSerie(daSalvare with { Stato = StatoSerie.Interrotta });

        var letta = Archivio.LeggiSerie(primo);
        Assert.Equal((sessione, esercizio, 100.0, 1, StatoSerie.Completa, "serie", 0.10, MetricaPrincipale.Mpv),
            (letta.SessioneId, letta.EsercizioId, letta.CaricoKg, letta.Ordine, letta.Stato, letta.Riferimento,
             letta.SogliaUsata, letta.Metrica));
        Assert.Equal(campioni, letta.Campioni);
        Assert.Equal(archiviate, letta.Ripetizioni);
        Assert.Equal(2, Archivio.LeggiSerie(secondo).Ordine);
        Assert.Equal(StatoSerie.Interrotta, Archivio.LeggiSerie(secondo).Stato);
        Assert.Equal(2, Archivio.NumeroSerie(sessione));
    }

    [Fact]
    public void MisuraNonFinita_SalvataERilettaComeNaN()
    {
        var (sessione, esercizio) = Sessione();
        var (campioni, ripetizioni) = SerieDiProva();
        var strana = ripetizioni[0] with { Propulsiva = ripetizioni[0].Propulsiva with { MpvMs = double.NaN } };

        long id = Archivio.SalvaSerie(new SerieDaSalvare(sessione, esercizio, 100, StatoSerie.Completa, "serie", 0.10,
            MetricaPrincipale.Mpv, campioni, [new RipetizioneArchiviata(strana, false, null)]));

        Assert.True(double.IsNaN(Archivio.LeggiSerie(id).Ripetizioni[0].Misure.Propulsiva.MpvMs));
    }

    [Fact]
    public void ErroreAMetaSalvataggio_NienteSalvato()
    {
        var (sessione, esercizio) = Sessione();
        var (campioni, ripetizioni) = SerieDiProva();
        // due ripetizioni con lo stesso numero: la seconda viola il vincolo UNIQUE dopo che Serie e campioni sono già scritti
        var doppie = new[] { ripetizioni[0], ripetizioni[0] }.Select(r => new RipetizioneArchiviata(r, false, 0)).ToList();

        Assert.ThrowsAny<SqliteException>(() => Archivio.SalvaSerie(new SerieDaSalvare(sessione, esercizio, 100,
            StatoSerie.Completa, "serie", 0.10, MetricaPrincipale.Mpv, campioni, doppie)));

        Assert.Equal(0, Archivio.NumeroSerie(sessione));
        using var c = new SqliteConnection($"Data Source={Archivio.PercorsoDb};Pooling=False");
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT (SELECT COUNT(*) FROM CampioniSerie) + (SELECT COUNT(*) FROM Ripetizione)";
        Assert.Equal(0L, cmd.ExecuteScalar());
    }

    [Fact]
    public void SerieInesistente_Errore()
    {
        Assert.Throws<KeyNotFoundException>(() => Archivio.LeggiSerie(12345));
    }
}
```

- [ ] **Passo 2: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~ArchivioSerieTest"`
Atteso: la compilazione fallisce, perché `CodificaCampioni`, `CreaSessione` e `SalvaSerie` non esistono.

- [ ] **Passo 3: scrivere l'implementazione**

`src/ErgoSpeed.Data/CodificaCampioni.cs`:

```csharp
using System.IO.Compression;
using ErgoSpeed.Analysis;

namespace ErgoSpeed.Data;

/// <summary>
/// Campioni grezzi di una serie nel database. Versione 1: numero di campioni (int32), poi le coppie
/// (tempo s, posizione mm) come double, il tutto compresso con Deflate.
/// </summary>
public static class CodificaCampioni
{
    public const int Versione = 1;

    public static byte[] Comprimi(IReadOnlyList<Campione> campioni)
    {
        using var uscita = new MemoryStream();
        using (var deflate = new DeflateStream(uscita, CompressionLevel.Optimal, leaveOpen: true))
        using (var scrittore = new BinaryWriter(deflate))
        {
            scrittore.Write(campioni.Count);
            foreach (var c in campioni)
            {
                scrittore.Write(c.TempoS);
                scrittore.Write(c.PosizioneMm);
            }
        }
        return uscita.ToArray();
    }

    public static IReadOnlyList<Campione> Decomprimi(byte[] dati, int versione)
    {
        if (versione != Versione) throw new NotSupportedException($"Formato dei campioni non supportato (versione {versione}).");
        using var lettore = new BinaryReader(new DeflateStream(new MemoryStream(dati), CompressionMode.Decompress));
        int quanti = lettore.ReadInt32();
        var campioni = new Campione[quanti];
        for (int i = 0; i < quanti; i++) campioni[i] = new Campione(lettore.ReadDouble(), lettore.ReadDouble());
        return campioni;
    }
}
```

`src/ErgoSpeed.Data/Archivio.Serie.cs`:

```csharp
using System.Globalization;
using ErgoSpeed.Analysis.Ripetizioni;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.Data;

public sealed partial class Archivio
{
    private const string ColonneRipetizione =
        "Numero, Esclusa, Perdita, " +
        "ConInizioS, ConAmpiezzaMm, ConDurataS, ConVelocitaMediaMs, ConVelocitaPiccoMs, ConTempoAlPiccoS, ConPosizionePiccoMm, " +
        "EccInizioS, EccAmpiezzaMm, EccDurataS, EccVelocitaMediaMs, EccVelocitaPiccoMs, EccTempoAlPiccoS, EccPosizionePiccoMm, " +
        "PropDurataS, PropPercentuale, MpvMs, ForzaMediaN, PotenzaMediaW, PotenzaPiccoW";

    /// <summary>Nuova sessione; la massa corporea viene registrata anche nello storico dell'atleta (§11).</summary>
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
        long id = (long)cmd.ExecuteScalar()!;
        InserisciMassa(c, t, atletaId, dataOra, massaCorporeaKg);
        t.Commit();
        return id;
    }

    /// <summary>Salva serie, campioni e ripetizioni in un'unica transazione (§12): o tutto o niente.</summary>
    public long SalvaSerie(SerieDaSalvare s)
    {
        using var c = Apri();
        using var t = c.BeginTransaction();

        using var ordine = Comando(c, t, "SELECT COALESCE(MAX(Ordine), 0) + 1 FROM Serie WHERE SessioneId = $s",
            ("$s", s.SessioneId));
        long prossimo = (long)ordine.ExecuteScalar()!;

        using var serie = Comando(c, t,
            "INSERT INTO Serie (SessioneId, EsercizioId, CaricoKg, Ordine, Stato, Riferimento, SogliaUsata, Metrica) " +
            "VALUES ($s, $e, $c, $o, $st, $r, $so, $m) RETURNING Id",
            ("$s", s.SessioneId), ("$e", s.EsercizioId), ("$c", s.CaricoKg), ("$o", prossimo), ("$st", (int)s.Stato),
            ("$r", s.Riferimento), ("$so", s.SogliaUsata), ("$m", (int)s.Metrica));
        long id = (long)serie.ExecuteScalar()!;

        using var campioni = Comando(c, t,
            "INSERT INTO CampioniSerie (SerieId, Dati, VersioneFormato) VALUES ($id, $d, $v)",
            ("$id", id), ("$d", CodificaCampioni.Comprimi(s.Campioni)), ("$v", CodificaCampioni.Versione));
        campioni.ExecuteNonQuery();

        string segnaposti = string.Join(", ", Enumerable.Range(0, 23).Select(i => "$p" + i));
        foreach (var r in s.Ripetizioni)
        {
            var m = r.Misure;
            var ecc = m.Eccentrica;
            object?[] valori =
            [
                m.Numero, r.Esclusa, r.Perdita,
                m.Concentrica.InizioS, m.Concentrica.AmpiezzaMm, m.Concentrica.DurataS, m.Concentrica.VelocitaMediaMs,
                m.Concentrica.VelocitaPiccoMs, m.Concentrica.TempoAlPiccoS, m.Concentrica.PosizionePiccoMm,
                ecc?.InizioS, ecc?.AmpiezzaMm, ecc?.DurataS, ecc?.VelocitaMediaMs, ecc?.VelocitaPiccoMs,
                ecc?.TempoAlPiccoS, ecc?.PosizionePiccoMm,
                m.Propulsiva.DurataPropulsivaS, m.Propulsiva.PercentualePropulsiva, m.Propulsiva.MpvMs,
                m.Propulsiva.ForzaMediaN, m.Propulsiva.PotenzaMediaW, m.Propulsiva.PotenzaPiccoW,
            ];
            using var rip = Comando(c, t,
                $"INSERT INTO Ripetizione (SerieId, {ColonneRipetizione}) VALUES ($id, {segnaposti})",
                [("$id", id), .. valori.Select((v, i) => ("$p" + i, Finito(v)))]);
            rip.ExecuteNonQuery();
        }

        t.Commit();
        return id;
    }

    public SerieSalvata LeggiSerie(long id)
    {
        using var c = Apri();
        using var cmd = Comando(c, null,
            "SELECT s.SessioneId, s.EsercizioId, s.CaricoKg, s.Ordine, s.Stato, s.Riferimento, s.SogliaUsata, s.Metrica, " +
            "k.Dati, k.VersioneFormato FROM Serie s JOIN CampioniSerie k ON k.SerieId = s.Id WHERE s.Id = $id",
            ("$id", id));
        using var r = cmd.ExecuteReader();
        if (!r.Read()) throw new KeyNotFoundException($"Serie {id} non trovata.");
        var campioni = CodificaCampioni.Decomprimi((byte[])r.GetValue(8), r.GetInt32(9));
        return new SerieSalvata(id, r.GetInt64(0), r.GetInt64(1), r.GetDouble(2), r.GetInt32(3), (StatoSerie)r.GetInt32(4),
            r.GetString(5), r.GetDouble(6), (MetricaPrincipale)r.GetInt32(7), campioni, LeggiRipetizioni(c, id));
    }

    public int NumeroSerie(long sessioneId)
    {
        using var c = Apri();
        using var cmd = Comando(c, null, "SELECT COUNT(*) FROM Serie WHERE SessioneId = $s", ("$s", sessioneId));
        return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static List<RipetizioneArchiviata> LeggiRipetizioni(SqliteConnection c, long serieId)
    {
        using var cmd = Comando(c, null, $"SELECT {ColonneRipetizione} FROM Ripetizione WHERE SerieId = $id ORDER BY Numero",
            ("$id", serieId));
        using var r = cmd.ExecuteReader();
        var elenco = new List<RipetizioneArchiviata>();
        while (r.Read())
        {
            var concentrica = new MisureFase(VersoFase.Concentrica, D(r, 3), D(r, 4), D(r, 5), D(r, 6), D(r, 7), D(r, 8), D(r, 9));
            MisureFase? eccentrica = r.IsDBNull(10) ? null
                : new MisureFase(VersoFase.Eccentrica, D(r, 10), D(r, 11), D(r, 12), D(r, 13), D(r, 14), D(r, 15), D(r, 16));
            var propulsiva = new MisurePropulsive(D(r, 17), D(r, 18), D(r, 19), D(r, 20), D(r, 21), D(r, 22));
            elenco.Add(new RipetizioneArchiviata(new Ripetizione(r.GetInt32(0), concentrica, propulsiva, eccentrica),
                r.GetInt64(1) != 0, r.IsDBNull(2) ? null : r.GetDouble(2)));
        }
        return elenco;
    }

    /// <summary>I valori non finiti diventano NULL e si rileggono come NaN.</summary>
    private static object? Finito(object? valore) => valore is double d && !double.IsFinite(d) ? null : valore;

    private static double D(SqliteDataReader r, int i) => r.IsDBNull(i) ? double.NaN : r.GetDouble(i);
}
```

- [ ] **Passo 4: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~ArchivioSerieTest"`, poi `dotnet test`.
Atteso: 7 test superati, suite completa verde, compilazione senza avvisi.

- [ ] **Passo 5: commit**

```powershell
git add -A
git commit -m "ErgoSpeed.Data: sessioni e serie salvate in un'unica transazione con campioni compressi" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 5: `ErgoSpeed.Live`: `SerieDalVivo`

**File:**
- Creare il progetto: `src/ErgoSpeed.Live/ErgoSpeed.Live.csproj`
- Creare: `src/ErgoSpeed.Live/SerieDalVivo.cs`
- Creare: `tests/ErgoSpeed.Tests/Supporto/SensoreFinto.cs`
- Test: `tests/ErgoSpeed.Tests/SerieDalVivoTest.cs`

**Interfacce:**
- Usa:
  - `ISensore`, `StatoSensore` (Device);
  - `AnalisiSerie`, `ParametriRilevamento`, `Ripetizione`, `MetricaPrincipale` (Analysis);
  - `PerditaVelocita.Valuta`, `ImpostazioniPerdita`, `EsitoPerdita`, `ColoreZona`, `TipoRiferimento`, `ProfiloCaricoVelocita` (Analysis);
  - `VelocitaDalVivo`, `PuntoTraccia` (Task 1); `StatoSerie` (Data).
- Produce (namespace `ErgoSpeed.Live`):
  - record `ImpostazioniSerie(ParametriRilevamento Parametri, double CaricoKg, double MassaSistemaKg, MetricaPrincipale Metrica, ImpostazioniPerdita Perdita, ProfiloCaricoVelocita? Profilo = null, (double MinMs, double MaxMs)? ZonaObiettivo = null)`;
  - record `RipetizioneDalVivo(Ripetizione Misure, bool Esclusa, EsitoPerdita? Perdita)`, con la proprietà `Numero`;
  - record `EsitoSerie(StatoSerie Stato, IReadOnlyList<Campione> Campioni, IReadOnlyList<RipetizioneDalVivo> Ripetizioni)`;
  - classe `SerieDalVivo(ISensore, ImpostazioniSerie, Func<double>? orologio = null)`:
    - proprietà `Impostazioni`, `InCorso`, `Ripetizioni`;
    - metodi `AvviaAsync()`, `Aggiorna()`, `FermaAsync() : Task<EsitoSerie>`, `Escludi(int numero, bool esclusa)`, `AnnullaUltima() : bool`, `Traccia(double ultimiSecondi)`;
    - eventi `RipetizioniAggiornate`, `NuovaRipetizione`, `Interrotta`;
  - per i test (namespace `ErgoSpeed.Tests.Supporto`): `SensoreFinto : ISensore`, con `Emetti(lotto)`, `EmettiFinoA(campioni, tempo)`, `Scollega()`, `ErroreAvvio`, `Avviato`, `Fermato`, `Iscritti`.
- **Comportamento:**
  - **`Aggiorna`:** analizza in modalità dal vivo tutti i campioni con `tempoCorrente = max(orologio, ultimo campione)`. Solleva gli eventi solo se il numero di ripetizioni cambia. L'interfaccia lo chiama ogni 50 ms.
  - **Perdita di velocità:** si calcola sulle sole ripetizioni non escluse, in ordine. Una ripetizione esclusa ha `Perdita = null`.
  - **`FermaAsync`:** ferma il sensore, rifà l'analisi completa (non dal vivo) e restituisce `EsitoSerie(Completa)`.
  - **Scollegamento:** se il sensore passa a `NonCollegato` durante la serie, la serie si chiude con `EsitoSerie(Interrotta)` e solleva `Interrotta`, dal thread del sensore.
  - **Orologio:** l'orologio predefinito è un cronometro avviato dopo `ISensore.AvviaAsync`.

- [ ] **Passo 1: creare il progetto**

```powershell
dotnet new classlib -n ErgoSpeed.Live -o src/ErgoSpeed.Live
Remove-Item src/ErgoSpeed.Live/Class1.cs
dotnet add src/ErgoSpeed.Live reference src/ErgoSpeed.Analysis src/ErgoSpeed.Device src/ErgoSpeed.Data
dotnet sln ErgoSpeed.slnx add src/ErgoSpeed.Live/ErgoSpeed.Live.csproj --solution-folder src
dotnet add tests/ErgoSpeed.Tests reference src/ErgoSpeed.Live
```

- [ ] **Passo 2: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/Supporto/SensoreFinto.cs`:

```csharp
using ErgoSpeed.Analysis;
using ErgoSpeed.Device;

namespace ErgoSpeed.Tests.Supporto;

/// <summary>Sensore comandato dal test: i campioni arrivano quando il test li emette.</summary>
public sealed class SensoreFinto : ISensore
{
    public StatoSensore Stato { get; private set; } = StatoSensore.Collegato;

    public event EventHandler<StatoSensore>? StatoCambiato;
    public event EventHandler<IReadOnlyList<Campione>>? CampioniRicevuti;

    public Exception? ErroreAvvio { get; set; }
    public bool Avviato { get; private set; }
    public bool Fermato { get; private set; }
    public int Iscritti => (CampioniRicevuti?.GetInvocationList().Length ?? 0) + (StatoCambiato?.GetInvocationList().Length ?? 0);

    public Task AvviaAsync(CancellationToken ct = default)
    {
        if (ErroreAvvio is not null) throw ErroreAvvio;
        Avviato = true;
        Cambia(StatoSensore.Acquisizione);
        return Task.CompletedTask;
    }

    public Task FermaAsync()
    {
        Fermato = true;
        if (Stato == StatoSensore.Acquisizione) Cambia(StatoSensore.Collegato);
        return Task.CompletedTask;
    }

    public void Emetti(IReadOnlyList<Campione> lotto) => CampioniRicevuti?.Invoke(this, lotto);

    /// <summary>Emette a lotti di 8 i campioni con tempo &gt; daS e ≤ finoAS; restituisce finoAS.</summary>
    public double EmettiFinoA(IReadOnlyList<Campione> campioni, double finoAS, double daS = double.NegativeInfinity)
    {
        foreach (var lotto in campioni.Where(c => c.TempoS > daS && c.TempoS <= finoAS).Chunk(8)) Emetti(lotto);
        return finoAS;
    }

    public void Scollega() => Cambia(StatoSensore.NonCollegato);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private void Cambia(StatoSensore nuovo)
    {
        Stato = nuovo;
        StatoCambiato?.Invoke(this, nuovo);
    }
}
```

`tests/ErgoSpeed.Tests/SerieDalVivoTest.cs`:

```csharp
using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public class SerieDalVivoTest
{
    private static readonly ImpostazioniSerie Impostazioni = new(new ParametriRilevamento(), CaricoKg: 100,
        MassaSistemaKg: 180, MetricaPrincipale.Mpv, new ImpostazioniPerdita(0.10));

    private readonly SensoreFinto _sensore = new();
    private double _adesso;

    private SerieDalVivo Crea() => new(_sensore, Impostazioni, () => _adesso);

    /// <summary>Due squat: il secondo sale in 0,9 s invece di 0,6 s, quindi è circa un terzo più lento.</summary>
    private static List<Campione> SecondaLenta() =>
        new Traiettoria(700).Fermo(0.5)
            .VaiA(100, 0.8).Fermo(0.3).VaiA(700, 0.6).Fermo(0.5)
            .VaiA(100, 0.8).Fermo(0.3).VaiA(700, 0.9).Fermo(0.8)
            .Campioni();

    [Fact]
    public async Task TreSquatUguali_TreRipetizioniVerdiConRiferimentoSerie()
    {
        var serie = Crea();
        var traiettoria = Traiettoria.Squat(3);
        await serie.AvviaAsync();

        _adesso = _sensore.EmettiFinoA(traiettoria.Campioni(), traiettoria.Durata);
        serie.Aggiorna();

        Assert.Equal(3, serie.Ripetizioni.Count);
        Assert.All(serie.Ripetizioni, r =>
        {
            Assert.False(r.Esclusa);
            Assert.Equal(TipoRiferimento.Serie, r.Perdita!.Tipo);
            Assert.Equal(ColoreZona.Verde, r.Perdita.Colore);
            Assert.InRange(r.Perdita.Perdita, -0.02, 0.02);
        });
    }

    [Fact]
    public async Task RipetizioneAppenaChiusa_NotificataUnaSolaVolta()
    {
        var serie = Crea();
        var campioni = Traiettoria.Squat(3).Campioni();
        var notificate = new List<int>();
        serie.NuovaRipetizione += (_, r) => notificate.Add(r.Numero);
        await serie.AvviaAsync();

        _adesso = _sensore.EmettiFinoA(campioni, 2.68);
        serie.Aggiorna();
        serie.Aggiorna();
        Assert.Equal(new[] { 1 }, notificate);

        _adesso = _sensore.EmettiFinoA(campioni, 4.88, daS: 2.68);
        serie.Aggiorna();
        Assert.Equal(new[] { 1, 2 }, notificate);
    }

    [Fact]
    public async Task SecondaRipetizioneLenta_RossaENotificata()
    {
        var serie = Crea();
        var campioni = SecondaLenta();
        var nuove = new List<RipetizioneDalVivo>();
        serie.NuovaRipetizione += (_, r) => nuove.Add(r);
        await serie.AvviaAsync();

        _adesso = _sensore.EmettiFinoA(campioni, campioni[^1].TempoS + 0.5);
        serie.Aggiorna();

        Assert.Equal(2, nuove.Count);
        Assert.Equal(ColoreZona.Verde, nuove[0].Perdita!.Colore);
        Assert.Equal(ColoreZona.Rosso, nuove[1].Perdita!.Colore);
        Assert.InRange(nuove[1].Perdita!.Perdita, 0.2, 0.45);
    }

    [Fact]
    public async Task EscludereLaPrima_LaSecondaDiventaIlRiferimento()
    {
        var serie = Crea();
        var campioni = SecondaLenta();
        IReadOnlyList<RipetizioneDalVivo>? ultimoAggiornamento = null;
        serie.RipetizioniAggiornate += (_, r) => ultimoAggiornamento = r;
        await serie.AvviaAsync();
        _adesso = _sensore.EmettiFinoA(campioni, campioni[^1].TempoS + 0.5);
        serie.Aggiorna();

        serie.Escludi(1, true);

        Assert.NotNull(ultimoAggiornamento);
        Assert.True(ultimoAggiornamento[0].Esclusa);
        Assert.Null(ultimoAggiornamento[0].Perdita);
        Assert.Equal(ColoreZona.Verde, ultimoAggiornamento[1].Perdita!.Colore);
        Assert.Equal(0, ultimoAggiornamento[1].Perdita!.Perdita, 9);
    }

    [Fact]
    public async Task AnnullaUltima_EscludeDallUltimaFinoAllaPrima()
    {
        var serie = Crea();
        var traiettoria = Traiettoria.Squat(2);
        await serie.AvviaAsync();
        _adesso = _sensore.EmettiFinoA(traiettoria.Campioni(), traiettoria.Durata);
        serie.Aggiorna();

        Assert.True(serie.AnnullaUltima());
        Assert.Equal(new[] { false, true }, serie.Ripetizioni.Select(r => r.Esclusa));
        Assert.True(serie.AnnullaUltima());
        Assert.False(serie.AnnullaUltima());
    }

    [Fact]
    public async Task Ferma_EsitoCompletoConTuttiICampioniESensoreLiberato()
    {
        var serie = Crea();
        var campioni = Traiettoria.Squat(3).Campioni();
        await serie.AvviaAsync();
        _adesso = _sensore.EmettiFinoA(campioni, double.MaxValue);

        var esito = await serie.FermaAsync();

        Assert.Equal(StatoSerie.Completa, esito.Stato);
        Assert.Equal(campioni, esito.Campioni);
        Assert.Equal(3, esito.Ripetizioni.Count);
        Assert.True(_sensore.Fermato);
        Assert.Equal(0, _sensore.Iscritti);
        Assert.False(serie.InCorso);
    }

    [Fact]
    public async Task Scollegamento_SerieInterrottaConIDatiRaccolti()
    {
        var serie = Crea();
        var campioni = Traiettoria.Squat(3).Campioni();
        EsitoSerie? interrotta = null;
        serie.Interrotta += (_, e) => interrotta = e;
        await serie.AvviaAsync();
        _adesso = _sensore.EmettiFinoA(campioni, 2.68);

        _sensore.Scollega();

        Assert.NotNull(interrotta);
        Assert.Equal(StatoSerie.Interrotta, interrotta.Stato);
        Assert.Equal(campioni.Count(c => c.TempoS <= 2.68), interrotta.Campioni.Count);
        Assert.Single(interrotta.Ripetizioni);
        Assert.False(serie.InCorso);
        Assert.Equal(0, _sensore.Iscritti);
        await Assert.ThrowsAsync<InvalidOperationException>(() => serie.FermaAsync());
    }

    [Fact]
    public async Task AvvioNonRiuscito_ErroreENessunaIscrizione()
    {
        _sensore.ErroreAvvio = new InvalidOperationException("Sensore non collegato.");
        var serie = Crea();

        var errore = await Assert.ThrowsAsync<InvalidOperationException>(() => serie.AvviaAsync());

        Assert.Equal("Sensore non collegato.", errore.Message);
        Assert.Equal(0, _sensore.Iscritti);
        Assert.False(serie.InCorso);
    }

    [Fact]
    public async Task Traccia_SoloGliUltimiSecondi()
    {
        var serie = Crea();
        var campioni = Traiettoria.Squat(3).Campioni();
        await serie.AvviaAsync();
        _sensore.EmettiFinoA(campioni, double.MaxValue);

        var traccia = serie.Traccia(1.0);

        Assert.NotEmpty(traccia);
        Assert.All(traccia, p => Assert.True(p.TempoS >= campioni[^1].TempoS - 1.0));
        Assert.Equal(campioni[^1].TempoS, traccia[^1].TempoS);
    }
}
```

- [ ] **Passo 3: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~SerieDalVivoTest"`
Atteso: la compilazione fallisce, perché `SerieDalVivo` e `ImpostazioniSerie` non esistono.

- [ ] **Passo 4: scrivere l'implementazione**

`src/ErgoSpeed.Live/SerieDalVivo.cs`:

```csharp
using System.Diagnostics;
using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.Data;
using ErgoSpeed.Device;

namespace ErgoSpeed.Live;

public sealed record ImpostazioniSerie(ParametriRilevamento Parametri, double CaricoKg, double MassaSistemaKg,
    MetricaPrincipale Metrica, ImpostazioniPerdita Perdita, ProfiloCaricoVelocita? Profilo = null,
    (double MinMs, double MaxMs)? ZonaObiettivo = null);

/// <summary>Una ripetizione durante la serie: Perdita null se esclusa.</summary>
public sealed record RipetizioneDalVivo(Ripetizione Misure, bool Esclusa, EsitoPerdita? Perdita)
{
    public int Numero => Misure.Numero;
}

public sealed record EsitoSerie(StatoSerie Stato, IReadOnlyList<Campione> Campioni,
    IReadOnlyList<RipetizioneDalVivo> Ripetizioni);

/// <summary>
/// Una serie in corso: raccoglie i campioni del sensore, ricalcola ripetizioni e perdita di velocità quando si chiama
/// Aggiorna e si chiude con FermaAsync, oppure da sola se il sensore si scollega. RipetizioniAggiornate e
/// NuovaRipetizione arrivano dal thread che chiama Aggiorna, Escludi o AnnullaUltima; Interrotta dal thread del sensore.
/// </summary>
public sealed class SerieDalVivo(ISensore sensore, ImpostazioniSerie impostazioni, Func<double>? orologio = null)
{
    private readonly object _lock = new();
    private readonly List<Campione> _campioni = [];
    private readonly HashSet<int> _escluse = [];
    private readonly Stopwatch _cronometro = new();
    private IReadOnlyList<Ripetizione> _misure = [];
    private IReadOnlyList<RipetizioneDalVivo> _ripetizioni = [];
    private bool _inCorso;
    private bool _avviata;
    private EsitoSerie? _esito;

    public ImpostazioniSerie Impostazioni => impostazioni;

    public bool InCorso
    {
        get { lock (_lock) return _inCorso; }
    }

    public IReadOnlyList<RipetizioneDalVivo> Ripetizioni
    {
        get { lock (_lock) return _ripetizioni; }
    }

    public event EventHandler<IReadOnlyList<RipetizioneDalVivo>>? RipetizioniAggiornate;
    public event EventHandler<RipetizioneDalVivo>? NuovaRipetizione;
    public event EventHandler<EsitoSerie>? Interrotta;

    public async Task AvviaAsync()
    {
        lock (_lock)
        {
            if (_avviata) throw new InvalidOperationException("La serie è già stata avviata.");
            _avviata = true;
            _inCorso = true;
        }
        sensore.CampioniRicevuti += AlCampioni;
        sensore.StatoCambiato += AlCambioStato;
        try
        {
            await sensore.AvviaAsync();
        }
        catch
        {
            Stacca();
            lock (_lock) _inCorso = false;
            throw;
        }
        _cronometro.Start();
    }

    /// <summary>Ricalcola le ripetizioni con i campioni arrivati fin qui (da chiamare ogni 50 ms durante la serie).</summary>
    public void Aggiorna()
    {
        IReadOnlyList<RipetizioneDalVivo> tutte;
        List<RipetizioneDalVivo> nuove;
        lock (_lock)
        {
            if (!_inCorso || _campioni.Count == 0) return;
            double adesso = Math.Max(orologio?.Invoke() ?? _cronometro.Elapsed.TotalSeconds, _campioni[^1].TempoS);
            var misure = AnalisiSerie.Analizza(_campioni, impostazioni.Parametri, impostazioni.MassaSistemaKg, adesso);
            if (misure.Count == _misure.Count) return;
            int primaNuova = Math.Min(_misure.Count, misure.Count);
            _misure = misure;
            _ripetizioni = Valuta(misure);
            tutte = _ripetizioni;
            nuove = _ripetizioni.Skip(primaNuova).ToList();
        }
        RipetizioniAggiornate?.Invoke(this, tutte);
        foreach (var r in nuove) NuovaRipetizione?.Invoke(this, r);
    }

    public async Task<EsitoSerie> FermaAsync()
    {
        lock (_lock)
        {
            if (!_inCorso) throw new InvalidOperationException("La serie non è in corso.");
        }
        await sensore.FermaAsync();
        var esito = Concludi(StatoSerie.Completa, out _);
        RipetizioniAggiornate?.Invoke(this, esito.Ripetizioni);
        return esito;
    }

    public void Escludi(int numero, bool esclusa)
    {
        IReadOnlyList<RipetizioneDalVivo> tutte;
        lock (_lock)
        {
            bool cambiata = esclusa ? _escluse.Add(numero) : _escluse.Remove(numero);
            if (!cambiata) return;
            _ripetizioni = Valuta(_misure);
            tutte = _ripetizioni;
        }
        RipetizioniAggiornate?.Invoke(this, tutte);
    }

    /// <summary>Esclude l'ultima ripetizione non ancora esclusa; false se non ce ne sono.</summary>
    public bool AnnullaUltima()
    {
        int? numero;
        lock (_lock) numero = _ripetizioni.LastOrDefault(r => !r.Esclusa)?.Numero;
        if (numero is not { } n) return false;
        Escludi(n, true);
        return true;
    }

    /// <summary>Posizione e velocità dal vivo (§6) degli ultimi secondi di campioni.</summary>
    public IReadOnlyList<PuntoTraccia> Traccia(double ultimiSecondi)
    {
        List<Campione> finestra;
        lock (_lock)
        {
            if (_campioni.Count == 0) return [];
            double da = _campioni[^1].TempoS - ultimiSecondi;
            int prima = _campioni.FindLastIndex(c => c.TempoS < da) + 1;
            finestra = _campioni.GetRange(prima, _campioni.Count - prima);
        }
        return VelocitaDalVivo.Calcola(finestra);
    }

    private void AlCampioni(object? mittente, IReadOnlyList<Campione> lotto)
    {
        lock (_lock)
        {
            if (_inCorso) _campioni.AddRange(lotto);
        }
    }

    private void AlCambioStato(object? mittente, StatoSensore stato)
    {
        if (stato != StatoSensore.NonCollegato || !InCorso) return;
        var esito = Concludi(StatoSerie.Interrotta, out bool primaVolta);
        if (!primaVolta) return;
        RipetizioniAggiornate?.Invoke(this, esito.Ripetizioni);
        Interrotta?.Invoke(this, esito);
    }

    private EsitoSerie Concludi(StatoSerie stato, out bool primaVolta)
    {
        Stacca();
        lock (_lock)
        {
            if (_esito is not null)
            {
                primaVolta = false;
                return _esito;
            }
            _inCorso = false;
            var campioni = _campioni.ToList();
            _misure = AnalisiSerie.Analizza(campioni, impostazioni.Parametri, impostazioni.MassaSistemaKg);
            _ripetizioni = Valuta(_misure);
            _esito = new EsitoSerie(stato, campioni, _ripetizioni);
            primaVolta = true;
            return _esito;
        }
    }

    private IReadOnlyList<RipetizioneDalVivo> Valuta(IReadOnlyList<Ripetizione> misure)
    {
        var valori = new List<double>();
        var risultato = new List<RipetizioneDalVivo>(misure.Count);
        foreach (var m in misure)
        {
            if (_escluse.Contains(m.Numero))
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

    private void Stacca()
    {
        sensore.CampioniRicevuti -= AlCampioni;
        sensore.StatoCambiato -= AlCambioStato;
    }
}
```

- [ ] **Passo 5: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~SerieDalVivoTest"`, poi `dotnet test`.
Atteso: 9 test superati e suite completa verde.

Se `RipetizioneAppenaChiusa` non vede la prima ripetizione a 2,68 s, non cambiare la soglia nel codice. Va registrato nel ledger come ruling sul ritardo di chiusura: è legato a `AttesaCampioneFermoS` del piano 1, la specifica §3 chiede 200 ms e oggi il ritardo è circa 0,3 s.

- [ ] **Passo 6: commit**

```powershell
git add -A
git commit -m "ErgoSpeed.Live: serie dal vivo con perdita di velocità, esclusioni e chiusura allo scollegamento" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 6: `ErgoSpeed.Live`: `SessioneAllenamento`, numeri, opzioni di avvio

**File:**
- Creare: `src/ErgoSpeed.Live/SessioneAllenamento.cs`, `src/ErgoSpeed.Live/Numeri.cs`, `src/ErgoSpeed.Live/OpzioniAvvio.cs`
- Test: `tests/ErgoSpeed.Tests/SessioneAllenamentoTest.cs`, `tests/ErgoSpeed.Tests/NumeriTest.cs`, `tests/ErgoSpeed.Tests/OpzioniAvvioTest.cs`

**Interfacce:**
- Usa:
  - dal Task 5: `SerieDalVivo`, `ImpostazioniSerie`, `EsitoSerie`, `RipetizioneDalVivo`;
  - dai Task 3 e 4: `Archivio` (`CreaSessione`, `SalvaSerie`, `SogliaPerdita`, `ValidaMassa`), `Atleta`, `Esercizio`, `Preferenze`, `SerieDaSalvare`, `RipetizioneArchiviata`;
  - `FormatoErgoSpeed.ScriviFileGrezzo` (piano 2); `ImpostazioniPerdita`, `TipoRiferimento`;
  - per i test: `DatabaseTemporaneo`, `SensoreFinto`, `Traiettoria`.
- Produce (namespace `ErgoSpeed.Live`):
  - record `SerieRegistrata(long SerieId, int Numero, StatoSerie Stato, EsitoSerie Esito)`;
  - record `ErroreSalvataggio(string Messaggio, string? PercorsoEmergenza)`;
  - classe `SessioneAllenamento(Archivio, ISensore, Atleta, double massaCorporeaKg, string? cartellaEmergenza = null, Func<DateTime>? adesso = null, Func<double>? orologioSerie = null)`:
    - proprietà `Atleta`, `MassaCorporeaKg`, `SessioneId`, `SerieSalvate`, `SerieCorrente`;
    - metodi `AvviaSerieAsync(Esercizio, double caricoKg, Preferenze) : Task<SerieDalVivo>`, `FermaSerieAsync() : Task<SerieRegistrata?>`;
    - eventi `SerieSalvata` ed `ErroreSalvataggio`, che possono arrivare dal thread del sensore;
  - `Numeri.ProvaLeggi(string?, out double) : bool`, che accetta la virgola o il punto;
  - record `OpzioniAvvio(string? FileSimulatore, double Velocita)`, con `static Leggi(IReadOnlyList<string>)`.
- **Comportamento:**
  - **Sessione:** la sessione nel database si crea al primo salvataggio, con la massa corporea.
  - **Massa del sistema:** carico + quota dell'esercizio × massa corporea (§11).
  - **Soglia:** viene da `Archivio.SogliaPerdita`, cioè quella atleta-esercizio, poi quella dell'esercizio, poi quella globale.
  - **Parametri di rilevamento:** vengono dall'esercizio (ampiezza minima, verso, inizio con eccentrica).
  - **Salvataggio non riuscito:** i campioni si scrivono nella cartella di emergenza (predefinita `%LOCALAPPDATA%\ErgoSpeedNext\serie-non-salvate`), nel formato del vecchio programma; parte l'evento `ErroreSalvataggio` e `FermaSerieAsync` restituisce null.
  - **Validazione:** carico fuori da 0–1000 kg → `ArgumentException("Carico non valido: inserire un valore tra 0 e 1000 kg.")`; massa non valida → l'errore di `Archivio.ValidaMassa`.

- [ ] **Passo 1: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/NumeriTest.cs`:

```csharp
using ErgoSpeed.Live;

namespace ErgoSpeed.Tests;

public class NumeriTest
{
    [Theory]
    [InlineData("82,5", 82.5)]
    [InlineData("82.5", 82.5)]
    [InlineData(" 100 ", 100)]
    [InlineData("0", 0)]
    [InlineData("-5", -5)]
    public void NumeriValidi(string testo, double atteso)
    {
        Assert.True(Numeri.ProvaLeggi(testo, out double valore));
        Assert.Equal(atteso, valore);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1.000,5")]
    [InlineData("NaN")]
    [InlineData("12kg")]
    public void TestiNonValidi(string? testo)
    {
        Assert.False(Numeri.ProvaLeggi(testo, out _));
    }
}
```

`tests/ErgoSpeed.Tests/OpzioniAvvioTest.cs`:

```csharp
using ErgoSpeed.Live;

namespace ErgoSpeed.Tests;

public class OpzioniAvvioTest
{
    [Fact]
    public void NessunArgomento_SensoreUsb()
    {
        Assert.Equal(new OpzioniAvvio(null, 1), OpzioniAvvio.Leggi([]));
    }

    [Fact]
    public void SimulatoreConVelocita()
    {
        Assert.Equal(new OpzioniAvvio("C:\\prove\\serie.csv", 2.5),
            OpzioniAvvio.Leggi(["--simulatore", "C:\\prove\\serie.csv", "--velocita", "2,5"]));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("veloce")]
    public void VelocitaNonValida_Ignorata(string velocita)
    {
        Assert.Equal(new OpzioniAvvio("a.csv", 1), OpzioniAvvio.Leggi(["--simulatore", "a.csv", "--velocita", velocita]));
    }

    [Fact]
    public void SimulatoreSenzaFile_Ignorato()
    {
        Assert.Equal(new OpzioniAvvio(null, 1), OpzioniAvvio.Leggi(["--simulatore"]));
    }
}
```

`tests/ErgoSpeed.Tests/SessioneAllenamentoTest.cs`:

```csharp
using ErgoSpeed.Analysis.Formati;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class SessioneAllenamentoTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();
    private readonly SensoreFinto _sensore = new();
    private readonly Atleta _atleta;
    private readonly string _emergenza;

    public SessioneAllenamentoTest()
    {
        long id = _db.Archivio.CreaAtleta("Mario", "Rossi");
        _atleta = _db.Archivio.Atleti().Single(a => a.Id == id);
        _emergenza = Path.Combine(_db.Cartella, "emergenza");
    }

    public void Dispose() => _db.Dispose();

    private SessioneAllenamento Crea(double massa = 80) =>
        new(_db.Archivio, _sensore, _atleta, massa, _emergenza, () => new DateTime(2026, 12, 7, 18, 0, 0), () => 100);

    [Fact]
    public async Task PrimaSerie_CreaSessioneESalvaTutto()
    {
        var sessione = Crea();
        var campioni = Traiettoria.Squat(3).Campioni();
        SerieRegistrata? notificata = null;
        sessione.SerieSalvata += (_, r) => notificata = r;

        await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze());
        _sensore.EmettiFinoA(campioni, double.MaxValue);
        var registrata = await sessione.FermaSerieAsync();

        Assert.NotNull(registrata);
        Assert.Equal(registrata, notificata);
        Assert.Equal((1, StatoSerie.Completa), (registrata.Numero, registrata.Stato));
        var letta = _db.Archivio.LeggiSerie(registrata.SerieId);
        Assert.Equal(campioni, letta.Campioni);
        Assert.Equal(3, letta.Ripetizioni.Count);
        Assert.Equal("serie", letta.Riferimento);
        Assert.Equal(sessione.SessioneId, letta.SessioneId);
        Assert.Equal(80, _db.Archivio.UltimaMassaCorporea(_atleta.Id));
    }

    [Fact]
    public async Task DueSerie_StessaSessioneEOrdineProgressivo()
    {
        var sessione = Crea();
        var campioni = Traiettoria.Squat(1).Campioni();

        await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze());
        _sensore.EmettiFinoA(campioni, double.MaxValue);
        var prima = await sessione.FermaSerieAsync();
        await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 110, new Preferenze());
        _sensore.EmettiFinoA(campioni, double.MaxValue);
        var seconda = await sessione.FermaSerieAsync();

        Assert.Equal(2, seconda!.Numero);
        Assert.Equal(2, _db.Archivio.LeggiSerie(seconda.SerieId).Ordine);
        Assert.Equal(_db.Archivio.LeggiSerie(prima!.SerieId).SessioneId, _db.Archivio.LeggiSerie(seconda.SerieId).SessioneId);
        Assert.Equal(110, _db.Archivio.LeggiSerie(seconda.SerieId).CaricoKg);
    }

    [Fact]
    public async Task ImpostazioniDellaSerie_DallEsercizioEDalleSoglie()
    {
        var sessione = Crea(massa: 80);
        var squat = _db.Esercizio("Squat");
        _db.Archivio.ImpostaSogliaAtletaEsercizio(_atleta.Id, squat.Id, 0.2);

        var serieSquat = await sessione.AvviaSerieAsync(squat, 100, new Preferenze(SogliaPerdita: 0.1));
        await sessione.FermaSerieAsync();
        var seriePanca = await sessione.AvviaSerieAsync(_db.Esercizio("Panca piana"), 60, new Preferenze(SogliaPerdita: 0.1));

        Assert.Equal(180, serieSquat.Impostazioni.MassaSistemaKg);
        Assert.Equal(0.2, serieSquat.Impostazioni.Perdita.Soglia);
        Assert.Equal(60, seriePanca.Impostazioni.MassaSistemaKg);
        Assert.Equal(0.1, seriePanca.Impostazioni.Perdita.Soglia);
        Assert.True(serieSquat.Impostazioni.Parametri.IniziaConEccentrica);
        Assert.Equal(100, serieSquat.Impostazioni.Parametri.AmpiezzaMinimaMm);
    }

    [Fact]
    public async Task Scollegamento_SerieInterrottaSalvataDaSola()
    {
        var sessione = Crea();
        SerieRegistrata? notificata = null;
        sessione.SerieSalvata += (_, r) => notificata = r;
        await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze());
        _sensore.EmettiFinoA(Traiettoria.Squat(3).Campioni(), 2.68);

        _sensore.Scollega();

        Assert.NotNull(notificata);
        Assert.Equal(StatoSerie.Interrotta, notificata.Stato);
        Assert.Equal(StatoSerie.Interrotta, _db.Archivio.LeggiSerie(notificata.SerieId).Stato);
        Assert.Single(_db.Archivio.LeggiSerie(notificata.SerieId).Ripetizioni);
        Assert.False(sessione.SerieCorrente!.InCorso);
    }

    [Fact]
    public async Task SalvataggioNonRiuscito_CampioniNellaCartellaDiEmergenza()
    {
        var sessione = Crea();
        var campioni = Traiettoria.Squat(1).Campioni();
        ErroreSalvataggio? errore = null;
        sessione.ErroreSalvataggio += (_, e) => errore = e;
        var inesistente = _db.Esercizio("Squat") with { Id = 999 };

        await sessione.AvviaSerieAsync(inesistente, 100, new Preferenze());
        _sensore.EmettiFinoA(campioni, double.MaxValue);
        var registrata = await sessione.FermaSerieAsync();

        Assert.Null(registrata);
        Assert.NotNull(errore);
        Assert.NotNull(errore.PercorsoEmergenza);
        Assert.StartsWith(_emergenza, errore.PercorsoEmergenza);
        Assert.Equal(campioni.Count, FormatoErgoSpeed.LeggiFileGrezzo(errore.PercorsoEmergenza).Count);
    }

    [Fact]
    public async Task SerieGiaInCorso_Errore()
    {
        var sessione = Crea();
        await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze()));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1500)]
    [InlineData(double.NaN)]
    public async Task CaricoNonValido_Errore(double carico)
    {
        var sessione = Crea();

        var errore = await Assert.ThrowsAsync<ArgumentException>(
            () => sessione.AvviaSerieAsync(_db.Esercizio("Squat"), carico, new Preferenze()));

        Assert.Equal("Carico non valido: inserire un valore tra 0 e 1000 kg.", errore.Message);
        Assert.False(_sensore.Avviato);
    }

    [Fact]
    public void MassaNonValida_ErroreAllaCreazione()
    {
        Assert.Throws<ArgumentException>(() => Crea(massa: 0));
    }
}
```

- [ ] **Passo 2: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~SessioneAllenamentoTest|FullyQualifiedName~NumeriTest|FullyQualifiedName~OpzioniAvvioTest"`
Atteso: la compilazione fallisce, perché `SessioneAllenamento`, `Numeri` e `OpzioniAvvio` non esistono.

- [ ] **Passo 3: scrivere l'implementazione**

`src/ErgoSpeed.Live/Numeri.cs`:

```csharp
using System.Globalization;

namespace ErgoSpeed.Live;

public static class Numeri
{
    /// <summary>Legge un numero scritto con la virgola o con il punto decimale ("82,5" o "82.5").</summary>
    public static bool ProvaLeggi(string? testo, out double valore)
    {
        valore = 0;
        if (string.IsNullOrWhiteSpace(testo)) return false;
        string normalizzato = testo.Trim().Replace(',', '.');
        return double.TryParse(normalizzato, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                   CultureInfo.InvariantCulture, out valore)
               && double.IsFinite(valore);
    }
}
```

`src/ErgoSpeed.Live/OpzioniAvvio.cs`:

```csharp
namespace ErgoSpeed.Live;

/// <summary>Opzioni della riga di comando: --simulatore &lt;file&gt; [--velocita &lt;fattore&gt;] (specifica §5.3).</summary>
public sealed record OpzioniAvvio(string? FileSimulatore, double Velocita)
{
    public static OpzioniAvvio Leggi(IReadOnlyList<string> argomenti)
    {
        string? file = null;
        double velocita = 1;
        for (int i = 0; i < argomenti.Count; i++)
        {
            if (argomenti[i] == "--simulatore" && i + 1 < argomenti.Count)
            {
                file = argomenti[++i];
            }
            else if (argomenti[i] == "--velocita" && i + 1 < argomenti.Count)
            {
                if (Numeri.ProvaLeggi(argomenti[++i], out double v) && v > 0) velocita = v;
            }
        }
        return new OpzioniAvvio(file, velocita);
    }
}
```

`src/ErgoSpeed.Live/SessioneAllenamento.cs`:

```csharp
using System.Globalization;
using ErgoSpeed.Analysis.Formati;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Device;

namespace ErgoSpeed.Live;

public sealed record SerieRegistrata(long SerieId, int Numero, StatoSerie Stato, EsitoSerie Esito);

public sealed record ErroreSalvataggio(string Messaggio, string? PercorsoEmergenza);

/// <summary>
/// Le serie di un atleta in una seduta: imposta ogni serie dall'esercizio, la salva alla fine (anche se interrotta dallo
/// scollegamento del sensore) e, se il database non risponde, mette i campioni in un CSV di emergenza. SerieSalvata ed
/// ErroreSalvataggio possono arrivare dal thread del sensore.
/// </summary>
public sealed class SessioneAllenamento
{
    private readonly object _lock = new();
    private readonly HashSet<SerieDalVivo> _salvate = [];
    private readonly Archivio _archivio;
    private readonly ISensore _sensore;
    private readonly string _cartellaEmergenza;
    private readonly Func<DateTime> _adesso;
    private readonly Func<double>? _orologioSerie;
    private Esercizio? _esercizioCorrente;

    public SessioneAllenamento(Archivio archivio, ISensore sensore, Atleta atleta, double massaCorporeaKg,
        string? cartellaEmergenza = null, Func<DateTime>? adesso = null, Func<double>? orologioSerie = null)
    {
        Archivio.ValidaMassa(massaCorporeaKg);
        _archivio = archivio;
        _sensore = sensore;
        Atleta = atleta;
        MassaCorporeaKg = massaCorporeaKg;
        _cartellaEmergenza = cartellaEmergenza ?? Path.Combine(Archivio.CartellaPredefinita, "serie-non-salvate");
        _adesso = adesso ?? (() => DateTime.Now);
        _orologioSerie = orologioSerie;
    }

    public Atleta Atleta { get; }
    public double MassaCorporeaKg { get; }
    public long? SessioneId { get; private set; }
    public int SerieSalvate { get; private set; }
    public SerieDalVivo? SerieCorrente { get; private set; }

    public event EventHandler<SerieRegistrata>? SerieSalvata;
    public event EventHandler<ErroreSalvataggio>? ErroreSalvataggio;

    public async Task<SerieDalVivo> AvviaSerieAsync(Esercizio esercizio, double caricoKg, Preferenze preferenze)
    {
        if (SerieCorrente is { InCorso: true }) throw new InvalidOperationException("C'è già una serie in corso.");
        if (!(caricoKg >= 0 && caricoKg <= 1000))
            throw new ArgumentException("Carico non valido: inserire un valore tra 0 e 1000 kg.");

        double soglia = _archivio.SogliaPerdita(Atleta.Id, esercizio, preferenze.SogliaPerdita);
        var parametri = new ParametriRilevamento
        {
            AmpiezzaMinimaMm = esercizio.AmpiezzaMinimaMm,
            ConcentricaVersoAlto = esercizio.ConcentricaVersoAlto,
            IniziaConEccentrica = esercizio.IniziaConEccentrica,
        };
        var impostazioni = new ImpostazioniSerie(parametri, caricoKg,
            caricoKg + esercizio.QuotaMassaCorporea * MassaCorporeaKg, preferenze.Metrica, new ImpostazioniPerdita(soglia));

        var serie = new SerieDalVivo(_sensore, impostazioni, _orologioSerie);
        serie.Interrotta += (_, esito) => Salva(serie, esercizio, esito);
        await serie.AvviaAsync();
        SerieCorrente = serie;
        _esercizioCorrente = esercizio;
        return serie;
    }

    /// <summary>Ferma e salva la serie corrente; null se il salvataggio non è riuscito (vedi ErroreSalvataggio).</summary>
    public async Task<SerieRegistrata?> FermaSerieAsync()
    {
        var serie = SerieCorrente ?? throw new InvalidOperationException("Nessuna serie in corso.");
        var esito = await serie.FermaAsync();
        return Salva(serie, _esercizioCorrente!, esito);
    }

    private SerieRegistrata? Salva(SerieDalVivo serie, Esercizio esercizio, EsitoSerie esito)
    {
        SerieRegistrata registrata;
        lock (_lock)
        {
            if (!_salvate.Add(serie)) return null;
            try
            {
                SessioneId ??= _archivio.CreaSessione(Atleta.Id, _adesso(), MassaCorporeaKg);
                var imp = serie.Impostazioni;
                string riferimento = esito.Ripetizioni.Any(r => r.Perdita?.Tipo == TipoRiferimento.Profilo) ? "profilo" : "serie";
                long id = _archivio.SalvaSerie(new SerieDaSalvare(SessioneId.Value, esercizio.Id, imp.CaricoKg, esito.Stato,
                    riferimento, imp.Perdita.Soglia, imp.Metrica, esito.Campioni,
                    esito.Ripetizioni.Select(r => new RipetizioneArchiviata(r.Misure, r.Esclusa, r.Perdita?.Perdita)).ToList()));
                SerieSalvate++;
                registrata = new SerieRegistrata(id, SerieSalvate, esito.Stato, esito);
            }
            catch (Exception e)
            {
                var errore = new ErroreSalvataggio(e.Message, ScriviEmergenza(esito));
                ErroreSalvataggio?.Invoke(this, errore);
                return null;
            }
        }
        SerieSalvata?.Invoke(this, registrata);
        return registrata;
    }

    private string? ScriviEmergenza(EsitoSerie esito)
    {
        try
        {
            Directory.CreateDirectory(_cartellaEmergenza);
            string file = Path.Combine(_cartellaEmergenza,
                $"serie_{_adesso().ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture)}_{Guid.NewGuid():N}.csv");
            FormatoErgoSpeed.ScriviFileGrezzo(file, esito.Campioni);
            return file;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
```

- [ ] **Passo 4: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~SessioneAllenamentoTest|FullyQualifiedName~NumeriTest|FullyQualifiedName~OpzioniAvvioTest"`, poi `dotnet test`.
Atteso: 30 test superati (`Theory` comprese), suite completa verde, compilazione senza avvisi.

- [ ] **Passo 5: commit**

```powershell
git add -A
git commit -m "ErgoSpeed.Live: sessione di allenamento con salvataggio automatico e CSV di emergenza" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 7: `ErgoSpeed.App`: guscio, tema, barra di stato, avvio

**File:**
- Creare il progetto: `src/ErgoSpeed.App/ErgoSpeed.App.csproj`
- Creare o sostituire: `App.xaml`, `App.xaml.cs`, `Tema.xaml`, `Servizi.cs`, `Colori.cs`, `MainWindow.xaml`, `MainWindow.xaml.cs`, `ViewModels/MainViewModel.cs`, `ViewModels/SegnapostoViewModel.cs`
- Creare temporaneamente: `ViewModels/LiveViewModel.cs`, `ViewModels/ImpostazioniViewModel.cs` (versioni minime, completate nei Task 8 e 9)

**Interfacce:**
- Usa:
  - `Archivio`, `Backup`, `Preferenze` (Data); `SensoreUsb`, `FornitoreHidSharp`, `SensoreSimulato`, `LogSuFile`, `ILogDiagnostica` (Device);
  - `OpzioniAvvio` (Task 6).
- Produce (namespace `ErgoSpeed.App`):
  - record `Servizi(Archivio Archivio, ISensore Sensore, string? FileSimulatore, ILogDiagnostica Log, string? Avviso)`, con `static Crea(string[] argomenti, ILogDiagnostica log)`;
  - `Colori`, con i pennelli `Pannello`, `Testo`, `TestoSecondario`, `Accento`, `Verde`, `Giallo`, `Rosso` e il metodo `Zona(ColoreZona?)`;
  - `MainViewModel(Servizi)`, con `Sezioni`, `SezioneSelezionata`, `TestoStato`, `ColoreStato`, `Live`, `Impostazioni`;
  - record `Sezione(string Nome, object Contenuto)`;
  - `SegnapostoViewModel(string Titolo, string Testo)`.
- **Avvio:**
  - con `--simulatore <file>`, oppure con il simulatore salvato nelle impostazioni, si usa `SensoreSimulato`; altrimenti `SensoreUsb` con `Collega()`;
  - se il file del simulatore non si legge, si torna al sensore USB e si mostra un avviso;
  - all'avvio si fa il backup del giorno; se non riesce si annota nel log e il programma parte lo stesso.
- **Barra di stato** (§5.3):
  - `NonCollegato` → "Sensore non collegato – ricerca in corso…", in rosso;
  - `Collegato` → "Sensore collegato (scheda tipo 3)", in verde;
  - `Acquisizione` → "Acquisizione in corso", nel colore di accento;
  - `Errore` → "Errore del sensore", in rosso;
  - con il simulatore il testo inizia con "Simulatore (nome file):".

- [ ] **Passo 1: creare il progetto**

```powershell
dotnet new wpf -n ErgoSpeed.App -o src/ErgoSpeed.App
dotnet add src/ErgoSpeed.App reference src/ErgoSpeed.Live src/ErgoSpeed.Data src/ErgoSpeed.Device src/ErgoSpeed.Analysis
dotnet add src/ErgoSpeed.App package CommunityToolkit.Mvvm
dotnet add src/ErgoSpeed.App package ScottPlot.WPF
dotnet sln ErgoSpeed.slnx add src/ErgoSpeed.App/ErgoSpeed.App.csproj --solution-folder src
New-Item -ItemType Directory -Force src/ErgoSpeed.App/ViewModels, src/ErgoSpeed.App/Views | Out-Null
```

Sostituire il `PropertyGroup` di `src/ErgoSpeed.App/ErgoSpeed.App.csproj` con quello qui sotto. Lasciare gli `ItemGroup` dei riferimenti e dei pacchetti come li ha scritti `dotnet add`.

```xml
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net10.0-windows</TargetFramework>
    <UseWPF>true</UseWPF>
    <AssemblyName>ErgoSpeedNext</AssemblyName>
    <RootNamespace>ErgoSpeed.App</RootNamespace>
    <!-- ThemeMode (tema Fluent scuro) è ancora segnato come sperimentale -->
    <NoWarn>$(NoWarn);WPF0001</NoWarn>
  </PropertyGroup>
```

- [ ] **Passo 2: scrivere il guscio**

`src/ErgoSpeed.App/App.xaml`:

```xml
<Application x:Class="ErgoSpeed.App.App"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             ThemeMode="Dark"
             ShutdownMode="OnMainWindowClose">
    <Application.Resources>
        <ResourceDictionary>
            <ResourceDictionary.MergedDictionaries>
                <ResourceDictionary Source="Tema.xaml" />
            </ResourceDictionary.MergedDictionaries>
        </ResourceDictionary>
    </Application.Resources>
</Application>
```

`src/ErgoSpeed.App/Tema.xaml`:

```xml
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
    <!-- tema scuro con un solo colore di accento (specifica §13); verde/giallo/rosso solo per la perdita di velocità -->
    <SolidColorBrush x:Key="Sfondo" Color="#15171A" />
    <SolidColorBrush x:Key="Pannello" Color="#1F2227" />
    <SolidColorBrush x:Key="Testo" Color="#E8EAED" />
    <SolidColorBrush x:Key="TestoSecondario" Color="#9AA0A6" />
    <SolidColorBrush x:Key="Accento" Color="#2D9CDB" />
    <SolidColorBrush x:Key="Verde" Color="#2EB872" />
    <SolidColorBrush x:Key="Giallo" Color="#F2C94C" />
    <SolidColorBrush x:Key="Rosso" Color="#EB5757" />
    <SolidColorBrush x:Key="TestoSuColore" Color="#101214" />
</ResourceDictionary>
```

`src/ErgoSpeed.App/App.xaml.cs`:

```csharp
using System.Windows;
using System.Windows.Threading;
using ErgoSpeed.App.ViewModels;
using ErgoSpeed.Device.Diagnostica;

namespace ErgoSpeed.App;

public partial class App : Application
{
    private readonly LogSuFile _log = LogSuFile.Predefinito();
    private Servizi? _servizi;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += AlErroreNonGestito;
        _log.Scrivi("Avvio di ErgoSpeed Next.");
        try
        {
            _servizi = Servizi.Crea(e.Args, _log);
        }
        catch (Exception ex)
        {
            _log.Scrivi($"Avvio non riuscito: {ex}");
            MessageBox.Show($"Impossibile avviare ErgoSpeed Next: {ex.Message}\n\nIl dettaglio è nel log in {_log.Cartella}.",
                "ErgoSpeed Next", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }
        var finestra = new MainWindow(new MainViewModel(_servizi));
        MainWindow = finestra;
        finestra.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            _servizi?.Sensore.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(2));
        }
        catch (Exception ex)
        {
            _log.Scrivi($"Chiusura del sensore non riuscita: {ex.Message}");
        }
        _log.Scrivi("Chiusura di ErgoSpeed Next.");
        base.OnExit(e);
    }

    private void AlErroreNonGestito(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _log.Scrivi($"Errore non gestito: {e.Exception}");
        MessageBox.Show($"Errore imprevisto: {e.Exception.Message}\n\nIl dettaglio è nel log in {_log.Cartella}.",
            "ErgoSpeed Next", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
```

`src/ErgoSpeed.App/Servizi.cs`:

```csharp
using ErgoSpeed.Data;
using ErgoSpeed.Device;
using ErgoSpeed.Device.Diagnostica;
using ErgoSpeed.Device.Usb;
using ErgoSpeed.Live;

namespace ErgoSpeed.App;

/// <summary>Oggetti condivisi dall'applicazione, creati una volta all'avvio.</summary>
public sealed record Servizi(Archivio Archivio, ISensore Sensore, string? FileSimulatore, ILogDiagnostica Log, string? Avviso)
{
    public static Servizi Crea(string[] argomenti, ILogDiagnostica log)
    {
        var archivio = Archivio.Predefinito();
        archivio.Inizializza();
        try
        {
            if (Backup.SeNecessario(archivio, DateTime.Now) is { } copia) log.Scrivi($"Backup creato: {copia}");
        }
        catch (Exception e)
        {
            log.Scrivi($"Backup non riuscito: {e.Message}");
        }

        var opzioni = OpzioniAvvio.Leggi(argomenti);
        string? simulatore = opzioni.FileSimulatore ?? archivio.LeggiPreferenze().SimulatoreFile;
        string? avviso = null;
        if (simulatore is not null)
        {
            try
            {
                log.Scrivi($"Simulatore: {simulatore} (velocità ×{opzioni.Velocita}).");
                return new Servizi(archivio, SensoreSimulato.DaFile(simulatore, opzioni.Velocita), simulatore, log, null);
            }
            catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException)
            {
                log.Scrivi($"Simulatore non disponibile ({simulatore}): {e.Message}");
                avviso = $"Il file del simulatore non si può leggere ({e.Message}): si usa il sensore USB.";
            }
        }

        var usb = new SensoreUsb(new FornitoreHidSharp(), log);
        usb.Collega();
        return new Servizi(archivio, usb, null, log, avviso);
    }
}
```

`src/ErgoSpeed.App/Colori.cs`:

```csharp
using System.Windows;
using System.Windows.Media;
using ErgoSpeed.Analysis.Profili;

namespace ErgoSpeed.App;

/// <summary>Pennelli del tema (Tema.xaml) per i ViewModel.</summary>
public static class Colori
{
    public static Brush Pannello => Risorsa("Pannello");
    public static Brush Testo => Risorsa("Testo");
    public static Brush TestoSecondario => Risorsa("TestoSecondario");
    public static Brush Accento => Risorsa("Accento");
    public static Brush Verde => Risorsa("Verde");
    public static Brush Giallo => Risorsa("Giallo");
    public static Brush Rosso => Risorsa("Rosso");

    /// <summary>Colore della perdita di velocità (§10); senza valutazione: verde.</summary>
    public static Brush Zona(ColoreZona? colore) => colore switch
    {
        ColoreZona.Rosso => Rosso,
        ColoreZona.Giallo => Giallo,
        _ => Verde,
    };

    private static Brush Risorsa(string chiave) => (Brush)Application.Current.Resources[chiave];
}
```

`src/ErgoSpeed.App/ViewModels/SegnapostoViewModel.cs`:

```csharp
namespace ErgoSpeed.App.ViewModels;

/// <summary>Sezione non ancora disponibile (arriva con il piano 4).</summary>
public sealed record SegnapostoViewModel(string Titolo, string Testo);
```

`src/ErgoSpeed.App/ViewModels/LiveViewModel.cs` (provvisorio, sostituito nel Task 8):

```csharp
using CommunityToolkit.Mvvm.ComponentModel;

namespace ErgoSpeed.App.ViewModels;

public sealed partial class LiveViewModel(Servizi servizi) : ObservableObject
{
    public Servizi Servizi { get; } = servizi;
    public bool SerieInCorso => false;
    public Task FermaSeInCorsoAsync() => Task.CompletedTask;
}
```

`src/ErgoSpeed.App/ViewModels/ImpostazioniViewModel.cs` (provvisorio, sostituito nel Task 9):

```csharp
using CommunityToolkit.Mvvm.ComponentModel;

namespace ErgoSpeed.App.ViewModels;

public sealed partial class ImpostazioniViewModel(Servizi servizi) : ObservableObject
{
    public Servizi Servizi { get; } = servizi;
}
```

`src/ErgoSpeed.App/ViewModels/MainViewModel.cs`:

```csharp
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
            new Sezione("Atleti", new SegnapostoViewModel("Atleti",
                "Archivio atleti con scheda, massa corporea e andamento: arriva con il prossimo aggiornamento. " +
                "Intanto gli atleti si creano dalla schermata Allenamento.")),
            new Sezione("Profili", new SegnapostoViewModel("Profili",
                "Profili carico-velocità e forza-velocità, 1RM stimato e zone: arrivano con il prossimo aggiornamento.")),
            new Sezione("Storico e report", new SegnapostoViewModel("Storico e report",
                "Sessioni salvate, confronti, report PDF ed Excel, importazione dei vecchi CSV: arrivano con il " +
                "prossimo aggiornamento. Le serie di oggi sono già salvate nel database.")),
            new Sezione("Impostazioni", Impostazioni),
        ];
        _sezioneSelezionata = Sezioni[0];
        servizi.Sensore.StatoCambiato += (_, stato) => Application.Current.Dispatcher.InvokeAsync(() => AggiornaStato(stato));
        AggiornaStato(servizi.Sensore.Stato);
    }

    public IReadOnlyList<Sezione> Sezioni { get; }
    public LiveViewModel Live { get; }
    public ImpostazioniViewModel Impostazioni { get; }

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

`src/ErgoSpeed.App/MainWindow.xaml`:

```xml
<Window x:Class="ErgoSpeed.App.MainWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:vm="clr-namespace:ErgoSpeed.App.ViewModels"
        Title="ErgoSpeed Next" Width="1440" Height="900" MinWidth="1100" MinHeight="700"
        WindowState="Maximized" Background="{StaticResource Sfondo}">
    <Window.Resources>
        <DataTemplate DataType="{x:Type vm:SegnapostoViewModel}">
            <StackPanel Margin="24">
                <TextBlock Text="{Binding Titolo}" FontSize="32" FontWeight="SemiBold" />
                <TextBlock Text="{Binding Testo}" FontSize="18" Margin="0,12,0,0" TextWrapping="Wrap" MaxWidth="760"
                           HorizontalAlignment="Left" Foreground="{StaticResource TestoSecondario}" />
            </StackPanel>
        </DataTemplate>
    </Window.Resources>
    <DockPanel>
        <Border DockPanel.Dock="Bottom" Background="{StaticResource Pannello}" Padding="20,10">
            <StackPanel Orientation="Horizontal">
                <Ellipse Width="14" Height="14" Fill="{Binding ColoreStato}" VerticalAlignment="Center" />
                <TextBlock Text="{Binding TestoStato}" FontSize="16" Margin="10,0,0,0" VerticalAlignment="Center" />
            </StackPanel>
        </Border>
        <Border DockPanel.Dock="Left" Width="230" Background="{StaticResource Pannello}">
            <DockPanel>
                <TextBlock DockPanel.Dock="Top" Text="ErgoSpeed Next" FontSize="22" FontWeight="Bold" Margin="22,26,22,26" />
                <ListBox ItemsSource="{Binding Sezioni}" SelectedItem="{Binding SezioneSelezionata}"
                         DisplayMemberPath="Nome" FontSize="18" Background="Transparent" BorderThickness="0">
                    <ListBox.ItemContainerStyle>
                        <Style TargetType="ListBoxItem" BasedOn="{StaticResource {x:Type ListBoxItem}}">
                            <Setter Property="MinHeight" Value="52" />
                            <Setter Property="Padding" Value="22,0" />
                        </Style>
                    </ListBox.ItemContainerStyle>
                </ListBox>
            </DockPanel>
        </Border>
        <ContentControl Content="{Binding SezioneSelezionata.Contenuto}" Margin="24" Focusable="False" />
    </DockPanel>
</Window>
```

`src/ErgoSpeed.App/MainWindow.xaml.cs`:

```csharp
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using ErgoSpeed.App.ViewModels;

namespace ErgoSpeed.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private bool _chiusuraPronta;

    public MainWindow(MainViewModel vm)
    {
        InitializeComponent();
        DataContext = _vm = vm;
        PreviewKeyDown += AlTasto;
        Closing += AllaChiusura;
    }

    /// <summary>Barra spaziatrice: avvia o ferma la serie; Ctrl+Z: annulla l'ultima ripetizione (§13). Mai mentre si scrive.</summary>
    private void AlTasto(object sender, KeyEventArgs e)
    {
        if (_vm.SezioneSelezionata.Contenuto is not LiveViewModel live) return;
        if (Keyboard.FocusedElement is TextBoxBase or ComboBox or ComboBoxItem) return;
        if (e.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.None)
        {
            Esegui(live.AvviaFermaCommand);
            e.Handled = true;
        }
        else if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control)
        {
            Esegui(live.AnnullaUltimaCommand);
            e.Handled = true;
        }
    }

    private static void Esegui(ICommand comando)
    {
        if (comando.CanExecute(null)) comando.Execute(null);
    }

    /// <summary>Una serie in corso viene fermata e salvata prima di chiudere.</summary>
    private async void AllaChiusura(object? sender, CancelEventArgs e)
    {
        if (_chiusuraPronta || !_vm.Live.SerieInCorso) return;
        e.Cancel = true;
        await _vm.Live.FermaSeInCorsoAsync();
        _chiusuraPronta = true;
        Close();
    }
}
```

Finché il Task 8 non aggiunge i comandi, il `LiveViewModel` provvisorio non ha `AvviaFermaCommand` né `AnnullaUltimaCommand`. Quindi in questo task il corpo di `AlTasto` dopo i primi due `return` va lasciato **commentato**, con la riga `// riattivato nel Task 8`. Il Task 8 lo toglie dal commento.

- [ ] **Passo 3: compilare e fare la prova di avvio con il simulatore**

Comandi:

```powershell
dotnet build
dotnet test
$exe = "src/ErgoSpeed.App/bin/Debug/net10.0-windows/ErgoSpeedNext.exe"
$p = Start-Process $exe -ArgumentList '--simulatore "tests/ErgoSpeed.Tests/Dati/registrazione_2024-11-02.csv" --velocita 4' -PassThru
Start-Sleep -Seconds 6
$p.HasExited
Stop-Process $p
Get-Content "$env:LOCALAPPDATA\ErgoSpeedNext\log\ergospeed_$(Get-Date -Format yyyyMMdd).log" -Tail 5
```

Atteso:
- compilazione senza avvisi e suite verde;
- `$p.HasExited` vale `False`;
- nel log compaiono "Avvio di ErgoSpeed Next." e "Simulatore: …", senza "Errore non gestito";
- esiste `%LOCALAPPDATA%\ErgoSpeedNext\ergospeed.db`.

- [ ] **Passo 4: commit**

```powershell
git add -A
git commit -m "ErgoSpeed.App: guscio WPF con tema scuro, barra laterale, stato del sensore e avvio con simulatore" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 8: Schermata Allenamento dal vivo

**File:**
- Sostituire: `src/ErgoSpeed.App/ViewModels/LiveViewModel.cs`
- Creare: `src/ErgoSpeed.App/Views/LiveView.xaml`, `src/ErgoSpeed.App/Views/LiveView.xaml.cs`
- Modificare:
  - `src/ErgoSpeed.App/MainWindow.xaml`: aggiungere il `DataTemplate` della vista;
  - `src/ErgoSpeed.App/MainWindow.xaml.cs`: togliere dal commento il corpo di `AlTasto`.

**Interfacce:**
- Usa:
  - `SessioneAllenamento`, `SerieDalVivo`, `RipetizioneDalVivo`, `SerieRegistrata`, `ErroreSalvataggio`, `Numeri` (Live);
  - `Archivio`, `Atleta`, `Esercizio`, `StatoSerie` (Data); `PuntoTraccia` (Analysis); `Colori`, `Servizi` (Task 7).
- Produce:
  - `LiveViewModel(Servizi)`, con:
    - comandi `AvviaFermaCommand`, `AnnullaUltimaCommand`, `AzzeraPosizioneCommand`, `CreaAtletaCommand`;
    - proprietà `SerieInCorso`, `FermaSeInCorsoAsync()`, `OffsetPosizioneMm`;
    - eventi `BarreAggiornate` e `TracciaAggiornata`;
  - record `DatiBarre(IReadOnlyList<double> Valori, IReadOnlyList<ColoreZona?> Colori, double? LineaSoglia)`;
  - classe `RigaRipetizione`.
- **Schermata** (§13, punto 2):
  - **in alto:** scelta di atleta (con "Nuovo atleta"), esercizio, massa corporea e carico, più il pulsante grande AVVIA SERIE / FERMA SERIE;
  - **sotto:** l'intestazione "atleta · esercizio · carico · serie N";
  - **a sinistra:** il numero grande della metrica principale dell'ultima ripetizione valida, su sfondo colorato, con sotto numero di ripetizione, perdita e riferimento;
  - **a destra:** il grafico a barre con la linea della soglia, cioè riferimento × (1 − soglia), e la traccia dal vivo degli ultimi 6 s;
  - **in basso:** la tabella delle ripetizioni (le escluse in grigio), i pulsanti "Annulla ultima (Ctrl+Z)" e "Azzera posizione", e la riga dei messaggi;
  - **con la serie in corso** la configurazione è bloccata; per la serie successiva basta cambiare il carico.
- **Timer:** un `DispatcherTimer` da 50 ms chiama `SerieDalVivo.Aggiorna()` e ogni 100 ms aggiorna la traccia.
- **Thread:** gli eventi di `SessioneAllenamento` e `SerieDalVivo` passano al thread grafico con `Dispatcher.InvokeAsync`.
- **Segnale acustico:** suona su una ripetizione rossa, se attivo nelle preferenze, con `Console.Beep(880, 300)` su un thread separato.

- [ ] **Passo 1: scrivere il ViewModel**

`src/ErgoSpeed.App/ViewModels/LiveViewModel.cs` (contenuto completo):

```csharp
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.Data;
using ErgoSpeed.Live;

namespace ErgoSpeed.App.ViewModels;

/// <summary>Dati del grafico a barre: un colore per ripetizione (null = esclusa) e la linea della soglia.</summary>
public sealed record DatiBarre(IReadOnlyList<double> Valori, IReadOnlyList<ColoreZona?> Colori, double? LineaSoglia);

public sealed class RigaRipetizione(RipetizioneDalVivo r, MetricaPrincipale metrica)
{
    public int Numero => r.Numero;
    public string Metrica => r.Misure.Valore(metrica).ToString("0.00", CultureInfo.CurrentCulture);
    public string Mpv => r.Misure.Propulsiva.MpvMs.ToString("0.00", CultureInfo.CurrentCulture);
    public string VelocitaMedia => r.Misure.Concentrica.VelocitaMediaMs.ToString("0.00", CultureInfo.CurrentCulture);
    public string VelocitaPicco => r.Misure.Concentrica.VelocitaPiccoMs.ToString("0.00", CultureInfo.CurrentCulture);
    public string Ampiezza => r.Misure.Concentrica.AmpiezzaMm.ToString("0", CultureInfo.CurrentCulture);
    public string Durata => r.Misure.Concentrica.DurataS.ToString("0.00", CultureInfo.CurrentCulture);
    public string DurataPropulsiva => r.Misure.Propulsiva.DurataPropulsivaS.ToString("0.00", CultureInfo.CurrentCulture);
    public string Potenza => r.Misure.Propulsiva.PotenzaMediaW.ToString("0", CultureInfo.CurrentCulture);
    public string Perdita => r.Esclusa ? "esclusa"
        : r.Perdita is { } p ? Math.Max(0, p.Perdita).ToString("P0", CultureInfo.CurrentCulture) : "";
    public Brush Colore => r.Esclusa ? Colori.TestoSecondario : Colori.Zona(r.Perdita?.Colore);
}

public sealed partial class LiveViewModel : ObservableObject
{
    public const double SecondiTraccia = 6;

    private readonly Servizi _servizi;
    private readonly DispatcherTimer _timer;
    private SessioneAllenamento? _sessione;
    private SerieDalVivo? _serie;
    private bool _segnaleAcustico;
    private int _tick;

    [ObservableProperty] private Atleta? _atletaSelezionato;
    [ObservableProperty] private Esercizio? _esercizioSelezionato;
    [ObservableProperty] private string _nuovoNome = "";
    [ObservableProperty] private string _nuovoCognome = "";
    [ObservableProperty] private string _massaCorporeaTesto = "";
    [ObservableProperty] private string _caricoTesto = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TestoAvviaFerma), nameof(ConfigurazioneModificabile))]
    private bool _serieInCorso;

    [ObservableProperty] private string _valoreGrande = "–";
    [ObservableProperty] private Brush _coloreGrande;
    [ObservableProperty] private string _dettaglioRipetizione = "";
    [ObservableProperty] private string _perditaTesto = "";
    [ObservableProperty] private string _riferimentoTesto = "";
    [ObservableProperty] private string _intestazione = "Scegli atleta, esercizio e carico, poi premi AVVIA SERIE o la barra spaziatrice.";
    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio;

    public LiveViewModel(Servizi servizi)
    {
        _servizi = servizi;
        _coloreGrande = Colori.Accento;
        _coloreMessaggio = Colori.TestoSecondario;
        Esercizi = servizi.Archivio.Esercizi();
        foreach (var a in servizi.Archivio.Atleti()) Atleti.Add(a);
        _esercizioSelezionato = Esercizi.FirstOrDefault();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        _timer.Tick += AlTick;
        if (servizi.Avviso is { } avviso) MostraMessaggio(avviso, errore: true);
    }

    public ObservableCollection<Atleta> Atleti { get; } = [];
    public IReadOnlyList<Esercizio> Esercizi { get; }
    public ObservableCollection<RigaRipetizione> Righe { get; } = [];

    public string TestoAvviaFerma => SerieInCorso ? "FERMA SERIE" : "AVVIA SERIE";
    public bool ConfigurazioneModificabile => !SerieInCorso;

    /// <summary>Spostamento sottratto alla posizione nella traccia (pulsante Azzera posizione).</summary>
    public double OffsetPosizioneMm { get; private set; }

    /// <summary>I grafici si disegnano nella vista: ScottPlot non si collega con i binding.</summary>
    public event EventHandler<DatiBarre>? BarreAggiornate;
    public event EventHandler<IReadOnlyList<PuntoTraccia>>? TracciaAggiornata;

    public async Task FermaSeInCorsoAsync()
    {
        if (SerieInCorso) await FermaAsync();
    }

    partial void OnAtletaSelezionatoChanged(Atleta? value)
    {
        if (value is null) return;
        double? massa = _servizi.Archivio.UltimaMassaCorporea(value.Id);
        MassaCorporeaTesto = massa is { } m ? m.ToString("0.#", CultureInfo.CurrentCulture) : "";
    }

    [RelayCommand]
    private void CreaAtleta()
    {
        try
        {
            long id = _servizi.Archivio.CreaAtleta(NuovoNome, NuovoCognome);
            var atleta = _servizi.Archivio.Atleti().Single(a => a.Id == id);
            Atleti.Add(atleta);
            AtletaSelezionato = atleta;
            NuovoNome = NuovoCognome = "";
            MostraMessaggio($"Atleta {atleta.NomeCompleto} creato.", errore: false);
        }
        catch (ArgumentException e)
        {
            MostraMessaggio(e.Message, errore: true);
        }
    }

    [RelayCommand]
    private async Task AvviaFermaAsync()
    {
        if (SerieInCorso) await FermaAsync();
        else await AvviaAsync();
    }

    [RelayCommand]
    private void AnnullaUltima()
    {
        if (_serie is not { InCorso: true } serie)
        {
            MostraMessaggio("Si può annullare una ripetizione solo durante la serie.", errore: false);
            return;
        }
        MostraMessaggio(serie.AnnullaUltima() ? "Ultima ripetizione esclusa dai calcoli." : "Nessuna ripetizione da annullare.",
            errore: false);
    }

    [RelayCommand]
    private void AzzeraPosizione()
    {
        var traccia = _serie?.Traccia(0.5);
        OffsetPosizioneMm = traccia is { Count: > 0 } ? traccia[^1].PosizioneMm : 0;
        MostraMessaggio("Posizione azzerata nella traccia.", errore: false);
    }

    private async Task AvviaAsync()
    {
        if (AtletaSelezionato is not { } atleta)
        {
            MostraMessaggio("Scegli un atleta, oppure creane uno nuovo.", errore: true);
            return;
        }
        if (EsercizioSelezionato is not { } esercizio)
        {
            MostraMessaggio("Scegli un esercizio.", errore: true);
            return;
        }
        if (!Numeri.ProvaLeggi(MassaCorporeaTesto, out double massa))
        {
            MostraMessaggio("Inserisci la massa corporea in kg, ad esempio 78,5.", errore: true);
            return;
        }
        if (!Numeri.ProvaLeggi(CaricoTesto, out double carico))
        {
            MostraMessaggio("Inserisci il carico in kg (0 se a corpo libero).", errore: true);
            return;
        }

        try
        {
            if (_sessione is null || _sessione.Atleta.Id != atleta.Id || _sessione.MassaCorporeaKg != massa)
            {
                var sessione = new SessioneAllenamento(_servizi.Archivio, _servizi.Sensore, atleta, massa);
                sessione.SerieSalvata += (_, r) => SulThreadGrafico(() => AlSalvataggio(sessione, r));
                sessione.ErroreSalvataggio += (_, err) => SulThreadGrafico(() => AlErroreSalvataggio(sessione, err));
                _sessione = sessione;
            }

            var preferenze = _servizi.Archivio.LeggiPreferenze();
            _segnaleAcustico = preferenze.SegnaleAcustico;
            var serie = await _sessione.AvviaSerieAsync(esercizio, carico, preferenze);
            _serie = serie;
            serie.RipetizioniAggiornate += (_, r) => SulThreadGrafico(() =>
            {
                if (ReferenceEquals(_serie, serie)) MostraRipetizioni(r);
            });
            serie.NuovaRipetizione += (_, r) => AlNuovaRipetizione(r);

            MostraRipetizioni([]);
            Intestazione = $"{atleta.NomeCompleto} · {esercizio.Nome} · {carico.ToString("0.#", CultureInfo.CurrentCulture)} kg · " +
                           $"serie {_sessione.SerieSalvate + 1}";
            SerieInCorso = true;
            MostraMessaggio("Serie in corso: premi FERMA SERIE o la barra spaziatrice alla fine.", errore: false);
            _tick = 0;
            _timer.Start();
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            MostraMessaggio(e.Message, errore: true);
        }
    }

    private async Task FermaAsync()
    {
        if (_sessione is null) return;
        _timer.Stop();
        try
        {
            await _sessione.FermaSerieAsync();
        }
        catch (InvalidOperationException e)
        {
            MostraMessaggio(e.Message, errore: true);
        }
        SerieInCorso = false;
    }

    private void AlTick(object? sender, EventArgs e)
    {
        if (_serie is not { InCorso: true } serie) return;
        serie.Aggiorna();
        if (++_tick % 2 == 0) TracciaAggiornata?.Invoke(this, serie.Traccia(SecondiTraccia));
    }

    private void AlNuovaRipetizione(RipetizioneDalVivo r)
    {
        if (_segnaleAcustico && r.Perdita?.Colore == ColoreZona.Rosso) Task.Run(() => Console.Beep(880, 300));
    }

    private void AlSalvataggio(SessioneAllenamento sessione, SerieRegistrata r)
    {
        if (!ReferenceEquals(sessione, _sessione)) return;
        int valide = r.Esito.Ripetizioni.Count(x => !x.Esclusa);
        if (r.Stato == StatoSerie.Interrotta)
        {
            _timer.Stop();
            SerieInCorso = false;
            MostraMessaggio($"Sensore scollegato: serie {r.Numero} interrotta e salvata con {valide} ripetizioni. " +
                            "Ricollega il sensore per continuare.", errore: true);
        }
        else
        {
            MostraMessaggio($"Serie {r.Numero} salvata: {valide} ripetizioni.", errore: false);
        }
    }

    private void AlErroreSalvataggio(SessioneAllenamento sessione, ErroreSalvataggio e)
    {
        if (!ReferenceEquals(sessione, _sessione)) return;
        _timer.Stop();
        SerieInCorso = false;
        MostraMessaggio(e.PercorsoEmergenza is { } percorso
            ? $"Salvataggio nel database non riuscito ({e.Messaggio}). I campioni della serie sono in {percorso}."
            : $"Salvataggio non riuscito ({e.Messaggio}): i dati di questa serie sono andati persi.", errore: true);
    }

    private void MostraRipetizioni(IReadOnlyList<RipetizioneDalVivo> ripetizioni)
    {
        var metrica = _serie?.Impostazioni.Metrica ?? MetricaPrincipale.Mpv;
        Righe.Clear();
        foreach (var r in ripetizioni) Righe.Add(new RigaRipetizione(r, metrica));

        var ultima = ripetizioni.LastOrDefault(r => !r.Esclusa);
        if (ultima is null)
        {
            ValoreGrande = "–";
            ColoreGrande = Colori.Accento;
            DettaglioRipetizione = PerditaTesto = RiferimentoTesto = "";
        }
        else
        {
            ValoreGrande = ultima.Misure.Valore(metrica).ToString("0.00", CultureInfo.CurrentCulture);
            ColoreGrande = Colori.Zona(ultima.Perdita?.Colore);
            DettaglioRipetizione = $"Ripetizione {ultima.Numero} · {(metrica == MetricaPrincipale.Mpv ? "MPV" : "velocità media")} m/s";
            PerditaTesto = ultima.Perdita is { } p
                ? $"Perdita {Math.Max(0, p.Perdita).ToString("P0", CultureInfo.CurrentCulture)}" : "";
            RiferimentoTesto = ultima.Perdita?.Tipo == TipoRiferimento.Profilo ? "rif. profilo" : "rif. serie";
        }

        double? linea = ultima?.Perdita is { } q && _serie is not null
            ? q.RiferimentoMs * (1 - _serie.Impostazioni.Perdita.Soglia) : null;
        BarreAggiornate?.Invoke(this, new DatiBarre(
            ripetizioni.Select(r => r.Misure.Valore(metrica)).ToList(),
            ripetizioni.Select(r => r.Esclusa ? (ColoreZona?)null : r.Perdita?.Colore ?? ColoreZona.Verde).ToList(),
            linea));
    }

    private void MostraMessaggio(string testo, bool errore)
    {
        Messaggio = testo;
        ColoreMessaggio = errore ? Colori.Rosso : Colori.TestoSecondario;
    }

    private static void SulThreadGrafico(Action azione) => Application.Current.Dispatcher.InvokeAsync(azione);
}
```

- [ ] **Passo 2: scrivere la vista**

`src/ErgoSpeed.App/Views/LiveView.xaml`:

```xml
<UserControl x:Class="ErgoSpeed.App.Views.LiveView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:sp="clr-namespace:ScottPlot.WPF;assembly=ScottPlot.WPF">
    <UserControl.Resources>
        <Style TargetType="Button" BasedOn="{StaticResource {x:Type Button}}">
            <Setter Property="MinHeight" Value="48" />
            <Setter Property="Padding" Value="18,6" />
            <Setter Property="FontSize" Value="16" />
        </Style>
        <Style TargetType="TextBox" BasedOn="{StaticResource {x:Type TextBox}}">
            <Setter Property="MinHeight" Value="44" />
            <Setter Property="FontSize" Value="18" />
            <Setter Property="VerticalContentAlignment" Value="Center" />
        </Style>
        <Style TargetType="ComboBox" BasedOn="{StaticResource {x:Type ComboBox}}">
            <Setter Property="MinHeight" Value="44" />
            <Setter Property="FontSize" Value="18" />
        </Style>
        <Style x:Key="Etichetta" TargetType="TextBlock">
            <Setter Property="Foreground" Value="{StaticResource TestoSecondario}" />
            <Setter Property="FontSize" Value="13" />
            <Setter Property="Margin" Value="0,0,0,4" />
        </Style>
        <Style x:Key="Campo" TargetType="StackPanel">
            <Setter Property="Margin" Value="0,0,18,8" />
        </Style>
    </UserControl.Resources>

    <Grid>
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="Auto" />
            <RowDefinition Height="*" />
            <RowDefinition Height="230" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>

        <!-- configurazione della serie -->
        <DockPanel Grid.Row="0">
            <Button DockPanel.Dock="Right" Content="{Binding TestoAvviaFerma}" Command="{Binding AvviaFermaCommand}"
                    MinHeight="72" MinWidth="240" FontSize="24" FontWeight="Bold" VerticalAlignment="Top"
                    Background="{StaticResource Accento}" Foreground="{StaticResource TestoSuColore}" />
            <WrapPanel IsEnabled="{Binding ConfigurazioneModificabile}">
                <StackPanel Style="{StaticResource Campo}">
                    <TextBlock Style="{StaticResource Etichetta}" Text="Atleta" />
                    <ComboBox Width="260" ItemsSource="{Binding Atleti}" SelectedItem="{Binding AtletaSelezionato}"
                              DisplayMemberPath="NomeCompleto" />
                </StackPanel>
                <StackPanel Style="{StaticResource Campo}">
                    <TextBlock Style="{StaticResource Etichetta}" Text="Nuovo atleta: nome e cognome" />
                    <StackPanel Orientation="Horizontal">
                        <TextBox Width="140" Text="{Binding NuovoNome, UpdateSourceTrigger=PropertyChanged}" />
                        <TextBox Width="160" Margin="6,0,6,0" Text="{Binding NuovoCognome, UpdateSourceTrigger=PropertyChanged}" />
                        <Button Content="Crea" Command="{Binding CreaAtletaCommand}" />
                    </StackPanel>
                </StackPanel>
                <StackPanel Style="{StaticResource Campo}">
                    <TextBlock Style="{StaticResource Etichetta}" Text="Esercizio" />
                    <ComboBox Width="230" ItemsSource="{Binding Esercizi}" SelectedItem="{Binding EsercizioSelezionato}"
                              DisplayMemberPath="Nome" />
                </StackPanel>
                <StackPanel Style="{StaticResource Campo}">
                    <TextBlock Style="{StaticResource Etichetta}" Text="Massa corporea (kg)" />
                    <TextBox Width="120" Text="{Binding MassaCorporeaTesto, UpdateSourceTrigger=PropertyChanged}" />
                </StackPanel>
                <StackPanel Style="{StaticResource Campo}">
                    <TextBlock Style="{StaticResource Etichetta}" Text="Carico (kg)" />
                    <TextBox Width="120" Text="{Binding CaricoTesto, UpdateSourceTrigger=PropertyChanged}" />
                </StackPanel>
            </WrapPanel>
        </DockPanel>

        <TextBlock Grid.Row="1" Text="{Binding Intestazione}" FontSize="22" FontWeight="SemiBold" Margin="0,10,0,12"
                   TextTrimming="CharacterEllipsis" />

        <!-- numero grande e grafici -->
        <Grid Grid.Row="2">
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="440" />
                <ColumnDefinition Width="*" />
            </Grid.ColumnDefinitions>
            <Border Grid.Column="0" CornerRadius="14" Background="{Binding ColoreGrande}" Margin="0,0,16,0">
                <StackPanel VerticalAlignment="Center">
                    <TextBlock Text="{Binding ValoreGrande}" FontSize="160" FontWeight="Bold" HorizontalAlignment="Center"
                               Foreground="{StaticResource TestoSuColore}" />
                    <TextBlock Text="{Binding DettaglioRipetizione}" FontSize="20" HorizontalAlignment="Center"
                               Foreground="{StaticResource TestoSuColore}" />
                    <TextBlock Text="{Binding PerditaTesto}" FontSize="30" FontWeight="Bold" HorizontalAlignment="Center"
                               Margin="0,10,0,0" Foreground="{StaticResource TestoSuColore}" />
                    <TextBlock Text="{Binding RiferimentoTesto}" FontSize="16" HorizontalAlignment="Center"
                               Foreground="{StaticResource TestoSuColore}" />
                </StackPanel>
            </Border>
            <Grid Grid.Column="1">
                <Grid.RowDefinitions>
                    <RowDefinition Height="*" />
                    <RowDefinition Height="*" />
                </Grid.RowDefinitions>
                <sp:WpfPlot x:Name="GraficoBarre" Grid.Row="0" Margin="0,0,0,8" />
                <sp:WpfPlot x:Name="GraficoTraccia" Grid.Row="1" />
            </Grid>
        </Grid>

        <!-- tabella delle ripetizioni -->
        <DockPanel Grid.Row="3" Margin="0,16,0,0">
            <StackPanel DockPanel.Dock="Right" Margin="16,0,0,0">
                <Button Content="Annulla ultima (Ctrl+Z)" Command="{Binding AnnullaUltimaCommand}" Margin="0,0,0,8" />
                <Button Content="Azzera posizione" Command="{Binding AzzeraPosizioneCommand}" />
            </StackPanel>
            <DataGrid ItemsSource="{Binding Righe}" IsReadOnly="True" AutoGenerateColumns="False" FontSize="16"
                      HeadersVisibility="Column" CanUserSortColumns="False" SelectionMode="Single">
                <DataGrid.RowStyle>
                    <Style TargetType="DataGridRow" BasedOn="{StaticResource {x:Type DataGridRow}}">
                        <Setter Property="Foreground" Value="{Binding Colore}" />
                    </Style>
                </DataGrid.RowStyle>
                <DataGrid.Columns>
                    <DataGridTextColumn Header="N°" Binding="{Binding Numero}" />
                    <DataGridTextColumn Header="Metrica (m/s)" Binding="{Binding Metrica}" />
                    <DataGridTextColumn Header="MPV (m/s)" Binding="{Binding Mpv}" />
                    <DataGridTextColumn Header="V media (m/s)" Binding="{Binding VelocitaMedia}" />
                    <DataGridTextColumn Header="V picco (m/s)" Binding="{Binding VelocitaPicco}" />
                    <DataGridTextColumn Header="Ampiezza (mm)" Binding="{Binding Ampiezza}" />
                    <DataGridTextColumn Header="Durata (s)" Binding="{Binding Durata}" />
                    <DataGridTextColumn Header="Propulsiva (s)" Binding="{Binding DurataPropulsiva}" />
                    <DataGridTextColumn Header="Potenza (W)" Binding="{Binding Potenza}" />
                    <DataGridTextColumn Header="Perdita" Binding="{Binding Perdita}" />
                </DataGrid.Columns>
            </DataGrid>
        </DockPanel>

        <TextBlock Grid.Row="4" Text="{Binding Messaggio}" Foreground="{Binding ColoreMessaggio}" FontSize="16"
                   TextWrapping="Wrap" Margin="0,10,0,0" />
    </Grid>
</UserControl>
```

`src/ErgoSpeed.App/Views/LiveView.xaml.cs`:

```csharp
using System.Windows;
using System.Windows.Controls;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.App.ViewModels;

namespace ErgoSpeed.App.Views;

public partial class LiveView : UserControl
{
    private static readonly ScottPlot.Color Verde = ScottPlot.Color.FromHex("#2EB872");
    private static readonly ScottPlot.Color Giallo = ScottPlot.Color.FromHex("#F2C94C");
    private static readonly ScottPlot.Color Rosso = ScottPlot.Color.FromHex("#EB5757");
    private static readonly ScottPlot.Color Grigio = ScottPlot.Color.FromHex("#5F6368");
    private static readonly ScottPlot.Color Accento = ScottPlot.Color.FromHex("#2D9CDB");

    private LiveViewModel? _vm;

    public LiveView()
    {
        InitializeComponent();
        Stile(GraficoBarre.Plot, "Ripetizioni", "m/s");
        Stile(GraficoTraccia.Plot, "Traccia dal vivo", "posizione (mm)");
        Loaded += (_, _) => Attacca(DataContext as LiveViewModel);
        Unloaded += (_, _) => Attacca(null);
        DataContextChanged += (_, e) => { if (IsLoaded) Attacca(e.NewValue as LiveViewModel); };
    }

    private void Attacca(LiveViewModel? vm)
    {
        if (_vm is not null)
        {
            _vm.BarreAggiornate -= DisegnaBarre;
            _vm.TracciaAggiornata -= DisegnaTraccia;
        }
        _vm = vm;
        if (_vm is not null)
        {
            _vm.BarreAggiornate += DisegnaBarre;
            _vm.TracciaAggiornata += DisegnaTraccia;
        }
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

    private void DisegnaBarre(object? sender, DatiBarre dati)
    {
        var plot = GraficoBarre.Plot;
        plot.Clear();
        if (dati.Valori.Count > 0)
        {
            var barre = plot.Add.Bars(dati.Valori.ToArray());
            for (int i = 0; i < barre.Bars.Count; i++)
            {
                barre.Bars[i].Position = i + 1;
                barre.Bars[i].FillColor = dati.Colori[i] switch
                {
                    null => Grigio,
                    ColoreZona.Rosso => Rosso,
                    ColoreZona.Giallo => Giallo,
                    _ => Verde,
                };
            }
            if (dati.LineaSoglia is { } soglia)
            {
                var linea = plot.Add.HorizontalLine(soglia);
                linea.Color = Rosso;
                linea.LineWidth = 2;
                linea.LinePattern = ScottPlot.LinePattern.Dashed;
            }
            double massimo = Math.Max(dati.Valori.Where(double.IsFinite).DefaultIfEmpty(0).Max(), dati.LineaSoglia ?? 0);
            plot.Axes.SetLimits(0.4, dati.Valori.Count + 0.6, 0, massimo * 1.15 + 0.05);
        }
        GraficoBarre.Refresh();
    }

    private void DisegnaTraccia(object? sender, IReadOnlyList<PuntoTraccia> traccia)
    {
        var plot = GraficoTraccia.Plot;
        plot.Clear();
        if (traccia.Count > 1)
        {
            double offset = _vm?.OffsetPosizioneMm ?? 0;
            double[] tempi = traccia.Select(p => p.TempoS).ToArray();
            var posizione = plot.Add.Scatter(tempi, traccia.Select(p => p.PosizioneMm - offset).ToArray());
            posizione.MarkerSize = 0;
            posizione.LineWidth = 2;
            posizione.Color = Accento;
            var velocita = plot.Add.Scatter(tempi, traccia.Select(p => p.VelocitaMs).ToArray());
            velocita.MarkerSize = 0;
            velocita.LineWidth = 2;
            velocita.Color = Giallo;
            velocita.Axes.YAxis = plot.Axes.Right;
            plot.Axes.Right.Label.Text = "velocità (m/s)";
            plot.Axes.AutoScale();
        }
        GraficoTraccia.Refresh();
    }
}
```

In `src/ErgoSpeed.App/MainWindow.xaml`, dentro `<Window.Resources>`, aggiungere il namespace `xmlns:v="clr-namespace:ErgoSpeed.App.Views"` all'elemento `Window` e questo template:

```xml
        <DataTemplate DataType="{x:Type vm:LiveViewModel}">
            <v:LiveView />
        </DataTemplate>
```

In `src/ErgoSpeed.App/MainWindow.xaml.cs` togliere dal commento il corpo di `AlTasto` (vedi il Task 7).

- [ ] **Passo 3: compilare**

Comando: `dotnet build`, poi `dotnet test`.
Atteso: 0 avvisi, 0 errori, suite verde.

Se un nome dell'API di ScottPlot 5 non corrisponde alla versione installata (per esempio `Bars`, `HorizontalLine`, `Axes.Right.Label.Text`), si usa l'equivalente della versione installata e lo si annota nel registro come ruling.

- [ ] **Passo 4: prova con il simulatore (con l'utente)**

Comando:

```powershell
Start-Process src/ErgoSpeed.App/bin/Debug/net10.0-windows/ErgoSpeedNext.exe -ArgumentList '--simulatore "tests/ErgoSpeed.Tests/Dati/registrazione_2024-11-02.csv"'
```

Prova da fare con l'utente:
1. creare un atleta;
2. scegliere Squat, massa 80, carico 10;
3. premere AVVIA SERIE;
4. aspettare circa 14 s;
5. premere la barra spaziatrice.

Atteso:
- **durante la serie:** compaiono 5 ripetizioni, ognuna entro circa mezzo secondo dalla sua fine; il numero grande cambia colore secondo la perdita; le barre e la traccia si aggiornano;
- **allo stop:** il messaggio dice "Serie 1 salvata: 5 ripetizioni.";
- **Ctrl+Z durante una seconda serie:** l'ultima ripetizione diventa grigia ("esclusa").

- [ ] **Passo 5: commit**

```powershell
git add -A
git commit -m "Schermata Allenamento dal vivo: numero grande colorato, barre, traccia, tabella e salvataggio" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 9: Impostazioni e collaudo manuale

**File:**
- Sostituire: `src/ErgoSpeed.App/ViewModels/ImpostazioniViewModel.cs`
- Creare: `src/ErgoSpeed.App/Views/ImpostazioniView.xaml`, `src/ErgoSpeed.App/Views/ImpostazioniView.xaml.cs`
- Modificare: `src/ErgoSpeed.App/MainWindow.xaml`: aggiungere il `DataTemplate`

**Interfacce:**
- Usa: `Archivio.LeggiPreferenze`, `Archivio.SalvaPreferenze`, `Archivio.CartellaPredefinita`; `Numeri`; `Servizi`.
- Produce: `ImpostazioniViewModel(Servizi)`, con i comandi `SalvaCommand`, `SfogliaSimulatoreCommand` e `ApriCartellaDatiCommand`.
- **Contenuto della schermata** (§13, punto 5, nella parte che serve al piano 3):
  - **misure:** metrica principale (MPV o velocità media), soglia di perdita in %, segnale acustico;
  - **sensore:** sensore in uso e file del simulatore. Se il campo è vuoto si usa il sensore USB; il cambio vale dal riavvio;
  - **dati:** la cartella dei dati, con un pulsante che la apre in Esplora risorse.
- **Rimandati al piano 4:** soglie di rilevamento (§7), libreria esercizi, cartella dei backup.

- [ ] **Passo 1: scrivere ViewModel e vista**

`src/ErgoSpeed.App/ViewModels/ImpostazioniViewModel.cs` (contenuto completo):

```csharp
using System.Diagnostics;
using System.Globalization;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using Microsoft.Win32;

namespace ErgoSpeed.App.ViewModels;

public sealed record OpzioneMetrica(MetricaPrincipale Valore, string Nome);

public sealed partial class ImpostazioniViewModel : ObservableObject
{
    private readonly Servizi _servizi;

    [ObservableProperty] private OpzioneMetrica _metrica;
    [ObservableProperty] private string _sogliaPercentuale = "";
    [ObservableProperty] private bool _segnaleAcustico;
    [ObservableProperty] private string _fileSimulatore = "";
    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio;

    public ImpostazioniViewModel(Servizi servizi)
    {
        _servizi = servizi;
        _coloreMessaggio = Colori.TestoSecondario;
        var p = servizi.Archivio.LeggiPreferenze();
        _metrica = Metriche.Single(m => m.Valore == p.Metrica);
        _sogliaPercentuale = (p.SogliaPerdita * 100).ToString("0.#", CultureInfo.CurrentCulture);
        _segnaleAcustico = p.SegnaleAcustico;
        _fileSimulatore = p.SimulatoreFile ?? "";
    }

    public IReadOnlyList<OpzioneMetrica> Metriche { get; } =
    [
        new(MetricaPrincipale.Mpv, "MPV – velocità media propulsiva"),
        new(MetricaPrincipale.VelocitaMedia, "Velocità media concentrica"),
    ];

    public string SensoreInUso => _servizi.FileSimulatore is { } f ? $"Simulatore: {f}" : "Sensore USB ErgoSpeed";
    public string CartellaDati => Archivio.CartellaPredefinita;

    [RelayCommand]
    private void Salva()
    {
        if (!Numeri.ProvaLeggi(SogliaPercentuale, out double percentuale) || percentuale < 1 || percentuale > 99)
        {
            Mostra("Soglia di perdita non valida: inserire un valore tra 1 e 99 (%).", errore: true);
            return;
        }
        string? file = string.IsNullOrWhiteSpace(FileSimulatore) ? null : FileSimulatore.Trim();
        if (file is not null && !File.Exists(file))
        {
            Mostra($"Il file del simulatore non esiste: {file}", errore: true);
            return;
        }
        var prima = _servizi.Archivio.LeggiPreferenze();
        _servizi.Archivio.SalvaPreferenze(new Preferenze(Metrica.Valore, percentuale / 100, SegnaleAcustico, file));
        Mostra(prima.SimulatoreFile == file
            ? "Impostazioni salvate: valgono dalla prossima serie."
            : "Impostazioni salvate. Il cambio di sensore vale dal prossimo avvio del programma.", errore: false);
    }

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

    [RelayCommand]
    private void ApriCartellaDati()
    {
        Directory.CreateDirectory(CartellaDati);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{CartellaDati}\"") { UseShellExecute = true });
    }

    private void Mostra(string testo, bool errore)
    {
        Messaggio = testo;
        ColoreMessaggio = errore ? Colori.Rosso : Colori.TestoSecondario;
    }
}
```

`src/ErgoSpeed.App/Views/ImpostazioniView.xaml`:

```xml
<UserControl x:Class="ErgoSpeed.App.Views.ImpostazioniView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
    <UserControl.Resources>
        <Style TargetType="Button" BasedOn="{StaticResource {x:Type Button}}">
            <Setter Property="MinHeight" Value="48" />
            <Setter Property="Padding" Value="18,6" />
            <Setter Property="FontSize" Value="16" />
        </Style>
        <Style TargetType="TextBox" BasedOn="{StaticResource {x:Type TextBox}}">
            <Setter Property="MinHeight" Value="44" />
            <Setter Property="FontSize" Value="17" />
            <Setter Property="VerticalContentAlignment" Value="Center" />
        </Style>
        <Style x:Key="Titolo" TargetType="TextBlock">
            <Setter Property="FontSize" Value="22" />
            <Setter Property="FontWeight" Value="SemiBold" />
            <Setter Property="Margin" Value="0,24,0,10" />
        </Style>
        <Style x:Key="Etichetta" TargetType="TextBlock">
            <Setter Property="Foreground" Value="{StaticResource TestoSecondario}" />
            <Setter Property="FontSize" Value="14" />
            <Setter Property="Margin" Value="0,8,0,4" />
        </Style>
    </UserControl.Resources>
    <ScrollViewer VerticalScrollBarVisibility="Auto">
        <StackPanel MaxWidth="820" HorizontalAlignment="Left">
            <TextBlock Text="Impostazioni" FontSize="32" FontWeight="SemiBold" />

            <TextBlock Style="{StaticResource Titolo}" Text="Misure" />
            <TextBlock Style="{StaticResource Etichetta}" Text="Metrica principale (numero grande, perdita di velocità)" />
            <ComboBox Width="420" HorizontalAlignment="Left" MinHeight="44" FontSize="17"
                      ItemsSource="{Binding Metriche}" SelectedItem="{Binding Metrica}" DisplayMemberPath="Nome" />
            <TextBlock Style="{StaticResource Etichetta}" Text="Soglia di perdita di velocità (%)" />
            <TextBox Width="120" HorizontalAlignment="Left" Text="{Binding SogliaPercentuale, UpdateSourceTrigger=PropertyChanged}" />
            <CheckBox Content="Segnale acustico quando la perdita raggiunge la soglia" FontSize="17" Margin="0,14,0,0"
                      IsChecked="{Binding SegnaleAcustico}" />

            <TextBlock Style="{StaticResource Titolo}" Text="Sensore" />
            <TextBlock Text="{Binding SensoreInUso}" FontSize="17" />
            <TextBlock Style="{StaticResource Etichetta}"
                       Text="Simulatore: registrazione da rileggere al posto del sensore (vuoto = sensore USB). Vale dal prossimo avvio." />
            <DockPanel>
                <Button DockPanel.Dock="Right" Content="Sfoglia…" Margin="8,0,0,0" Command="{Binding SfogliaSimulatoreCommand}" />
                <TextBox Text="{Binding FileSimulatore, UpdateSourceTrigger=PropertyChanged}" />
            </DockPanel>

            <TextBlock Style="{StaticResource Titolo}" Text="Dati" />
            <TextBlock Text="{Binding CartellaDati}" FontSize="17" TextWrapping="Wrap" />
            <TextBlock Style="{StaticResource Etichetta}" Text="Contiene il database, i backup giornalieri, i log e le serie non salvate." />
            <Button Content="Apri la cartella dei dati" HorizontalAlignment="Left" Command="{Binding ApriCartellaDatiCommand}" />

            <Button Content="Salva le impostazioni" HorizontalAlignment="Left" Margin="0,32,0,0" MinWidth="240"
                    Background="{StaticResource Accento}" Foreground="{StaticResource TestoSuColore}"
                    Command="{Binding SalvaCommand}" />
            <TextBlock Text="{Binding Messaggio}" Foreground="{Binding ColoreMessaggio}" FontSize="16"
                       TextWrapping="Wrap" Margin="0,12,0,0" />
        </StackPanel>
    </ScrollViewer>
</UserControl>
```

`src/ErgoSpeed.App/Views/ImpostazioniView.xaml.cs`:

```csharp
using System.Windows.Controls;

namespace ErgoSpeed.App.Views;

public partial class ImpostazioniView : UserControl
{
    public ImpostazioniView() => InitializeComponent();
}
```

In `src/ErgoSpeed.App/MainWindow.xaml`, dentro `<Window.Resources>`, aggiungere:

```xml
        <DataTemplate DataType="{x:Type vm:ImpostazioniViewModel}">
            <v:ImpostazioniView />
        </DataTemplate>
```

- [ ] **Passo 2: compilare e verificare**

Comandi: `dotnet build`, poi `dotnet test`.
Atteso: 0 avvisi e suite verde.

- [ ] **Passo 3: commit**

```powershell
git add -A
git commit -m "Schermata Impostazioni: metrica, soglia, segnale acustico, simulatore, cartella dei dati" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

- [ ] **Passo 4: collaudo manuale con l'utente (sensore vero)**

Programma avviato senza argomenti, vecchio ErgoSpeed chiuso e simulatore vuoto nelle impostazioni.

1. **Barra di stato.** Atteso: "Sensore collegato (scheda tipo 3)" in verde.
2. **Tre serie di squat** con carichi diversi, cambiando solo il carico tra una serie e l'altra.
   - **Atteso durante la serie:** ogni ripetizione compare entro circa mezzo secondo dalla sua fine.
   - **Atteso alla fine:** il messaggio "Serie N salvata" con il numero giusto di ripetizioni.
   - **Da annotare:** il ritardo percepito tra la fine della ripetizione e la sua comparsa (la specifica §3 chiede 200 ms).
3. **Segnale acustico.** Una serie con una ripetizione volutamente lenta. Atteso: numero grande rosso e segnale acustico.
4. **Scollegamento.** Staccare il cavo durante una serie. Atteso:
   - messaggio rosso "serie interrotta e salvata";
   - barra di stato rossa;
   - riattaccato il cavo, si torna a "collegato" e la serie successiva parte normalmente.
5. **Barra spaziatrice.** Scrivere un nome con uno spazio nel campo "Nuovo atleta". Atteso: la serie non parte.
6. **Chiusura.** Chiudere la finestra durante una serie. Atteso: la serie risulta salvata.
7. **Sensore libero e database.** A programma chiuso, `dotnet run --project src/ErgoSpeed.ProtocolProbe -- elenca` deve trovare il sensore (nessun processo lo tiene aperto). Le serie salvate si contano con un test di sola lettura scritto per l'occasione nella cartella scratch (non nel repository), che apre `%LOCALAPPDATA%\ErgoSpeedNext\ergospeed.db` con `Archivio` e stampa `NumeroSerie` per ogni sessione; se è più semplice, il conteggio si confronta con i messaggi "Serie N salvata" mostrati durante la prova.

8. **Esito.** Annotare tutto in `docs/collaudi/2026-12-collaudo-piano-3.md` e fare il commit con il messaggio "Collaudo del piano 3 con il sensore vero".

**Punto di decisione:** se il ritardo tra la fine della ripetizione e la sua comparsa supera circa mezzo secondo, oppure se le ripetizioni vengono contate in modo diverso dal vecchio programma sugli stessi movimenti, ci si ferma e si analizza con l'utente prima di chiudere il piano.

---

## Come il piano copre la specifica

| Specifica | Dove |
|---|---|
| §3.2 velocità entro 200 ms dalla fine della ripetizione | Task 5 (ricalcolo ogni 50 ms), Task 9 (misura sul vero); il ritardo noto è ~0,3 s (registro del piano 1) |
| §5.3 scollegamento → serie "interrotta" salvata, barra rossa, ricollegamento | Task 5, Task 6, Task 7, Task 9 |
| §5.3 simulatore da impostazioni o `--simulatore` | Task 6 (`OpzioniAvvio`), Task 7, Task 9 |
| §6 velocità dal vivo | Task 1, traccia nel Task 8 |
| §7 correzione manuale (escludere, annullare l'ultima) | Task 5, Task 8 (Ctrl+Z) |
| §9 perdita di velocità, riferimento serie, soglia globale/esercizio/atleta, allarme acustico | Task 3, Task 5, Task 6, Task 8 |
| §10 colori | Task 5 (con `PerditaVelocita` del piano 1), Task 8 |
| §11 massa del sistema = carico + quota × massa corporea; massa proposta dall'ultima | Task 6, Task 8 |
| §12 database, transazione, backup giornaliero (ultimi 10) | Task 3, Task 4, Task 7 |
| §13 stile, barra laterale, barra di stato, schermata dal vivo, tasti | Task 7, Task 8 |
| §13.5 impostazioni (parte) | Task 9; soglie §7, libreria esercizi e backup nel piano 4 |
| Rimandati dal piano 2: ultimo report dopo `$T`, doppio Dispose, log limitato, LogSuFile | Task 2 |

**Fuori da questo piano (piano 4):**
- schermate Atleti, Profili e Storico;
- profili carico-velocità e forza-velocità come riferimento e zone;
- report PDF ed Excel, importazione dei vecchi CSV;
- libreria esercizi e soglie di rilevamento nelle impostazioni;
- installer.
