namespace ErgoSpeed.Device.Usb;

/// <summary>Canale verso il sensore. IOException se il sensore è stato scollegato.</summary>
public interface ICanaleHid : IDisposable
{
    /// <summary>Scrive un report di uscita (ID compreso).</summary>
    void Scrivi(byte[] report);

    /// <summary>Legge un report di ingresso (ID compreso); null se nessun report arriva entro il timeout.</summary>
    byte[]? Leggi(int timeoutMs);

    /// <summary>
    /// false se il sensore non è più collegato. Su Windows lo scollegamento non sempre produce un errore di lettura:
    /// le letture continuano a scadere, quindi chi legge controlla la presenza quando non arrivano dati.
    /// </summary>
    bool Presente();
}

public interface IFornitoreCanale
{
    /// <summary>Apre il sensore; null se non è collegato o non si riesce ad aprirlo.</summary>
    ICanaleHid? TryApri();
}
