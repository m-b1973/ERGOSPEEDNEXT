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

    /// <summary>Simula il cavo staccato durante l'avvio: NonCollegato, poi l'errore di AvviaAsync.</summary>
    public bool ScollegaDuranteAvvio { get; init; }
    public bool Avviato { get; private set; }
    public bool Fermato { get; private set; }
    public int Iscritti => (CampioniRicevuti?.GetInvocationList().Length ?? 0) + (StatoCambiato?.GetInvocationList().Length ?? 0);

    public Task AvviaAsync(CancellationToken ct = default)
    {
        if (ErroreAvvio is not null) throw ErroreAvvio;
        if (ScollegaDuranteAvvio)
        {
            Cambia(StatoSensore.NonCollegato);
            throw new InvalidOperationException("Sensore non collegato: scollegato durante l'avvio.");
        }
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
