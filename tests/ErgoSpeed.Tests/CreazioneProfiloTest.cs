using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class CreazioneProfiloTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();
    private readonly long _atleta;
    private readonly long _sessione;

    public CreazioneProfiloTest()
    {
        _atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        _sessione = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 11, 12, 18, 0, 0), 80, TipoSessione.Profilo);
    }

    public void Dispose() => _db.Dispose();

    private Esercizio Squat => _db.Esercizio("Squat");

    /// <summary>Ripetizione con MPV e velocità media date; forza media propulsiva da F = 2000 − 1000·MPV.</summary>
    private static Ripetizione Rip(int numero, double mpv, double vMedia, bool conPropulsiva = true) =>
        new(numero,
            new MisureFase(VersoFase.Concentrica, 0, 500, 0.5, vMedia, vMedia * 1.8, 0.2, 300),
            conPropulsiva
                ? new MisurePropulsive(0.4, 0.8, mpv, 2000 - 1000 * mpv, 1000, 2000)
                : new MisurePropulsive(double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN),
            null);

    private void Serie(double carico, params (Ripetizione Rip, bool Esclusa)[] ripetizioni) =>
        Serie(Squat.Id, carico, ripetizioni);

    private void Serie(long esercizio, double carico, params (Ripetizione Rip, bool Esclusa)[] ripetizioni) =>
        _db.Archivio.SalvaSerie(new SerieDaSalvare(_sessione, esercizio, carico, StatoSerie.Completa, "serie", 0.1,
            MetricaPrincipale.Mpv, [], ripetizioni.Select(r => new RipetizioneArchiviata(r.Rip, r.Esclusa, 0)).ToList()));

    [Fact]
    public void TreCarichi_ProfiliCaricoEForzaVelocitaSalvatiConLaDataDellaSessione()
    {
        // MPV migliore per carico: 60 → 1,0; 100 → 0,8; 140 → 0,6 (v = 1,3 − 0,005·carico; 1RM a 0,30 = 200 kg)
        Serie(60, (Rip(1, 0.95, 0.80), false), (Rip(2, 1.0, 0.85), false));
        Serie(100, (Rip(1, 0.8, 0.70), false), (Rip(2, 0.95, 0.9), true));
        Serie(140, (Rip(1, 0.6, 0.50), false));

        var esito = new CreazioneProfilo(_db.Archivio).Crea(_sessione, Squat, MetricaPrincipale.Mpv);

        Assert.Null(esito.AvvisoForzaVelocita);
        var p = esito.Profilo;
        Assert.Equal((_atleta, Squat.Id, new DateTime(2026, 11, 12, 18, 0, 0), (long?)_sessione),
            (p.AtletaId, p.EsercizioId, p.Data, p.SessioneId));
        Assert.Equal(-0.005, p.CaricoVelocita.B, 9);
        Assert.Equal(200, p.CaricoVelocita.UnoRmKg, 6);
        Assert.Equal(1, p.CaricoVelocita.R2, 9);
        Assert.Equal(2000, p.ForzaVelocita!.F0N, 6);
        Assert.Equal(2, p.ForzaVelocita.V0Ms, 6);
        Assert.Equal(80, p.ForzaVelocita.MassaCorporeaKg);
        Assert.Equal(p.Id, _db.Archivio.UltimoProfilo(_atleta, Squat.Id)!.Id);
    }

    [Fact]
    public void SessioneConProfiloGiaCreato_ErroreENessunDoppione()
    {
        Serie(60, (Rip(1, 1.0, 0.85), false));
        Serie(100, (Rip(1, 0.8, 0.70), false));
        Serie(140, (Rip(1, 0.6, 0.50), false));
        var creazione = new CreazioneProfilo(_db.Archivio);
        creazione.Crea(_sessione, Squat, MetricaPrincipale.Mpv);

        var errore = Assert.Throws<ArgumentException>(() => creazione.Crea(_sessione, Squat, MetricaPrincipale.Mpv));

        Assert.Contains("già", errore.Message);
        Assert.Single(_db.Archivio.Profili(_atleta, Squat.Id));
    }

    [Fact]
    public void MenoDiTreCarichi_ErroreENienteSalvato()
    {
        Serie(60, (Rip(1, 1.0, 0.85), false));
        Serie(100, (Rip(1, 0.8, 0.70), false));
        Serie(_db.Esercizio("Panca piana").Id, 140, (Rip(1, 0.6, 0.5), false));

        var errore = Assert.Throws<ArgumentException>(
            () => new CreazioneProfilo(_db.Archivio).Crea(_sessione, Squat, MetricaPrincipale.Mpv));

        Assert.Contains("almeno 3 carichi", errore.Message);
        Assert.Empty(_db.Archivio.Profili(_atleta, Squat.Id));
    }

    [Fact]
    public void SerieDaRiepilogoSenzaMpv_ConVelocitaMediaSoloCaricoVelocitaConAvviso()
    {
        Serie(60, (Rip(1, 0, 0.85, conPropulsiva: false), false));
        Serie(100, (Rip(1, 0, 0.65, conPropulsiva: false), false));
        Serie(140, (Rip(1, 0, 0.45, conPropulsiva: false), false));
        var creazione = new CreazioneProfilo(_db.Archivio);

        var errore = Assert.Throws<ArgumentException>(() => creazione.Crea(_sessione, Squat, MetricaPrincipale.Mpv));
        Assert.Contains("velocità media", errore.Message);
        var esito = creazione.Crea(_sessione, Squat, MetricaPrincipale.VelocitaMedia);

        Assert.Equal(MetricaPrincipale.VelocitaMedia, esito.Profilo.CaricoVelocita.Metrica);
        Assert.Null(esito.Profilo.ForzaVelocita);
        Assert.StartsWith("Profilo forza-velocità non calcolato", esito.AvvisoForzaVelocita);
        Assert.Single(_db.Archivio.Profili(_atleta, Squat.Id));
    }
}
