using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class AndamentoSessioniTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();
    private readonly long _atleta;
    private readonly long _a;
    private readonly long _b;

    public AndamentoSessioniTest()
    {
        _atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        _a = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 11, 1, 18, 0, 0), 80);
        _b = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 12, 1, 18, 0, 0), 80);
    }

    public void Dispose() => _db.Dispose();

    private long Squat => _db.Esercizio("Squat").Id;

    /// <summary>Ripetizione con MPV, velocità media concentrica e velocità media eccentrica (null = senza eccentrica).</summary>
    private static Ripetizione Rip(int n, double mpv, double vMedia = 0.7, double? vEccentrica = 0.5) =>
        new(n,
            new MisureFase(VersoFase.Concentrica, 0, 500, 0.6, vMedia, vMedia * 1.8, 0.2, 300),
            new MisurePropulsive(0.4, 0.8, mpv, 1200, 1000, 2000),
            vEccentrica is { } ve ? new MisureFase(VersoFase.Eccentrica, 0, 500, 1.2, ve, ve * 1.6, 0.5, 250) : null);

    private void Serie(long sessione, long esercizio, double carico, params (Ripetizione Rip, bool Esclusa)[] ripetizioni) =>
        _db.Archivio.SalvaSerie(new SerieDaSalvare(sessione, esercizio, carico, StatoSerie.Completa, "serie", 0.1,
            MetricaPrincipale.Mpv, [], ripetizioni.Select(r => new RipetizioneArchiviata(r.Rip, r.Esclusa, 0)).ToList()));

    private Andamento Calcola(string misura, MetricaPrincipale metrica, params long[] sessioni) =>
        new AndamentoSessioni(_db.Archivio).Calcola(sessioni, Squat, AndamentoSessioni.Misure(metrica).Single(m => m.Id == misura));

    [Fact]
    public void TreSessioni_InOrdineDiData_MigliorePerCaricoEVariazioneDallaPrimaAllUltima()
    {
        long c = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 11, 15, 18, 0, 0), 80);
        Serie(_a, Squat, 100, (Rip(1, 0.70), false), (Rip(2, 0.75), false));
        Serie(_a, Squat, 120, (Rip(1, 0.55), false));
        Serie(c, Squat, 100, (Rip(1, 0.78), false));
        Serie(_b, Squat, 100, (Rip(1, 0.90), false), (Rip(2, 0.95), true)); // l'esclusa non conta

        var andamento = Calcola("velocita", MetricaPrincipale.Mpv, _b, _a, c);

        Assert.Equal(new[] { _a, c, _b }, andamento.Sessioni.Select(s => s.Sessione.Id));
        Assert.Equal(new[] { 100.0, 120 }, andamento.Carichi);
        Assert.Equal(new[] { 0.75, 0.78, 0.90 }, Enumerable.Range(0, 3).Select(i => andamento.Valore(i, 100)));
        Assert.Equal(0.15, andamento.Variazione(100)!.Value.Differenza, 9);
        Assert.Equal(0.2, andamento.Variazione(100)!.Value.Frazione, 9);
        Assert.True(double.IsNaN(andamento.Valore(2, 120)));
        Assert.Null(andamento.Variazione(120));
    }

    [Fact]
    public void EsercizioAssenteInUnaSessione_RestaSenzaValori()
    {
        Serie(_a, Squat, 100, (Rip(1, 0.70), false));
        Serie(_b, _db.Esercizio("Panca piana").Id, 60, (Rip(1, 0.9), false));

        var andamento = Calcola("velocita", MetricaPrincipale.Mpv, _a, _b);

        Assert.Equal(2, andamento.Sessioni.Count);
        Assert.Equal(new[] { 100.0 }, andamento.Carichi);
        Assert.True(double.IsNaN(andamento.Valore(1, 100)));
    }

    [Fact]
    public void Misure_MediaDelleRipetizioniOConteggio_VuoteSenzaDati()
    {
        Serie(_a, Squat, 100, (Rip(1, 0.7, vEccentrica: 0.4), false), (Rip(2, 0.7, vEccentrica: 0.6), false));
        Serie(_b, Squat, 100, (Rip(1, double.NaN, vMedia: 0.66, vEccentrica: null), false));

        var eccentrica = Calcola("v_media_ecc", MetricaPrincipale.Mpv, _a, _b);
        Assert.Equal(0.5, eccentrica.Valore(0, 100), 9);
        Assert.True(double.IsNaN(eccentrica.Valore(1, 100)));
        Assert.Equal(2, Calcola("ripetizioni", MetricaPrincipale.Mpv, _a, _b).Valore(0, 100));
        Assert.True(double.IsNaN(Calcola("velocita", MetricaPrincipale.Mpv, _a, _b).Valore(1, 100)));
        Assert.Equal(0.66, Calcola("velocita", MetricaPrincipale.VelocitaMedia, _a, _b).Valore(1, 100));
    }

    [Fact]
    public void AtletiDiversi_Rifiutato()
    {
        long altro = _db.Archivio.CreaAtleta("Anna", "Bianchi");
        long sessioneAltro = _db.Archivio.CreaSessione(altro, new DateTime(2026, 12, 2), 60);

        var errore = Assert.Throws<ArgumentException>(() => Calcola("velocita", MetricaPrincipale.Mpv, _a, sessioneAltro));

        Assert.Contains("stesso atleta", errore.Message);
    }
}
