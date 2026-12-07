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

    private readonly ILogDiagnostica _log = log ?? LogNullo.Istanza;
    private readonly TimeSpan _intervalloRicerca = intervalloRicerca ?? TimeSpan.FromSeconds(2);
    private readonly DecodificatoreReport _decodificatore = new();
    private readonly object _lock = new();
    private ICanaleHid? _canale;
    private CancellationTokenSource? _cts;
    private Task? _ciclo;
    private volatile bool _acquisizione;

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
            try
            {
                _canale.Scrivi(ProtocolloErgoSpeed.Stop);
                _decodificatore.Azzera();
                _acquisizione = true;
                _canale.Scrivi(ProtocolloErgoSpeed.Avvio);
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
                _acquisizione = false;
                throw new InvalidOperationException("Sensore non collegato: scollegato durante l'avvio.", e);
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
            catch (Exception e) when (e is IOException or ObjectDisposedException) { /* il ciclo gestisce lo scollegamento */ }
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
            var canale = _canale;
            if (canale is null)
            {
                if (!ProvaACollegare()) ct.WaitHandle.WaitOne(_intervalloRicerca);
                continue;
            }

            byte[]? report;
            try
            {
                report = canale.Leggi(TimeoutLetturaMs);
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
                GestisciScollegamento(e);
                continue;
            }

            if (report is null || !_acquisizione) continue;
            var campioni = _decodificatore.Decodifica(report);
            if (campioni is null)
            {
                _log.Scrivi($"Report scartato: {Esadecimale.Formatta(report)}");
                continue;
            }
            CampioniRicevuti?.Invoke(this, campioni);
        }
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
            canale.Scrivi(ProtocolloErgoSpeed.Identificazione);
            var limite = DateTime.UtcNow + AttesaIdentificazione;
            int? tipo = null;
            while (tipo is null && DateTime.UtcNow < limite)
            {
                var risposta = canale.Leggi(TimeoutLetturaMs);
                if (risposta is not null) tipo = ProtocolloErgoSpeed.TipoScheda(risposta);
            }
            TipoScheda = tipo;
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException)
        {
            _log.Scrivi($"Sensore trovato ma non risponde: {e.Message}");
            canale.Dispose();
            return false;
        }

        _log.Scrivi($"Sensore collegato, scheda tipo {TipoScheda?.ToString() ?? "sconosciuto"}.");
        lock (_lock)
        {
            _acquisizione = false;
            _canale = canale;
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
            _canale?.Dispose();
            _canale = null;
            CambiaStato(StatoSensore.NonCollegato);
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
        StatoCambiato?.Invoke(this, nuovo);
    }
}
