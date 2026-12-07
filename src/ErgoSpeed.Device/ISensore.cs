using ErgoSpeed.Analysis;

namespace ErgoSpeed.Device;

public enum StatoSensore { NonCollegato, Collegato, Acquisizione, Errore }

/// <summary>Sorgente di campioni: sensore USB vero o simulato.</summary>
public interface ISensore : IAsyncDisposable
{
    StatoSensore Stato { get; }

    event EventHandler<StatoSensore>? StatoCambiato;

    /// <summary>Lotti di campioni in ordine di tempo; tempi in secondi dall'avvio dell'acquisizione.</summary>
    event EventHandler<IReadOnlyList<Campione>>? CampioniRicevuti;

    Task AvviaAsync(CancellationToken ct = default);

    Task FermaAsync();
}
