using System.Diagnostics;
using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Formati;

namespace ErgoSpeed.Device;

/// <summary>Rilegge una registrazione rispettando i tempi (moltiplicati per fattoreVelocita), a lotti ogni 10 ms.</summary>
public sealed class SensoreSimulato : ISensore
{
    private readonly IReadOnlyList<Campione> _campioni;
    private readonly double _fattore;
    private CancellationTokenSource? _cts;
    private Task? _lavoro;

    public SensoreSimulato(IReadOnlyList<Campione> campioni, double fattoreVelocita = 1.0)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fattoreVelocita);
        _campioni = campioni;
        _fattore = fattoreVelocita;
    }

    public static SensoreSimulato DaFile(string percorso, double fattoreVelocita = 1.0) =>
        new(FormatoErgoSpeed.LeggiFileGrezzo(percorso), fattoreVelocita);

    public StatoSensore Stato { get; private set; } = StatoSensore.Collegato;

    public event EventHandler<StatoSensore>? StatoCambiato;
    public event EventHandler<IReadOnlyList<Campione>>? CampioniRicevuti;

    /// <summary>Completata quando la riproduzione finisce o viene fermata.</summary>
    public Task Completato => _lavoro ?? Task.CompletedTask;

    public Task AvviaAsync(CancellationToken ct = default)
    {
        if (_lavoro is { IsCompleted: false }) return Task.CompletedTask;
        _cts?.Dispose();
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        CambiaStato(StatoSensore.Acquisizione);
        var token = _cts.Token;
        _lavoro = Task.Run(() => RiproduciAsync(token));
        return Task.CompletedTask;
    }

    public async Task FermaAsync()
    {
        _cts?.Cancel();
        if (_lavoro is not null) await _lavoro;
    }

    public async ValueTask DisposeAsync()
    {
        await FermaAsync();
        _cts?.Dispose();
    }

    private async Task RiproduciAsync(CancellationToken ct)
    {
        try
        {
            var orologio = Stopwatch.StartNew();
            double t0 = _campioni.Count > 0 ? _campioni[0].TempoS : 0;
            int i = 0;
            while (i < _campioni.Count && !ct.IsCancellationRequested)
            {
                double adesso = orologio.Elapsed.TotalSeconds * _fattore;
                var lotto = new List<Campione>();
                while (i < _campioni.Count && _campioni[i].TempoS - t0 <= adesso)
                {
                    lotto.Add(_campioni[i] with { TempoS = _campioni[i].TempoS - t0 });
                    i++;
                }
                if (lotto.Count > 0 && !ct.IsCancellationRequested) CampioniRicevuti?.Invoke(this, lotto);
                if (i < _campioni.Count) await Task.Delay(10, ct);
            }
        }
        catch (OperationCanceledException)
        {
            // fermato dall'utente
        }
        finally
        {
            CambiaStato(StatoSensore.Collegato);
        }
    }

    private void CambiaStato(StatoSensore nuovo)
    {
        Stato = nuovo;
        StatoCambiato?.Invoke(this, nuovo);
    }
}
