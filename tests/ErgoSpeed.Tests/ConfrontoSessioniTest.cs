using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class ConfrontoSessioniTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();
    private readonly long _atleta;
    private readonly long _a;
    private readonly long _b;

    public ConfrontoSessioniTest()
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

    [Fact]
    public void CarichiDiEntrambe_MiglioreEDifferenzaPerCarico()
    {
        Serie(_a, Squat, 100, (Rip(1, 0.70, vEccentrica: 0.4), false), (Rip(2, 0.75, vEccentrica: 0.6), false));
        Serie(_a, Squat, 120, (Rip(1, 0.55), false));
        Serie(_b, Squat, 100, (Rip(1, 0.80, vEccentrica: 0.45), false), (Rip(2, 0.95), true));
        Serie(_b, Squat, 140, (Rip(1, 0.45), false));

        var esito = new ConfrontoSessioni(_db.Archivio).Calcola(_a, _b, Squat, MetricaPrincipale.Mpv);

        Assert.Equal((_a, _b), (esito.A.Id, esito.B.Id));
        Assert.Equal(new[] { 100.0, 120, 140 }, esito.Righe.Select(r => r.CaricoKg));
        var cento = esito.Righe[0];
        Assert.Equal((0.75, 0.80), (cento.MiglioreA, cento.MiglioreB));
        Assert.Equal(0.05, cento.DifferenzaMs, 9);
        Assert.Equal(0.05 / 0.75, cento.DifferenzaPercento, 9);
        Assert.Equal(0.5, cento.EccentricaA, 9);
        Assert.Equal(0.45, cento.EccentricaB, 9);
        Assert.True(double.IsNaN(esito.Righe[1].MiglioreB));
        Assert.True(double.IsNaN(esito.Righe[1].DifferenzaMs));
        Assert.True(double.IsNaN(esito.Righe[2].MiglioreA));
    }

    [Fact]
    public void EsercizioSoloInUnaSessione_AltraColonnaVuota()
    {
        Serie(_a, Squat, 100, (Rip(1, 0.70), false));
        Serie(_b, _db.Esercizio("Panca piana").Id, 60, (Rip(1, 0.9), false));

        var esito = new ConfrontoSessioni(_db.Archivio).Calcola(_a, _b, Squat, MetricaPrincipale.Mpv);

        var riga = Assert.Single(esito.Righe);
        Assert.Equal(0.70, riga.MiglioreA);
        Assert.True(double.IsNaN(riga.MiglioreB));
        Assert.True(double.IsNaN(riga.EccentricaB));
    }

    [Fact]
    public void SerieSenzaMpvNeEccentrica_ConMpvVuoto_ConVelocitaMediaValori()
    {
        var senzaMpv = new Ripetizione(1, new MisureFase(VersoFase.Concentrica, 0, 500, 0.6, 0.66, 1.1, 0.2, 300),
            new MisurePropulsive(double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN), null);
        Serie(_a, Squat, 100, (senzaMpv, false));
        Serie(_b, Squat, 100, (Rip(1, 0.8, vMedia: 0.7), false));
        var confronto = new ConfrontoSessioni(_db.Archivio);

        var conMpv = confronto.Calcola(_a, _b, Squat, MetricaPrincipale.Mpv).Righe.Single();
        var conMedia = confronto.Calcola(_a, _b, Squat, MetricaPrincipale.VelocitaMedia).Righe.Single();

        Assert.True(double.IsNaN(conMpv.MiglioreA));
        Assert.True(double.IsNaN(conMpv.EccentricaA));
        Assert.Equal((0.66, 0.7), (conMedia.MiglioreA, conMedia.MiglioreB));
        Assert.Equal(0.04, conMedia.DifferenzaMs, 9);
    }

    [Fact]
    public void AtletiDiversi_Rifiutato()
    {
        long altro = _db.Archivio.CreaAtleta("Anna", "Bianchi");
        long sessioneAltro = _db.Archivio.CreaSessione(altro, new DateTime(2026, 12, 2), 60);

        var errore = Assert.Throws<ArgumentException>(
            () => new ConfrontoSessioni(_db.Archivio).Calcola(_a, sessioneAltro, Squat, MetricaPrincipale.Mpv));

        Assert.Contains("stesso atleta", errore.Message);
    }
}
