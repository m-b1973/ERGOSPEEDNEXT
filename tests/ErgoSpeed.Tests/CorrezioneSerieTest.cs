using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class CorrezioneSerieTest : IDisposable
{
    private static readonly DateTime Oggi = new(2026, 12, 24);
    private readonly DatabaseTemporaneo _db = new();
    private readonly long _atleta;
    private readonly long _sessione;
    private readonly CorrezioneSerie _correzione;

    public CorrezioneSerieTest()
    {
        _atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        _sessione = _db.Archivio.CreaSessione(_atleta, new DateTime(2026, 12, 20, 18, 0, 0), 80);
        _correzione = new CorrezioneSerie(_db.Archivio);
    }

    public void Dispose() => _db.Dispose();

    private Esercizio Squat => _db.Esercizio("Squat");

    private long NuovoEsercizio(string nome) => _db.Archivio.CreaEsercizio(Squat with { Nome = nome });

    /// <summary>Squat in piedi a 700 mm: prima `prime` ripetizioni fino a fondoPrime, poi `seconde` fino a fondoSeconde.</summary>
    private static List<Campione> Squat2(int prime, double fondoPrime, int seconde = 0, double fondoSeconde = 100)
    {
        var t = new Traiettoria(700).Fermo(0.5);
        for (int k = 0; k < prime + seconde; k++)
            t.VaiA(k < prime ? fondoPrime : fondoSeconde, 0.8).Fermo(0.3).VaiA(700, 0.6).Fermo(0.8);
        return t.Fermo(0.5).Campioni();
    }

    /// <summary>Salva una serie dai campioni come fa l'importazione dei grezzi; escluse = numeri delle ripetizioni escluse.</summary>
    private long Salva(long esercizioId, double carico, List<Campione> campioni, params int[] escluse)
    {
        var esercizio = _db.Archivio.Esercizi().Single(e => e.Id == esercizioId);
        var parametri = ParametriEsercizio.Da(esercizio, _db.Archivio.LeggiRilevamento());
        double massa = carico + esercizio.QuotaMassaCorporea * 80;
        var misure = AnalisiSerie.Analizza(campioni, parametri, massa);
        var imp = new ImpostazioniSerie(parametri, carico, massa, MetricaPrincipale.Mpv, new Analysis.Profili.ImpostazioniPerdita(0.1));
        var valutate = ValutazionePerdita.Valuta(misure, escluse.ToHashSet(), imp);
        return _db.Archivio.SalvaSerie(new SerieDaSalvare(_sessione, esercizioId, carico, StatoSerie.Completa, "serie", 0.1,
            MetricaPrincipale.Mpv, campioni,
            valutate.Select(v => new RipetizioneArchiviata(v.Misure, v.Esclusa, v.Perdita?.Perdita)).ToList()));
    }

    /// <summary>Serie senza campioni (come da riepilogo): MPV data, forza propulsiva da F = 2000 − 1000·MPV.</summary>
    private long SalvaSenzaCampioni(long esercizioId, double carico, double mpv)
    {
        var rip = new Ripetizione(1, new MisureFase(VersoFase.Concentrica, 0, 500, 0.5, mpv, mpv * 1.8, 0.2, 300),
            new MisurePropulsive(0.4, 0.8, mpv, 2000 - 1000 * mpv, 1000, 2000), null);
        return _db.Archivio.SalvaSerie(new SerieDaSalvare(_sessione, esercizioId, carico, StatoSerie.Completa, "serie", 0.1,
            MetricaPrincipale.Mpv, [], [new RipetizioneArchiviata(rip, false, 0)]));
    }

    [Fact]
    public void Carico_RicalcolaLeForzeTieneLeEsclusioniESegnaLaCorrezione()
    {
        long id = Salva(Squat.Id, 40, Squat2(3, 300), escluse: 2);
        var prima = _db.Archivio.LeggiSerie(id);

        var anteprima = _correzione.Prepara(new RichiestaCorrezione(id, Squat.Id, 70, 80), Oggi);
        Assert.Contains(anteprima.Cambiamenti, t => t.Contains("carico 40 kg → 70 kg"));
        Assert.Equal(40, _db.Archivio.LeggiSerie(id).CaricoKg); // l'anteprima non scrive
        _correzione.Applica(anteprima);

        var dopo = _db.Archivio.LeggiSerie(id);
        Assert.Equal(70, dopo.CaricoKg);
        Assert.Equal(3, dopo.Ripetizioni.Count);
        Assert.True(dopo.Ripetizioni[1].Esclusa);
        Assert.True(dopo.Ripetizioni[0].Misure.Propulsiva.ForzaMediaN > prima.Ripetizioni[0].Misure.Propulsiva.ForzaMediaN + 200);
        Assert.Equal(prima.Ripetizioni[0].Misure.Propulsiva.MpvMs, dopo.Ripetizioni[0].Misure.Propulsiva.MpvMs, 9);
        Assert.Equal("24/12/2026: carico 40 kg → 70 kg", dopo.Correzioni);
        Assert.Equal(dopo.Correzioni, _db.Archivio.SerieDellaSessione(_sessione).Single().Correzioni);
    }

    [Fact]
    public void NessunCambiamento_NienteDaFare()
    {
        long id = Salva(Squat.Id, 40, Squat2(2, 300));
        Assert.True(_correzione.Prepara(new RichiestaCorrezione(id, Squat.Id, 40, 80), Oggi).NienteDaFare);
    }

    [Fact]
    public void Esercizio_AncheAlleAltreSerieDelloStessoEsercizio_LaPancaResta()
    {
        long a = Salva(Squat.Id, 40, Squat2(2, 300));
        long panca = SalvaSenzaCampioni(_db.Esercizio("Panca piana").Id, 50, 0.6);
        long b = Salva(Squat.Id, 60, Squat2(2, 300));
        long squat90 = NuovoEsercizio("Squat 90°");

        _correzione.Applica(_correzione.Prepara(new RichiestaCorrezione(a, squat90, 40, 80, EsercizioAncheAlleAltre: true), Oggi));

        Assert.Equal(squat90, _db.Archivio.LeggiSerie(a).EsercizioId);
        Assert.Equal(squat90, _db.Archivio.LeggiSerie(b).EsercizioId);
        Assert.Equal(60, _db.Archivio.LeggiSerie(b).CaricoKg);
        Assert.Equal(_db.Esercizio("Panca piana").Id, _db.Archivio.LeggiSerie(panca).EsercizioId);
        Assert.Null(_db.Archivio.LeggiSerie(panca).Correzioni);
    }

    [Fact]
    public void Massa_CambiaSessioneStoricoESerie()
    {
        long id = Salva(Squat.Id, 40, Squat2(2, 300));
        double forzaPrima = _db.Archivio.LeggiSerie(id).Ripetizioni[0].Misure.Propulsiva.ForzaMediaN;

        var anteprima = _correzione.Prepara(new RichiestaCorrezione(id, Squat.Id, 40, 85), Oggi);
        Assert.Contains(anteprima.Cambiamenti, t => t.StartsWith("Massa corporea della sessione: 80 kg → 85 kg"));
        _correzione.Applica(anteprima);

        Assert.Equal(85, _db.Archivio.LeggiSessione(_sessione).MassaCorporeaKg);
        Assert.Equal(85, _db.Archivio.StoricoMassa(_atleta).Single().Kg);
        var dopo = _db.Archivio.LeggiSerie(id);
        Assert.True(dopo.Ripetizioni[0].Misure.Propulsiva.ForzaMediaN > forzaPrima + 30);
        Assert.Equal("24/12/2026: massa corporea 80 kg → 85 kg", dopo.Correzioni);
    }

    [Fact]
    public void Profilo_SiRicalcolaSulPostoConLoStessoId()
    {
        // v = 1,3 − 0,005·carico: 1RM a 0,30 m/s = 200 kg
        SalvaSenzaCampioni(Squat.Id, 60, 1.0);
        long serie100 = SalvaSenzaCampioni(Squat.Id, 100, 0.8);
        SalvaSenzaCampioni(Squat.Id, 140, 0.6);
        var profilo = new CreazioneProfilo(_db.Archivio).Crea(_sessione, Squat, MetricaPrincipale.Mpv).Profilo;
        Assert.Equal(200, profilo.CaricoVelocita.UnoRmKg, 6);

        var anteprima = _correzione.Prepara(new RichiestaCorrezione(serie100, Squat.Id, 110, 80), Oggi);
        Assert.Contains(anteprima.Cambiamenti, t => t.StartsWith("Profilo di Squat: 1RM 200 kg →"));
        _correzione.Applica(anteprima);

        var dopo = _db.Archivio.LeggiProfilo(profilo.Id)!;
        Assert.NotEqual(200, dopo.CaricoVelocita.UnoRmKg, 3);
        Assert.Contains(dopo.CaricoVelocita.Punti, p => p.CaricoKg == 110);
        Assert.NotNull(dopo.ForzaVelocita);
    }

    [Fact]
    public void Profilo_NonPiuCalcolabile_VieneEliminato()
    {
        SalvaSenzaCampioni(Squat.Id, 60, 1.0);
        long serie100 = SalvaSenzaCampioni(Squat.Id, 100, 0.8);
        SalvaSenzaCampioni(Squat.Id, 140, 0.6);
        var profilo = new CreazioneProfilo(_db.Archivio).Crea(_sessione, Squat, MetricaPrincipale.Mpv).Profilo;

        var anteprima = _correzione.Prepara(new RichiestaCorrezione(serie100, NuovoEsercizio("Squat 90°"), 100, 80), Oggi);
        Assert.Contains(anteprima.Avvisi, t => t.Contains("verrà eliminato"));
        _correzione.Applica(anteprima);

        Assert.Null(_db.Archivio.LeggiProfilo(profilo.Id));
    }

    [Fact]
    public void Divisione_DueSerieConEsercizioCaricoEProfonditaPropri_LeSeguentiScalano()
    {
        long mista = Salva(Squat.Id, 40, Squat2(3, 400, 3, 100));
        long seguente = Salva(Squat.Id, 60, Squat2(2, 300));
        long squat90 = NuovoEsercizio("Squat 90°"), profondo = NuovoEsercizio("Squat profondo");
        Assert.Equal(6, _db.Archivio.LeggiSerie(mista).Ripetizioni.Count);

        var anteprima = _correzione.PreparaDivisione(mista, 3, new ParteDivisione(squat90, 40), new ParteDivisione(profondo, 40), Oggi);
        Assert.DoesNotContain(anteprima.Avvisi, t => t.Contains("invece di"));
        _correzione.Applica(anteprima);

        var elenco = _db.Archivio.SerieDellaSessione(_sessione);
        Assert.Equal([1, 2, 3], elenco.Select(s => s.Ordine));
        Assert.Equal([mista, elenco[1].Id, seguente], elenco.Select(s => s.Id));
        Assert.Equal([squat90, profondo, Squat.Id], elenco.Select(s => s.EsercizioId));
        Assert.Equal(mista, elenco[0].DivisaDa);
        Assert.Equal(mista, elenco[1].DivisaDa);

        var prima = _db.Archivio.LeggiSerie(mista);
        var seconda = _db.Archivio.LeggiSerie(elenco[1].Id);
        Assert.Equal(3, prima.Ripetizioni.Count);
        Assert.Equal(3, seconda.Ripetizioni.Count);
        Assert.All(prima.Ripetizioni, r => Assert.InRange(r.Misure.EccentricoDaInizialeMm, 280, 320));
        Assert.All(seconda.Ripetizioni, r => Assert.InRange(r.Misure.EccentricoDaInizialeMm, 580, 620));
        Assert.Equal([1, 2, 3], seconda.Ripetizioni.Select(r => r.Misure.Numero));
        Assert.True(prima.Campioni[^1].TempoS < seconda.Campioni[0].TempoS);
        Assert.Contains("divisa dopo la ripetizione 3", prima.Correzioni);
    }

    [Fact]
    public void Divisione_PuntoNonValido_Errore()
    {
        long id = Salva(Squat.Id, 40, Squat2(3, 300));
        var parte = new ParteDivisione(Squat.Id, 40);
        Assert.Throws<ArgumentException>(() => _correzione.PreparaDivisione(id, 0, parte, parte, Oggi));
        Assert.Throws<ArgumentException>(() => _correzione.PreparaDivisione(id, 3, parte, parte, Oggi));
    }

    [Fact]
    public void Unione_RimetteInsiemeLeDueParti()
    {
        long mista = Salva(Squat.Id, 40, Squat2(3, 400, 3, 100));
        long seguente = Salva(Squat.Id, 60, Squat2(2, 300));
        _correzione.Applica(_correzione.PreparaDivisione(mista, 3, new ParteDivisione(Squat.Id, 40),
            new ParteDivisione(Squat.Id, 50), Oggi));
        long seconda = _db.Archivio.SerieDellaSessione(_sessione)[1].Id;
        Assert.Equal(mista, CorrezioneSerie.CompagnaDiUnione(_db.Archivio.SerieDellaSessione(_sessione), seconda)!.Id);
        Assert.Null(CorrezioneSerie.CompagnaDiUnione(_db.Archivio.SerieDellaSessione(_sessione), seguente));

        var anteprima = _correzione.PreparaUnione(seconda, Oggi);
        Assert.Contains(anteprima.Avvisi, t => t.Contains("50 kg"));
        _correzione.Applica(anteprima);

        var elenco = _db.Archivio.SerieDellaSessione(_sessione);
        Assert.Equal([mista, seguente], elenco.Select(s => s.Id));
        Assert.Equal([1, 2], elenco.Select(s => s.Ordine));
        var unita = _db.Archivio.LeggiSerie(mista);
        Assert.Equal(6, unita.Ripetizioni.Count);
        Assert.Equal(40, unita.CaricoKg);
        Assert.Equal(2, unita.Correzioni!.Split('\n').Length);
    }

    [Fact]
    public void Divisione_SenzaCampioni_DivideLeRipetizioni()
    {
        var ripetizioni = Enumerable.Range(1, 4).Select(n => new RipetizioneArchiviata(
            new Ripetizione(n, new MisureFase(VersoFase.Concentrica, double.NaN, 500, 0.5, 0.8, 1.4, 0.2, 300),
                new MisurePropulsive(double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN), null),
            false, 0)).ToList();
        long id = _db.Archivio.SalvaSerie(new SerieDaSalvare(_sessione, Squat.Id, 40, StatoSerie.Completa, "importato", 0.1,
            MetricaPrincipale.VelocitaMedia, [], ripetizioni, OrigineSerie.ImportataRiepilogo));

        _correzione.Applica(_correzione.PreparaDivisione(id, 1, new ParteDivisione(Squat.Id, 40), new ParteDivisione(Squat.Id, 40), Oggi));

        var elenco = _db.Archivio.SerieDellaSessione(_sessione);
        Assert.Equal([1, 3], elenco.Select(s => _db.Archivio.LeggiSerie(s.Id).Ripetizioni.Count));
        Assert.All(elenco, s => Assert.Equal(OrigineSerie.ImportataRiepilogo, s.Origine));
    }
}
