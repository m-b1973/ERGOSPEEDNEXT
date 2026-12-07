using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Tests.Supporto;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.Tests;

public sealed class ArchivioSerieTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();

    private Archivio Archivio => _db.Archivio;

    public void Dispose() => _db.Dispose();

    private (long Sessione, long Esercizio) Sessione()
    {
        long atleta = Archivio.CreaAtleta("Mario", "Rossi");
        return (Archivio.CreaSessione(atleta, new DateTime(2026, 12, 7, 18, 0, 0), 80), _db.Esercizio("Squat").Id);
    }

    private static (List<Campione> Campioni, IReadOnlyList<Ripetizione> Ripetizioni) SerieDiProva()
    {
        var campioni = Traiettoria.Squat(3).Campioni();
        return (campioni, AnalisiSerie.Analizza(campioni, new ParametriRilevamento(), massaSistemaKg: 180));
    }

    [Fact]
    public void Campioni_CompressiERilettiUguali()
    {
        var campioni = Traiettoria.Squat(2).Campioni();

        var dati = CodificaCampioni.Comprimi(campioni);

        Assert.Equal(campioni, CodificaCampioni.Decomprimi(dati, CodificaCampioni.Versione));
        Assert.True(dati.Length < campioni.Count * 16);
    }

    [Fact]
    public void VersioneSconosciuta_Errore()
    {
        Assert.Throws<NotSupportedException>(() => CodificaCampioni.Decomprimi([1, 2, 3], 99));
    }

    [Fact]
    public void CreaSessione_RegistraAncheLaMassa()
    {
        long atleta = Archivio.CreaAtleta("Mario", "Rossi");

        Archivio.CreaSessione(atleta, DateTime.Now, 82.5);

        Assert.Equal(82.5, Archivio.UltimaMassaCorporea(atleta));
    }

    [Fact]
    public void SalvaSerie_RilettaUgualeConOrdineProgressivo()
    {
        var (sessione, esercizio) = Sessione();
        var (campioni, ripetizioni) = SerieDiProva();
        var archiviate = ripetizioni.Select((r, i) => new RipetizioneArchiviata(r, i == 1, i == 1 ? null : 0.02 * i)).ToList();
        var daSalvare = new SerieDaSalvare(sessione, esercizio, 100, StatoSerie.Completa, "serie", 0.10,
            MetricaPrincipale.Mpv, campioni, archiviate);

        long primo = Archivio.SalvaSerie(daSalvare);
        long secondo = Archivio.SalvaSerie(daSalvare with { Stato = StatoSerie.Interrotta });

        var letta = Archivio.LeggiSerie(primo);
        Assert.Equal((sessione, esercizio, 100.0, 1, StatoSerie.Completa, "serie", 0.10, MetricaPrincipale.Mpv),
            (letta.SessioneId, letta.EsercizioId, letta.CaricoKg, letta.Ordine, letta.Stato, letta.Riferimento,
             letta.SogliaUsata, letta.Metrica));
        Assert.Equal(campioni, letta.Campioni);
        Assert.Equal(archiviate, letta.Ripetizioni);
        Assert.Equal(2, Archivio.LeggiSerie(secondo).Ordine);
        Assert.Equal(StatoSerie.Interrotta, Archivio.LeggiSerie(secondo).Stato);
        Assert.Equal(2, Archivio.NumeroSerie(sessione));
    }

    [Fact]
    public void MisuraNonFinita_SalvataERilettaComeNaN()
    {
        var (sessione, esercizio) = Sessione();
        var (campioni, ripetizioni) = SerieDiProva();
        var strana = ripetizioni[0] with { Propulsiva = ripetizioni[0].Propulsiva with { MpvMs = double.NaN } };

        long id = Archivio.SalvaSerie(new SerieDaSalvare(sessione, esercizio, 100, StatoSerie.Completa, "serie", 0.10,
            MetricaPrincipale.Mpv, campioni, [new RipetizioneArchiviata(strana, false, null)]));

        Assert.True(double.IsNaN(Archivio.LeggiSerie(id).Ripetizioni[0].Misure.Propulsiva.MpvMs));
    }

    [Fact]
    public void ErroreAMetaSalvataggio_NienteSalvato()
    {
        var (sessione, esercizio) = Sessione();
        var (campioni, ripetizioni) = SerieDiProva();
        // due ripetizioni con lo stesso numero: la seconda viola il vincolo UNIQUE dopo che Serie e campioni sono già scritti
        var doppie = new[] { ripetizioni[0], ripetizioni[0] }.Select(r => new RipetizioneArchiviata(r, false, 0)).ToList();

        Assert.ThrowsAny<SqliteException>(() => Archivio.SalvaSerie(new SerieDaSalvare(sessione, esercizio, 100,
            StatoSerie.Completa, "serie", 0.10, MetricaPrincipale.Mpv, campioni, doppie)));

        Assert.Equal(0, Archivio.NumeroSerie(sessione));
        using var c = new SqliteConnection($"Data Source={Archivio.PercorsoDb};Pooling=False");
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT (SELECT COUNT(*) FROM CampioniSerie) + (SELECT COUNT(*) FROM Ripetizione)";
        Assert.Equal(0L, cmd.ExecuteScalar());
    }

    [Fact]
    public void SerieInesistente_Errore()
    {
        Assert.Throws<KeyNotFoundException>(() => Archivio.LeggiSerie(12345));
    }
}
