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
