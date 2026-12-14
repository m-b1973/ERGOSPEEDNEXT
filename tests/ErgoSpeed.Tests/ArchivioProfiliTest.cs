using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class ArchivioProfiliTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();
    private readonly long _atleta;

    public ArchivioProfiliTest() => _atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");

    public void Dispose() => _db.Dispose();

    private Archivio Archivio => _db.Archivio;

    /// <summary>v = 1,5 − 0,008·carico, carichi 60, 100, 140: R² 1, 1RM a 0,30 m/s = 150 kg.</summary>
    internal static ProfiloCaricoVelocita CaricoVelocita(double a = 1.5) =>
        CalcoloProfili.CaricoVelocita(new[] { 60.0, 100, 140 }.Select(c => new PuntoCaricoVelocita(c, a - 0.008 * c)),
            0.30, MetricaPrincipale.Mpv);

    /// <summary>F0 2000 N, V0 2 m/s: F = 2000 − 1000·v.</summary>
    internal static ProfiloForzaVelocita ForzaVelocita() =>
        CalcoloProfili.ForzaVelocita(new[] { (60.0, 1.0), (100, 0.8), (140, 0.6) }
            .Select(p => new PuntoForzaVelocita(p.Item1, 2000 - 1000 * p.Item2, p.Item2)), 80);

    [Fact]
    public void SalvaProfilo_RilettoConPuntiEForzaVelocita()
    {
        long squat = _db.Esercizio("Squat").Id;
        long sessione = Archivio.CreaSessione(_atleta, new DateTime(2026, 11, 12, 18, 0, 0), 80, TipoSessione.Profilo);

        long id = Archivio.SalvaProfilo(_atleta, squat, new DateTime(2026, 11, 12, 18, 0, 0), sessione, CaricoVelocita(),
            ForzaVelocita());

        var letto = Archivio.Profili(_atleta, squat).Single();
        Assert.Equal((id, _atleta, squat, new DateTime(2026, 11, 12, 18, 0, 0), (long?)sessione),
            (letto.Id, letto.AtletaId, letto.EsercizioId, letto.Data, letto.SessioneId));
        var cv = letto.CaricoVelocita;
        Assert.Equal((MetricaPrincipale.Mpv, 60.0, 140.0), (cv.Metrica, cv.CaricoMinKg, cv.CaricoMaxKg));
        Assert.Equal(150, cv.UnoRmKg, 6);
        Assert.Equal(new[] { 60.0, 100, 140 }, cv.Punti.Select(p => p.CaricoKg));
        var fv = letto.ForzaVelocita!;
        Assert.Equal((2000.0, 2.0, 1000.0, 80.0), (Math.Round(fv.F0N, 6), Math.Round(fv.V0Ms, 6), Math.Round(fv.PmaxW, 6), fv.MassaCorporeaKg));
        Assert.Equal(3, fv.Punti.Count);
    }

    [Fact]
    public void SenzaForzaVelocitaECaricoOttimaleNaN_RilettiCosi()
    {
        long squat = _db.Esercizio("Squat").Id;
        var fv = ForzaVelocita() with { CaricoOttimaleKg = double.NaN };

        long soloCv = Archivio.SalvaProfilo(_atleta, squat, new DateTime(2026, 11, 1), null, CaricoVelocita(), null);
        long conNaN = Archivio.SalvaProfilo(_atleta, squat, new DateTime(2026, 11, 2), null, CaricoVelocita(), fv);

        var profili = Archivio.Profili(_atleta, squat);
        Assert.Null(profili.Single(p => p.Id == soloCv).ForzaVelocita);
        Assert.True(double.IsNaN(profili.Single(p => p.Id == conNaN).ForzaVelocita!.CaricoOttimaleKg));
    }

    [Fact]
    public void Profili_DalPiuRecente_UltimoEUltimiPerEsercizio()
    {
        long squat = _db.Esercizio("Squat").Id, panca = _db.Esercizio("Panca piana").Id;
        long vecchio = Archivio.SalvaProfilo(_atleta, squat, new DateTime(2026, 10, 1), null, CaricoVelocita(1.4), null);
        long recente = Archivio.SalvaProfilo(_atleta, squat, new DateTime(2026, 11, 1), null, CaricoVelocita(1.5), null);
        long diPanca = Archivio.SalvaProfilo(_atleta, panca, new DateTime(2026, 9, 1), null, CaricoVelocita(1.6), null);
        long altro = Archivio.CreaAtleta("Anna", "Bianchi");
        Archivio.SalvaProfilo(altro, squat, new DateTime(2026, 12, 1), null, CaricoVelocita(), null);

        Assert.Equal(new[] { recente, vecchio }, Archivio.Profili(_atleta, squat).Select(p => p.Id));
        Assert.Equal(recente, Archivio.UltimoProfilo(_atleta, squat)!.Id);
        Assert.Null(Archivio.UltimoProfilo(_atleta, _db.Esercizio("Stacco da terra").Id));
        Assert.Equal(new[] { recente, diPanca }.Order(), Archivio.UltimiProfili(_atleta).Select(p => p.Id).Order());
    }

    [Fact]
    public void EliminaProfilo_SerieRestaSenzaRiferimento()
    {
        var squat = _db.Esercizio("Squat");
        long id = Archivio.SalvaProfilo(_atleta, squat.Id, new DateTime(2026, 11, 1), null, CaricoVelocita(), ForzaVelocita());
        long sessione = Archivio.CreaSessione(_atleta, DateTime.Now, 80);
        var campioni = Traiettoria.Squat(2).Campioni();
        var misure = AnalisiSerie.Analizza(campioni, new ParametriRilevamento(), 180);
        long serie = Archivio.SalvaSerie(new SerieDaSalvare(sessione, squat.Id, 100, StatoSerie.Completa, "profilo", 0.1,
            MetricaPrincipale.Mpv, campioni, misure.Select(m => new RipetizioneArchiviata(m, false, 0)).ToList(), ProfiloId: id));
        Assert.Equal(id, Archivio.LeggiSerie(serie).ProfiloId);

        Archivio.EliminaProfilo(id);

        Assert.Empty(Archivio.Profili(_atleta, squat.Id));
        Assert.Null(Archivio.LeggiSerie(serie).ProfiloId);
        Assert.Equal("profilo", Archivio.LeggiSerie(serie).Riferimento);
    }

    [Theory]
    [InlineData(0.95, 0.95, false)]
    [InlineData(0.85, 0.95, true)]
    [InlineData(0.95, 0.45, true)]
    [InlineData(0.85, 0.45, true)]
    [InlineData(0.90, 0.90, false)]
    public void PocoAffidabile_BastaUnR2SottoSoglia(double r2Cv, double r2Fv, bool atteso)
    {
        var p = new ProfiloSalvato(1, 1, 1, DateTime.Now, null, CaricoVelocita() with { R2 = r2Cv }, ForzaVelocita() with { R2 = r2Fv });
        Assert.Equal(atteso, p.PocoAffidabile(0.90));
    }

    [Fact]
    public void PocoAffidabile_SenzaForzaVelocita_ContaSoloCaricoVelocita()
    {
        Assert.False(new ProfiloSalvato(1, 1, 1, DateTime.Now, null, CaricoVelocita() with { R2 = 0.95 }, null).PocoAffidabile(0.9));
        Assert.True(new ProfiloSalvato(1, 1, 1, DateTime.Now, null, CaricoVelocita() with { R2 = 0.5 }, null).PocoAffidabile(0.9));
    }

    [Fact]
    public void EliminaProfili_SoloQuelliIndicati()
    {
        long squat = _db.Esercizio("Squat").Id;
        long a = Archivio.SalvaProfilo(_atleta, squat, new DateTime(2026, 11, 1), null, CaricoVelocita(), ForzaVelocita());
        long b = Archivio.SalvaProfilo(_atleta, squat, new DateTime(2026, 11, 2), null, CaricoVelocita(), ForzaVelocita());
        long c = Archivio.SalvaProfilo(_atleta, squat, new DateTime(2026, 11, 3), null, CaricoVelocita(), null);

        Archivio.EliminaProfili([a, c]);

        Assert.Equal([b], Archivio.Profili(_atleta, squat).Select(p => p.Id));
    }

    [Fact]
    public void EliminaSessioneEProfili_TogliePureIlProfiloDellaSessione_GliAltriRestano()
    {
        long squat = _db.Esercizio("Squat").Id;
        long sessione = Archivio.CreaSessione(_atleta, new DateTime(2026, 11, 2), 80, TipoSessione.Profilo);
        long altra = Archivio.CreaSessione(_atleta, new DateTime(2026, 11, 3), 80, TipoSessione.Profilo);
        Archivio.SalvaProfilo(_atleta, squat, new DateTime(2026, 11, 2), sessione, CaricoVelocita(), ForzaVelocita());
        long resta = Archivio.SalvaProfilo(_atleta, squat, new DateTime(2026, 11, 3), altra, CaricoVelocita(), ForzaVelocita());
        long manuale = Archivio.SalvaProfilo(_atleta, squat, new DateTime(2026, 11, 4), null, CaricoVelocita(), null);

        Archivio.EliminaSessioneEProfili(sessione);

        Assert.False(Archivio.EsisteSessione(sessione));
        Assert.True(Archivio.EsisteSessione(altra));
        Assert.Equal([manuale, resta], Archivio.Profili(_atleta, squat).Select(p => p.Id));
    }

    [Fact]
    public void SessioneEliminata_ProfiloResta_AtletaEliminato_ProfiloTolto()
    {
        long squat = _db.Esercizio("Squat").Id;
        long sessione = Archivio.CreaSessione(_atleta, DateTime.Now, 80, TipoSessione.Profilo);
        Archivio.SalvaProfilo(_atleta, squat, DateTime.Now, sessione, CaricoVelocita(), ForzaVelocita());

        Archivio.EliminaSessione(sessione);
        Assert.Null(Archivio.UltimoProfilo(_atleta, squat)!.SessioneId);

        Archivio.EliminaAtleta(_atleta);
        Assert.Empty(Archivio.UltimiProfili(_atleta));
    }

    [Fact]
    public void SessioniPerProfilo_SoloConAlmenoTreCarichiDellEsercizio()
    {
        var squat = _db.Esercizio("Squat");
        var panca = _db.Esercizio("Panca piana");
        long tre = Archivio.CreaSessione(_atleta, new DateTime(2026, 11, 2), 80, TipoSessione.Profilo);
        long due = Archivio.CreaSessione(_atleta, new DateTime(2026, 11, 3), 80);
        long misti = Archivio.CreaSessione(_atleta, new DateTime(2026, 11, 4), 80);
        foreach (double c in new[] { 60.0, 80, 100, 100 }) Serie(tre, squat.Id, c);
        foreach (double c in new[] { 60.0, 80 }) Serie(due, squat.Id, c);
        Serie(misti, squat.Id, 60);
        Serie(misti, panca.Id, 70);
        Serie(misti, panca.Id, 80);
        Archivio.SalvaProfilo(_atleta, squat.Id, new DateTime(2026, 11, 2), tre, CaricoVelocita(), null);

        var elenco = Archivio.SessioniPerProfilo(_atleta, squat.Id);

        var unica = Assert.Single(elenco);
        Assert.Equal((tre, new DateTime(2026, 11, 2), TipoSessione.Profilo, 3, true),
            (unica.SessioneId, unica.DataOra, unica.Tipo, unica.Carichi, unica.ConProfilo));
        Assert.Empty(Archivio.SessioniPerProfilo(_atleta, panca.Id));
    }

    [Fact]
    public void Sessione_ZonaSalvataERiletta_ZonaNonValidaRifiutata()
    {
        long id = Archivio.CreaSessione(_atleta, new DateTime(2026, 12, 8, 10, 0, 0), 80, TipoSessione.Allenamento, null, 70, 80);

        var letta = Archivio.LeggiSessione(id);
        Assert.Equal((70.0, 80.0), (letta.ZonaMinPercento!.Value, letta.ZonaMaxPercento!.Value));
        Assert.Throws<KeyNotFoundException>(() => Archivio.LeggiSessione(999));
        Assert.Throws<ArgumentException>(() => Archivio.CreaSessione(_atleta, DateTime.Now, 80, TipoSessione.Allenamento, null, 80, 70));
        Assert.Throws<ArgumentException>(() => Archivio.CreaSessione(_atleta, DateTime.Now, 80, TipoSessione.Allenamento, null, 30, 70));
        Assert.Throws<ArgumentException>(() => Archivio.CreaSessione(_atleta, DateTime.Now, 80, TipoSessione.Allenamento, null, 70, null));
        Assert.Single(Archivio.Sessioni(new FiltroSessioni()));
    }

    [Fact]
    public void Preferenze_R2Minimo_SalvatoERiletto_NonValidoRifiutato()
    {
        Assert.Equal(0.9, Archivio.LeggiPreferenze().R2Minimo);

        Archivio.SalvaPreferenze(new Preferenze(R2Minimo: 0.95));
        Assert.Equal(0.95, Archivio.LeggiPreferenze().R2Minimo);

        Assert.Throws<ArgumentException>(() => Archivio.SalvaPreferenze(new Preferenze(R2Minimo: 1.2)));
        Archivio.ScriviImpostazione("R2Minimo", "0.2");
        Assert.Equal(0.9, Archivio.LeggiPreferenze().R2Minimo);
    }

    private void Serie(long sessione, long esercizio, double carico)
    {
        var campioni = Traiettoria.Squat(2).Campioni();
        var misure = AnalisiSerie.Analizza(campioni, new ParametriRilevamento(), carico + 80);
        Archivio.SalvaSerie(new SerieDaSalvare(sessione, esercizio, carico, StatoSerie.Completa, "serie", 0.1,
            MetricaPrincipale.Mpv, campioni, misure.Select(m => new RipetizioneArchiviata(m, false, 0)).ToList()));
    }
}
