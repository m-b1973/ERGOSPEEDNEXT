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

    [Fact]
    public void Crea_CopiaAncheSeLUltimaERecente()
    {
        Backup.SeNecessario(_db.Archivio, new DateTime(2026, 12, 7, 10, 0, 0));

        string copia = Backup.Crea(_db.Archivio, new DateTime(2026, 12, 7, 10, 30, 0));

        Assert.Equal(Path.Combine(CartellaBackup, "ergospeed_20261207_103000.db"), copia);
        Assert.Equal(2, Directory.GetFiles(CartellaBackup).Length);
    }
}
