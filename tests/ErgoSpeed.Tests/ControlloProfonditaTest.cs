using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class ControlloProfonditaTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();
    private readonly long _atleta;

    public ControlloProfonditaTest() => _atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");

    public void Dispose() => _db.Dispose();

    private Esercizio Squat => _db.Esercizio("Squat");

    /// <summary>Ripetizione con MPV e profondità date; forza propulsiva da F = 2000 − 1000·MPV.</summary>
    private static RipetizioneArchiviata Rip(int numero, double mpv, double profonditaMm) =>
        new(new Ripetizione(numero, new MisureFase(VersoFase.Concentrica, 0, 500, 0.5, mpv, mpv * 1.8, 0.2, 300),
            new MisurePropulsive(0.4, 0.8, mpv, 2000 - 1000 * mpv, 1000, 2000), null)
        { EccentricoDaInizialeMm = profonditaMm }, false, 0);

    private long Serie(long sessione, double carico, params RipetizioneArchiviata[] ripetizioni) =>
        _db.Archivio.SalvaSerie(new SerieDaSalvare(sessione, Squat.Id, carico, StatoSerie.Completa, "serie", 0.1,
            MetricaPrincipale.Mpv, [], ripetizioni));

    [Fact]
    public void FuoriTolleranza_SoloChiSiScostaDallaMediana()
    {
        Assert.Equal([2], ControlloProfondita.FuoriTolleranza([300, 310, 380], 30));
        Assert.Empty(ControlloProfondita.FuoriTolleranza([300, 330, 320], 30));
        Assert.Empty(ControlloProfondita.FuoriTolleranza([300, double.NaN], 30));
    }

    [Fact]
    public void Proposto_ObiettivoOppureMedianaPiuMenoTolleranza()
    {
        Assert.Equal(new IntervalloProfondita(270, 330), ControlloProfondita.Proposto(300, [500], 30));
        Assert.Equal(new IntervalloProfondita(280, 340), ControlloProfondita.Proposto(null, [300, 310, 400], 30));
        Assert.Null(ControlloProfondita.Proposto(null, [], 30));
    }

    [Fact]
    public void PerCarico_MediaMinMaxConFiltro()
    {
        var serie = new[]
        {
            new SeriePerProfilo(60, [Rip(1, 1, 300), Rip(2, 1, 320)]),
            new SeriePerProfilo(60, [Rip(1, 1, 400)]),
            new SeriePerProfilo(100, [Rip(1, 0.8, 310)]),
        };
        var tutti = ControlloProfondita.PerCarico(serie);
        Assert.Equal([60.0, 100.0], tutti.Select(p => p.CaricoKg));
        Assert.Equal((340, 300, 400, 3), (tutti[0].MediaMm, tutti[0].MinMm, tutti[0].MaxMm, tutti[0].Ripetizioni));

        var filtrati = ControlloProfondita.PerCarico(serie, new IntervalloProfondita(290, 330));
        Assert.Equal(310, filtrati[0].MediaMm);
    }

    [Fact]
    public void Profilo_ConIntervallo_UsaSoloLeRipetizioniDentroELoRicordaNeiRicalcoli()
    {
        long sessione = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 12, 20, 18, 0, 0), 80, TipoSessione.Profilo);
        // a 60 kg la ripetizione veloce è poco profonda (200 mm): fuori dall'intervallo non deve contare
        Serie(sessione, 60, Rip(1, 1.0, 300), Rip(2, 1.3, 200));
        long serie100 = Serie(sessione, 100, Rip(1, 0.8, 305));
        Serie(sessione, 140, Rip(1, 0.6, 295));
        var intervallo = new IntervalloProfondita(270, 330);

        var profilo = new CreazioneProfilo(_db.Archivio).Crea(sessione, Squat, MetricaPrincipale.Mpv, intervallo).Profilo;

        Assert.Equal(200, profilo.CaricoVelocita.UnoRmKg, 6); // v = 1,3 − 0,005·carico senza la ripetizione da 200 mm
        Assert.Equal(intervallo, _db.Archivio.LeggiProfilo(profilo.Id)!.Profondita);

        var correzione = new CorrezioneSerie(_db.Archivio);
        correzione.Applica(correzione.Prepara(new RichiestaCorrezione(serie100, Squat.Id, 100, 82), new DateTime(2026, 12, 24)));
        var dopo = _db.Archivio.LeggiProfilo(profilo.Id)!;
        Assert.Equal(intervallo, dopo.Profondita);
        Assert.Equal(200, dopo.CaricoVelocita.UnoRmKg, 6);
    }

    [Fact]
    public void Andamento_SegnalaLaSessioneConProfonditaDiversa()
    {
        long a = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 12, 1), 80);
        long b = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 12, 8), 80);
        long c = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 12, 15), 80);
        Serie(a, 60, Rip(1, 1, 300));
        Serie(b, 60, Rip(1, 1, 310));
        Serie(c, 60, Rip(1, 1, 380), Rip(2, 1, 400));
        var calcolo = new AndamentoSessioni(_db.Archivio);

        var andamento = calcolo.Calcola([a, b, c], Squat.Id, AndamentoSessioni.Misure(MetricaPrincipale.Mpv)[0]);

        var fuori = Assert.Single(andamento.ProfonditaFuori(30));
        Assert.Equal((60.0, 2, 390.0, 310.0), fuori);
    }

    [Fact]
    public void Preferenze_TolleranzaSalvataEControllata()
    {
        _db.Archivio.SalvaPreferenze(new Preferenze(ToleranzaProfonditaMm: 45));
        Assert.Equal(45, _db.Archivio.LeggiPreferenze().ToleranzaProfonditaMm);
        Assert.Throws<ArgumentException>(() => _db.Archivio.SalvaPreferenze(new Preferenze(ToleranzaProfonditaMm: 2)));
    }
}
