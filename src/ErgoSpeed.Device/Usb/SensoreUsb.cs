using ErgoSpeed.Analysis;
using ErgoSpeed.Device.Diagnostica;
using ErgoSpeed.Device.Protocollo;

namespace ErgoSpeed.Device.Usb;

/// <summary>
/// Sensore ErgoSpeed reale. Collega() avvia un ciclo in background che cerca il sensore, lo identifica e legge i
/// report; StatoCambiato e CampioniRicevuti arrivano da quel thread (tranne Acquisizione, dal chiamante di AvviaAsync).
/// </summary>
public sealed class SensoreUsb(IFornitoreCanale fornitore, ILogDiagnostica? log = null, TimeSpan? intervalloRicerca = null)
    : ISensore
{
    private const int TimeoutLetturaMs = 100;
    private static readonly TimeSpan AttesaIdentificazione = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan IntervalloControlloPresenza = TimeSpan.FromSeconds(1);

    private readonly ILogDiagnostica _log = log ?? LogNullo.Istanza;
    private readonly TimeSpan _intervalloRicerca = intervalloRicerca ?? TimeSpan.FromSeconds(2);
    private readonly DecodificatoreReport _decodificatore = new();
    private readonly object _lock = new();
    private ICanaleHid? _canale;
    private CancellationTokenSource? _cts;
    private Task? _ciclo;
    private volatile bool _acquisizione;
    private readonly System.Diagnostics.Stopwatch _senzaDati = new();

    public StatoSensore Stato { get; private set; } = StatoSensore.NonCollegato;

    public int? TipoScheda { get; private set; }

    public event EventHandler<StatoSensore>? StatoCambiato;
    public event EventHandler<IReadOnlyList<Campione>>? CampioniRicevuti;

    public void Collega()
    {
        if (_ciclo is not null) return;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _ciclo = Task.Factory.StartNew(() => Ciclo(token), token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    public Task AvviaAsync(CancellationToken ct = default)
    {
        lock (_lock)
        {
            if (_canale is null) throw new InvalidOperationException("Sensore non collegato.");
            if (_acquisizione) return Task.CompletedTask;
            try
            {
                _canale.Scrivi(ProtocolloErgoSpeed.Stop);
                _decodificatore.Azzera();
                _acquisizione = true;
                _canale.Scrivi(ProtocolloErgoSpeed.Avvio);
            }
            catch (Exception e)
            {
                _acquisizione = false;
                _log.Scrivi($"Avvio non riuscito: {e.GetType().Name}: {e.Message}");
                throw new InvalidOperationException($"Avvio del sensore non riuscito: {e.Message}", e);
            }
            CambiaStato(StatoSensore.Acquisizione);
        }
        return Task.CompletedTask;
    }

    public Task FermaAsync()
    {
        lock (_lock)
        {
            if (!_acquisizione) return Task.CompletedTask;
            _acquisizione = false;
            try { _canale?.Scrivi(ProtocolloErgoSpeed.Stop); }
            catch (Exception e)
            {
                // un eventuale scollegamento lo gestisce il ciclo
                _log.Scrivi($"Stop non inviato: {e.GetType().Name}: {e.Message}");
            }
            if (_canale is not null) CambiaStato(StatoSensore.Collegato);
        }
        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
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
    }

    private void Passo(CancellationToken ct)
    {
        var canale = _canale;
        if (canale is null)
        {
            if (!ProvaACollegare()) ct.WaitHandle.WaitOne(_intervalloRicerca);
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
                _log.Scrivi($"Report scartato: {Esadecimale.Formatta(report)}");
                return;
            }
            Notifica(() => CampioniRicevuti?.Invoke(this, campioni));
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
            try { _canale?.Dispose(); }
            catch (Exception chiusura) { _log.Scrivi($"Chiusura del canale non riuscita: {chiusura.Message}"); }
            _canale = null;
            if (Stato != StatoSensore.NonCollegato) CambiaStato(StatoSensore.NonCollegato);
        }
        _log.Scrivi($"Sensore scollegato{(eraInAcquisizione ? " durante l'acquisizione" : "")}: {e.Message}");
    }

    /// <summary>
    /// Sempre chiamato dentro _lock: le transizioni di stato restano in ordine anche se AvviaAsync/FermaAsync
    /// corrono insieme a uno scollegamento. Chi ascolta StatoCambiato non deve bloccarsi in attesa di un altro
    /// thread (nel piano 3 usare Dispatcher.BeginInvoke, non Invoke).
    /// </summary>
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
