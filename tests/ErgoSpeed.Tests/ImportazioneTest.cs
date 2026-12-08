using System.Text;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class ImportazioneTest : IDisposable
{
    private static readonly DateTime Quando = new(2024, 11, 2, 13, 14, 31);

    private readonly DatabaseTemporaneo _db = new();
    private readonly Importazione _importazione;
    private readonly Atleta _atleta;
    private readonly string _file;

    public ImportazioneTest()
    {
        _importazione = new Importazione(_db.Archivio);
        long id = _db.Archivio.CreaAtleta("Matteo", "Rossi");
        _atleta = _db.Archivio.Atleti().Single(a => a.Id == id);
        Directory.CreateDirectory(Path.Combine(_db.Cartella, "vecchi"));
        _file = Path.Combine(_db.Cartella, "vecchi", "squat 2024 11 02 13 14 31.csv");
        File.Copy(Percorsi.Dati("registrazione_2024-11-02.csv"), _file);
    }

    public void Dispose() => _db.Dispose();

    private Esercizio Squat => _db.Esercizio("Squat");

    private string Riepilogo(string nome, params string[] righe)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        string percorso = Path.Combine(_db.Cartella, "vecchi", nome);
        File.WriteAllText(percorso, "02 11 2024;13:14:33;\n" +
            "Nome;Esercizio;Carico;N°Rip;Tempo;Durata;Spost;Vmedia;Vmax;TdiVmax;SdiVmax;Durata;Spost;Vmedia;Vmax;TdiVmax;SdiVmax;NOTA;\n" +
            string.Join("\n", righe), Encoding.GetEncoding(1252));
        return percorso;
    }

    private static string Riga(double carico, int numero, double vmedia) =>
        FormattableString.Invariant(
            $"matteo;squat;{carico:0.0}; {numero} ;{numero * 1.5:0.00};0.50;650.00;{vmedia:0.00};2000.00;0.30;380.00;1.00;-660.00;-650.00;-1500.00;0.25;260.00;;");

    [Theory]
    [InlineData("squat 2024 11 02 13 14 31.csv", "2024-11-02T13:14:31")]
    [InlineData("registrazione_2024-11-02.csv", "2024-11-02T00:00:00")]
    [InlineData("panca.csv", null)]
    public void DataDalNome(string nome, string? attesa)
    {
        Assert.Equal(attesa is null ? null : DateTime.Parse(attesa, System.Globalization.CultureInfo.InvariantCulture),
            Importazione.DataDalNome(Path.Combine("C:\\vecchi", nome)));
    }

    [Fact]
    public void Grezzo_RianalizzatoESalvatoComeImportato_FileIntatto()
    {
        byte[] prima = File.ReadAllBytes(_file);
        var modificato = File.GetLastWriteTimeUtc(_file);

        var esito = _importazione.ImportaGrezzo(_file, _atleta, 80, Squat, 10, Quando, new Preferenze());

        var serie = _db.Archivio.LeggiSerie(Assert.Single(esito.Serie));
        Assert.Equal(5, esito.Ripetizioni);
        Assert.Equal(5, serie.Ripetizioni.Count);
        Assert.Equal((OrigineSerie.ImportataGrezza, Path.GetFullPath(_file), 10.0, "serie", MetricaPrincipale.Mpv),
            (serie.Origine, serie.FileOrigine, serie.CaricoKg, serie.Riferimento, serie.Metrica));
        Assert.Equal(7526, serie.Campioni.Count);
        var sessione = _db.Archivio.Sessioni(new FiltroSessioni()).Single();
        Assert.Equal((Quando, 80.0, "Importata da squat 2024 11 02 13 14 31.csv", true),
            (sessione.DataOra, sessione.MassaCorporeaKg, sessione.Note, sessione.Importata));
        Assert.Equal(prima, File.ReadAllBytes(_file));
        Assert.Equal(modificato, File.GetLastWriteTimeUtc(_file));
    }

    [Fact]
    public void StessoFileDueVolte_RifiutatoSalvoConferma()
    {
        _importazione.ImportaGrezzo(_file, _atleta, 80, Squat, 10, Quando, new Preferenze());

        var errore = Assert.Throws<InvalidOperationException>(
            () => _importazione.ImportaGrezzo(_file, _atleta, 80, Squat, 10, Quando, new Preferenze()));
        Assert.Equal("Questo file è già stato importato.", errore.Message);
        Assert.Single(_db.Archivio.Sessioni(new FiltroSessioni()));

        _importazione.ImportaGrezzo(_file, _atleta, 80, Squat, 10, Quando, new Preferenze(), ancheSeGiaImportato: true);
        Assert.Equal(2, _db.Archivio.Sessioni(new FiltroSessioni()).Count);
    }

    [Fact]
    public void Riepilogo_UnaSeriePerCaricoConLeMisureDelVecchio()
    {
        string file = Riepilogo("riepilogo.csv", Riga(10, 1, 1300), Riga(10, 2, 1200), Riga(20, 3, 1000), Riga(20, 4, 800));

        var esito = _importazione.ImportaRiepilogo(file, _atleta, 80, Squat, Quando, new Preferenze());

        Assert.Equal(4, esito.Ripetizioni);
        var serie = esito.Serie.Select(_db.Archivio.LeggiSerie).ToList();
        Assert.Equal(new[] { 10.0, 20.0 }, serie.Select(s => s.CaricoKg));
        Assert.All(serie, s =>
        {
            Assert.Equal((OrigineSerie.ImportataRiepilogo, "importato", MetricaPrincipale.VelocitaMedia),
                (s.Origine, s.Riferimento, s.Metrica));
            Assert.Empty(s.Campioni);
        });
        Assert.Equal(new[] { 1.3, 1.2 }, serie[0].Ripetizioni.Select(r => r.Misure.Concentrica.VelocitaMediaMs));
        Assert.Equal(0, serie[1].Ripetizioni[0].Perdita!.Value, 9);
        Assert.Equal(0.2, serie[1].Ripetizioni[1].Perdita!.Value, 9);
        Assert.Equal(new[] { 1, 2 }, _db.Archivio.SerieDellaSessione(esito.SessioneId).Select(s => s.Ordine));
    }

    [Fact]
    public void FileSconosciutoOVuotoOCaricoNonValido_NienteSalvato()
    {
        string altro = Path.Combine(_db.Cartella, "vecchi", "altro.csv");
        File.WriteAllText(altro, "Nome;Cognome\n");

        Assert.Throws<FormatException>(() => _importazione.ImportaGrezzo(altro, _atleta, 80, Squat, 10, Quando, new Preferenze()));
        Assert.Throws<FormatException>(() => _importazione.ImportaRiepilogo(altro, _atleta, 80, Squat, Quando, new Preferenze()));
        Assert.Throws<ArgumentException>(() => _importazione.ImportaGrezzo(_file, _atleta, 80, Squat, -5, Quando, new Preferenze()));
        Assert.Throws<ArgumentException>(() => _importazione.ImportaGrezzo(_file, _atleta, 0, Squat, 10, Quando, new Preferenze()));
        Assert.Empty(_db.Archivio.Sessioni(new FiltroSessioni()));
    }

    [Fact]
    public void GrezzoSenzaRipetizioniConQuestiParametri_ErroreENienteSalvato()
    {
        // ampiezza minima più grande del movimento: nessuna fase valida
        var enorme = Squat with { AmpiezzaMinimaMm = 2000 };

        var errore = Assert.Throws<InvalidOperationException>(
            () => _importazione.ImportaGrezzo(_file, _atleta, 80, enorme, 10, Quando, new Preferenze()));

        Assert.StartsWith("Nessuna ripetizione trovata", errore.Message);
        Assert.Empty(_db.Archivio.Sessioni(new FiltroSessioni()));
    }

    [Fact]
    public void ErroreDelDatabaseDopoLaSessione_SessioneTolta()
    {
        var inesistente = Squat with { Id = 999 };

        Assert.ThrowsAny<Exception>(() => _importazione.ImportaGrezzo(_file, _atleta, 80, inesistente, 10, Quando, new Preferenze()));

        Assert.Empty(_db.Archivio.Sessioni(new FiltroSessioni()));
    }

    [Fact]
    public void StessoFileDaUnAltraCartella_RiconosciutoComeGiaImportato()
    {
        _importazione.ImportaGrezzo(_file, _atleta, 80, Squat, 10, Quando, new Preferenze());
        string copia = Path.Combine(_db.Cartella, "copia dalla chiavetta.csv");
        File.Copy(_file, copia);

        Assert.True(_importazione.GiaImportato(copia));
        var errore = Assert.Throws<InvalidOperationException>(
            () => _importazione.ImportaGrezzo(copia, _atleta, 80, Squat, 10, Quando, new Preferenze()));
        Assert.Equal(Importazione.GiaImportatoMessaggio, errore.Message);
        Assert.Single(_db.Archivio.Sessioni(new FiltroSessioni()));
    }

    [Fact]
    public void Riepilogo_DueSerieAlloStessoCarico_RestanoDistinte()
    {
        string file = Riepilogo("due.csv", Riga(10, 1, 1300), Riga(10, 2, 1200), Riga(10, 1, 1250), Riga(10, 2, 1100));

        var esito = _importazione.ImportaRiepilogo(file, _atleta, 80, Squat, Quando, new Preferenze());

        Assert.Equal(2, esito.Serie.Count);
        Assert.All(esito.Serie.Select(_db.Archivio.LeggiSerie),
            s => Assert.Equal(new[] { 1, 2 }, s.Ripetizioni.Select(r => r.Misure.Numero)));
    }
}
