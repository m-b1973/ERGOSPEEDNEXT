using ErgoSpeed.Data;
using ErgoSpeed.Reports;
using ErgoSpeed.Tests.Supporto;
using static ErgoSpeed.Tests.Supporto.DatiReportProva;

namespace ErgoSpeed.Tests;

public sealed class EsportazioneCsvTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();
    private readonly long _atleta;
    private readonly long _sessione;

    public EsportazioneCsvTest()
    {
        _atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        _sessione = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 12, 1, 18, 0, 0), 80, TipoSessione.Allenamento);
    }

    public void Dispose() => _db.Dispose();

    private long Squat => _db.Esercizio("Squat").Id;

    private static string[] Righe(string testo) => testo.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    [Fact]
    public void Ripetizioni_IntestazioneEValoriInItaliano()
    {
        Serie(_db.Archivio, _sessione, Squat, 62.5, (Rip(1, 0.95, 0.85), false, 0.1),
            (RipDaRiepilogo(2, 0.8), true, null));
        var testo = new StringWriter();

        EsportazioneCsv.Ripetizioni([LetturaReport.Sessione(_db.Archivio, _sessione)], testo);

        var righe = Righe(testo.ToString());
        Assert.Equal(3, righe.Length);
        Assert.Equal(string.Join(';', ColonneReport.Ripetizioni.Select(c => c.Intestazione)), righe[0]);
        Assert.StartsWith("Data;Atleta;Massa corporea (kg);Esercizio;Serie;Carico (kg);Rip.;Esclusa;", righe[0]);
        var intestazioni = righe[0].Split(';').ToList();
        int Col(string nome) => intestazioni.IndexOf(nome) is var i and >= 0 ? i : throw new KeyNotFoundException(nome);
        string[] eccentriche = ["Durata eccentrica (s)", "V media eccentrica (m/s)", "V picco eccentrica (m/s)", "Ecc./Conc."];
        var prima = righe[1].Split(';');
        Assert.Equal(new[] { "01/12/2026 18:00", "Mario Rossi", "80", "Squat", "1", "62,5", "1", "no" }, prima[..8]);
        Assert.Equal("0,95", prima[Col("MPV (m/s)")]);
        Assert.Equal("10", prima[Col("Perdita (%)")]);
        Assert.Equal(new[] { "0,8", "0,6", "0,9", "1,6" }, eccentriche.Select(n => prima[Col(n)]));
        var seconda = righe[2].Split(';');
        Assert.Equal("sì", seconda[Col("Esclusa")]);
        Assert.Equal("", seconda[Col("MPV (m/s)")]);
        Assert.Equal("", seconda[Col("Perdita (%)")]);
        Assert.Equal(new[] { "", "", "", "" }, eccentriche.Select(n => seconda[Col(n)]));
    }

    [Theory]
    [InlineData("Rossi; Mario", "\"Rossi; Mario\"")]
    [InlineData("detto \"Il Toro\"", "\"detto \"\"Il Toro\"\"\"")]
    [InlineData("Squat", "Squat")]
    public void Campo_TestoConSeparatoriTraVirgolette(string testo, string atteso) =>
        Assert.Equal(atteso, EsportazioneCsv.Campo(testo));

    [Fact]
    public void Campo_NumeriEMancanti()
    {
        Assert.Equal("1234,5", EsportazioneCsv.Campo(1234.5));
        Assert.Equal("0,333333", EsportazioneCsv.Campo(1.0 / 3));
        Assert.Equal("", EsportazioneCsv.Campo(double.NaN));
        Assert.Equal("", EsportazioneCsv.Campo(null));
    }

    [Fact]
    public void Campioni_TempoPosizioneDtVelocitaEMassa()
    {
        long id = Serie(_db.Archivio, _sessione, Squat, 60, (Rip(1, 1.0, 0.9), false, 0.0));
        var testo = new StringWriter();

        EsportazioneCsv.Campioni(_db.Archivio.LeggiSerie(id), 80, testo);

        // il primo campione non ha un precedente: dt e velocità vuoti; poi 250 mm in 0,5 s = 0,5 m/s
        Assert.Equal(new[]
            {
                "Tempo (s);Posizione (mm);dt (s);Velocità (m/s);Massa corporea (kg)", "0;0;;;80", "0,5;250;0,5;0,5;80",
            },
            Righe(testo.ToString()));
    }

    [Fact]
    public void Campioni_SerieSenzaCampioni_ErroreChiaro()
    {
        long id = _db.Archivio.SalvaSerie(new SerieDaSalvare(_sessione, Squat, 60, StatoSerie.Completa, "importato", 0.1,
            ErgoSpeed.Analysis.Ripetizioni.MetricaPrincipale.VelocitaMedia, [],
            [new RipetizioneArchiviata(RipDaRiepilogo(1, 0.8), false, null)], OrigineSerie.ImportataRiepilogo));

        var errore = Assert.Throws<ArgumentException>(
            () => EsportazioneCsv.Campioni(_db.Archivio.LeggiSerie(id), 80, new StringWriter()));

        Assert.Contains("campioni", errore.Message);
    }

    [Fact]
    public void Salva_Utf8ConBom()
    {
        string percorso = Path.Combine(_db.Cartella, "prova.csv");

        EsportazioneCsv.Salva(percorso, w => w.WriteLine("Velocità;sì"));

        var contenuto = File.ReadAllBytes(percorso);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, contenuto[..3]);
        Assert.Equal("Velocità;sì", File.ReadAllText(percorso).TrimEnd());
    }

    [Fact]
    public void Salva_SeLaPreparazioneFallisce_NessunFile()
    {
        string percorso = Path.Combine(_db.Cartella, "rotto.csv");

        Assert.Throws<ArgumentException>(() => EsportazioneCsv.Salva(percorso, w =>
        {
            w.WriteLine("inizio");
            throw new ArgumentException("errore di prova");
        }));

        Assert.False(File.Exists(percorso));
    }

    [Fact]
    public void Intestazioni_NonRiusanoNomiDiPrimaConUnAltroSignificato()
    {
        // fino al piano 7 "Forza media (N)" e "Potenza media (W)" erano della fase di spinta: ora quelle si chiamano
        // "… di spinta", e le medie su tutta la fase hanno un nome diverso, così un foglio vecchio non mescola i valori
        var intestazioni = ColonneReport.Ripetizioni.Select(c => c.Intestazione).ToList();

        Assert.DoesNotContain("Forza media (N)", intestazioni);
        Assert.DoesNotContain("Potenza media (W)", intestazioni);
        Assert.DoesNotContain("Forza media di spinta (N)", intestazioni);
        Assert.Contains("Potenza media di spinta (W)", intestazioni);
    }
}
