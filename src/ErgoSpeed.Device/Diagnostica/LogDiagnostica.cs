namespace ErgoSpeed.Device.Diagnostica;

public interface ILogDiagnostica
{
    void Scrivi(string messaggio);
}

/// <summary>Log giornaliero su file. Non lancia mai eccezioni: un log che fallisce non deve fermare il sensore.</summary>
public sealed class LogSuFile(string cartella, Func<DateTime>? orologio = null) : ILogDiagnostica
{
    private readonly Func<DateTime> _orologio = orologio ?? (() => DateTime.Now);
    private readonly object _lock = new();

    public string Cartella { get; } = cartella;

    public static LogSuFile Predefinito() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ErgoSpeedNext", "log"));

    public void Scrivi(string messaggio)
    {
        var adesso = _orologio();
        try
        {
            lock (_lock)
            {
                Directory.CreateDirectory(Cartella);
                File.AppendAllText(Path.Combine(Cartella, $"ergospeed_{adesso:yyyyMMdd}.log"),
                    $"{adesso:HH:mm:ss.fff} {messaggio}{Environment.NewLine}");
            }
        }
        catch (Exception)
        {
            // il log è solo diagnostica: nessun errore (disco, permessi, percorso non valido) deve uscire da qui
        }
    }
}

public sealed class LogNullo : ILogDiagnostica
{
    public static LogNullo Istanza { get; } = new();

    public void Scrivi(string messaggio)
    {
    }
}
