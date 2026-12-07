using ErgoSpeed.Device.Diagnostica;

namespace ErgoSpeed.Tests;

public sealed class LogSuFileTest : IDisposable
{
    private readonly string _cartella = Path.Combine(Path.GetTempPath(), $"ergospeed-log-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_cartella)) Directory.Delete(_cartella, recursive: true);
    }

    [Fact]
    public void Scrivi_UnaRigaConOrarioNelFileDelGiorno()
    {
        var log = new LogSuFile(_cartella, () => new DateTime(2026, 12, 7, 10, 11, 12, 345));

        log.Scrivi("primo");
        log.Scrivi("secondo");

        var righe = File.ReadAllLines(Path.Combine(_cartella, "ergospeed_20261207.log"));
        Assert.Equal(new[] { "10:11:12.345 primo", "10:11:12.345 secondo" }, righe);
    }

    [Fact]
    public void CartellaNonScrivibile_NessunaEccezione()
    {
        // la "cartella" è in realtà un file: Directory.CreateDirectory fallisce
        Directory.CreateDirectory(_cartella);
        string file = Path.Combine(_cartella, "sono-un-file");
        File.WriteAllText(file, "x");
        var log = new LogSuFile(file);

        var errore = Record.Exception(() => log.Scrivi("messaggio"));

        Assert.Null(errore);
    }

    [Fact]
    public void Predefinito_InLocalAppData()
    {
        string atteso = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ErgoSpeedNext", "log");

        Assert.Equal(atteso, LogSuFile.Predefinito().Cartella);
    }

    [Fact]
    public void LogNullo_NonFaNiente()
    {
        Assert.Null(Record.Exception(() => LogNullo.Istanza.Scrivi("x")));
    }

    [Fact]
    public void PercorsoNonValido_NessunaEccezione()
    {
        var log = new LogSuFile("C:\\cartella\0non valida");

        Assert.Null(Record.Exception(() => log.Scrivi("messaggio")));
    }
}
