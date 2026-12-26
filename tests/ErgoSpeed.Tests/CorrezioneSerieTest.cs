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

    /// <summary>Le ripetizioni del gruppo della serie com'è adesso, da modificare.</summary>
    private List<RipetizioneDaModificare> Ripetizioni(long serieId) =>
        CorrezioneSerie.Gruppo(_db.Archivio.SerieDellaSessione(_sessione), serieId)
            .SelectMany(r => _db.Archivio.LeggiSerie(r.Id, conCampioni: false).Ripetizioni
                .Select(x => new RipetizioneDaModificare(r.Id, x.Misure.Numero, r.EsercizioId, r.CaricoKg, x.Esclusa)))
            .ToList();

    /// <summary>Assegna esercizio e carico alle ripetizioni da..a (indici da 0, estremi compresi).</summary>
    private static void Assegna(List<RipetizioneDaModificare> r, int da, int a, long esercizio, double carico)
    {
        for (int i = da; i <= a; i++) r[i] = r[i] with { EsercizioId = esercizio, CaricoKg = carico };
    }

    [Fact]
    public void Carico_RicalcolaLeForzeTieneLeEsclusioniESegnaLaCorrezione()
    {
        long id = Salva(Squat.Id, 40, Squat2(3, 300), escluse: 2);
        var prima = _db.Archivio.LeggiSerie(id);
        var r = Ripetizioni(id);
        Assegna(r, 0, 2, Squat.Id, 70);

        var anteprima = _correzione.PreparaModifica(r, Oggi);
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
        Assert.True(_correzione.PreparaModifica(Ripetizioni(id), Oggi).NienteDaFare);
    }

    [Fact]
    public void Esclusione_DopoIlSalvataggio_PerditaSenzaQuellaRipetizione()
    {
        long id = Salva(Squat.Id, 40, Squat2(3, 300));
        var r = Ripetizioni(id);
        r[1] = r[1] with { Esclusa = true };

        var anteprima = _correzione.PreparaModifica(r, Oggi);
        Assert.Equal(["Serie 1: esclusa la ripetizione 2"], anteprima.Cambiamenti);
        _correzione.Applica(anteprima);

        var dopo = _db.Archivio.LeggiSerie(id);
        Assert.Equal([false, true, false], dopo.Ripetizioni.Select(x => x.Esclusa));
        Assert.Null(dopo.Ripetizioni[1].Perdita);
    }

    [Fact]
    public void Esclusione_InUnaSerieDiUnaVersionePrecedente_TieneLeMisureSalvate()
    {
        // salvata "da una versione precedente": una ripetizione in più di quante ne darebbe l'analisi di oggi
        long id = Salva(Squat.Id, 40, Squat2(3, 300));
        var salvata = _db.Archivio.LeggiSerie(id);
        var finta = salvata.Ripetizioni[0] with { Misure = salvata.Ripetizioni[0].Misure with { Numero = 4 } };
        _db.Archivio.ApplicaCorrezione(new CorrezioneArchivio(_sessione, Riscritte:
        [
            new SerieRiscritta(id, Squat.Id, 40, "serie", null, [.. salvata.Ripetizioni, finta]),
        ]));
        var r = Ripetizioni(id);
        Assert.Equal(4, r.Count);
        r[3] = r[3] with { Esclusa = true };

        var anteprima = _correzione.PreparaModifica(r, Oggi);
        Assert.Empty(anteprima.Avvisi);
        _correzione.Applica(anteprima);

        var dopo = _db.Archivio.LeggiSerie(id);
        Assert.Equal([false, false, false, true], dopo.Ripetizioni.Select(x => x.Esclusa));
    }

    [Fact]
    public void Massa_CambiaSessioneStoricoESerie()
    {
        long id = Salva(Squat.Id, 40, Squat2(2, 300));
        double forzaPrima = _db.Archivio.LeggiSerie(id).Ripetizioni[0].Misure.Propulsiva.ForzaMediaN;

        var anteprima = _correzione.PreparaMassa(_sessione, 85, Oggi);
        Assert.Contains(anteprima.Cambiamenti, t => t.StartsWith("Massa corporea della sessione: 80 kg → 85 kg"));
        _correzione.Applica(anteprima);

        Assert.Equal(85, _db.Archivio.LeggiSessione(_sessione).MassaCorporeaKg);
        Assert.Equal(85, _db.Archivio.StoricoMassa(_atleta).Single().Kg);
        var dopo = _db.Archivio.LeggiSerie(id);
        Assert.True(dopo.Ripetizioni[0].Misure.Propulsiva.ForzaMediaN > forzaPrima + 30);
        Assert.Equal("24/12/2026: massa corporea 80 kg → 85 kg", dopo.Correzioni);
        Assert.True(_correzione.PreparaMassa(_sessione, 85, Oggi).NienteDaFare);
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
        var r = Ripetizioni(serie100);
        Assegna(r, 0, 0, Squat.Id, 110);

        var anteprima = _correzione.PreparaModifica(r, Oggi);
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
        var r = Ripetizioni(serie100);
        Assegna(r, 0, 0, NuovoEsercizio("Squat 90°"), 100);

        var anteprima = _correzione.PreparaModifica(r, Oggi);
        Assert.Contains(anteprima.Avvisi, t => t.Contains("verrà eliminato"));
        _correzione.Applica(anteprima);

        Assert.Null(_db.Archivio.LeggiProfilo(profilo.Id));
    }

    [Fact]
    public void Divisione_AssegnandoEserciziDiversi_DueSerieConProfonditaProprie()
    {
        long mista = Salva(Squat.Id, 40, Squat2(3, 400, 3, 100));
        long seguente = Salva(Squat.Id, 60, Squat2(2, 300));
        long squat90 = NuovoEsercizio("Squat 90°"), profondo = NuovoEsercizio("Squat profondo");
        var r = Ripetizioni(mista);
        Assert.Equal(6, r.Count);
        Assegna(r, 0, 2, squat90, 40);
        Assegna(r, 3, 5, profondo, 40);

        var anteprima = _correzione.PreparaModifica(r, Oggi);
        Assert.Contains("La serie 1 diventa 2 serie", anteprima.Cambiamenti);
        Assert.DoesNotContain(anteprima.Avvisi, t => t.Contains("invece di"));
        _correzione.Applica(anteprima);

        var elenco = _db.Archivio.SerieDellaSessione(_sessione);
        Assert.Equal([1, 2, 3], elenco.Select(s => s.Ordine));
        Assert.Equal([mista, elenco[1].Id, seguente], elenco.Select(s => s.Id));
        Assert.Equal([squat90, profondo, Squat.Id], elenco.Select(s => s.EsercizioId));
        Assert.Equal(mista, elenco[0].DivisaDa);
        Assert.Equal(mista, elenco[1].DivisaDa);
        Assert.Null(elenco[2].DivisaDa);

        var prima = _db.Archivio.LeggiSerie(mista);
        var seconda = _db.Archivio.LeggiSerie(elenco[1].Id);
        Assert.Equal(3, prima.Ripetizioni.Count);
        Assert.Equal(3, seconda.Ripetizioni.Count);
        Assert.All(prima.Ripetizioni, x => Assert.InRange(x.Misure.EccentricoDaInizialeMm, 280, 320));
        Assert.All(seconda.Ripetizioni, x => Assert.InRange(x.Misure.EccentricoDaInizialeMm, 580, 620));
        Assert.Equal([1, 2, 3], seconda.Ripetizioni.Select(x => x.Misure.Numero));
        Assert.True(prima.Campioni[^1].TempoS < seconda.Campioni[0].TempoS);
        Assert.Contains("parte 1 di 2", prima.Correzioni);
    }

    [Fact]
    public void Divisione_InTreParti_LeSeguentiScalanoDiDuePosti()
    {
        long mista = Salva(Squat.Id, 40, Squat2(2, 400, 4, 100));
        long seguente = Salva(Squat.Id, 60, Squat2(2, 300));
        var r = Ripetizioni(mista);
        Assegna(r, 2, 3, Squat.Id, 50);
        Assegna(r, 4, 5, Squat.Id, 60);

        _correzione.Applica(_correzione.PreparaModifica(r, Oggi));

        var elenco = _db.Archivio.SerieDellaSessione(_sessione);
        Assert.Equal([40.0, 50, 60, 60], elenco.Select(s => s.CaricoKg));
        Assert.Equal(seguente, elenco[3].Id);
        Assert.Equal([1, 2, 3, 4], elenco.Select(s => s.Ordine));
        Assert.Equal(3, CorrezioneSerie.Gruppo(elenco, elenco[1].Id).Count);
        Assert.Single(CorrezioneSerie.Gruppo(elenco, seguente));
    }

    [Fact]
    public void Riunione_RiportandoGliStessiValori_TornaUnaSerie()
    {
        long mista = Salva(Squat.Id, 40, Squat2(3, 400, 3, 100));
        long seguente = Salva(Squat.Id, 60, Squat2(2, 300));
        var r = Ripetizioni(mista);
        Assegna(r, 3, 5, Squat.Id, 50);
        _correzione.Applica(_correzione.PreparaModifica(r, Oggi));
        long seconda = _db.Archivio.SerieDellaSessione(_sessione)[1].Id;

        var gruppo = Ripetizioni(seconda);
        Assert.Equal(6, gruppo.Count);
        Assegna(gruppo, 0, 5, Squat.Id, 40);
        var anteprima = _correzione.PreparaModifica(gruppo, Oggi);
        Assert.Contains("Le serie 1–2 tornano a essere una sola serie", anteprima.Cambiamenti);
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
    public void RipetizioniCheNonCorrispondono_Errore()
    {
        long id = Salva(Squat.Id, 40, Squat2(3, 300));
        var r = Ripetizioni(id);
        r.RemoveAt(2);
        Assert.Throws<ArgumentException>(() => _correzione.PreparaModifica(r, Oggi));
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
        var r = Ripetizioni(id);
        Assegna(r, 1, 3, Squat.Id, 45);

        _correzione.Applica(_correzione.PreparaModifica(r, Oggi));

        var elenco = _db.Archivio.SerieDellaSessione(_sessione);
        Assert.Equal([1, 3], elenco.Select(s => _db.Archivio.LeggiSerie(s.Id).Ripetizioni.Count));
        Assert.All(elenco, s => Assert.Equal(OrigineSerie.ImportataRiepilogo, s.Origine));
    }

    // ---- eliminazione di una sola serie

    [Fact]
    public void Eliminazione_SerieVuota_LeAltreRestanoERisalgono()
    {
        long vuota = Salva(Squat.Id, 0, new Traiettoria(700).Fermo(3).Campioni());
        long a = Salva(Squat.Id, 40, Squat2(3, 300)), b = Salva(Squat.Id, 60, Squat2(2, 300));

        var anteprima = _correzione.PreparaEliminazione(vuota);
        _correzione.Applica(anteprima);

        var elenco = _db.Archivio.SerieDellaSessione(_sessione);
        Assert.Equal([a, b], elenco.Select(s => s.Id));
        Assert.Equal([1, 2], elenco.Select(s => s.Ordine));
        Assert.Equal([3, 2], elenco.Select(s => s.RipetizioniValide));
        Assert.NotEmpty(_db.Archivio.LeggiSerie(a).Campioni);
    }

    [Fact]
    public void Eliminazione_SerieSenzaRipetizioni_ProfiloNonToccato()
    {
        long vuota = Salva(Squat.Id, 0, new Traiettoria(700).Fermo(3).Campioni());
        SalvaSenzaCampioni(Squat.Id, 60, 1.0);
        SalvaSenzaCampioni(Squat.Id, 100, 0.8);
        SalvaSenzaCampioni(Squat.Id, 140, 0.6);
        var profilo = new CreazioneProfilo(_db.Archivio).Crea(_sessione, Squat, MetricaPrincipale.Mpv).Profilo;

        var anteprima = _correzione.PreparaEliminazione(vuota);
        Assert.DoesNotContain(anteprima.Cambiamenti, t => t.Contains("Profilo"));
        _correzione.Applica(anteprima);

        var dopo = _db.Archivio.LeggiProfilo(profilo.Id);
        Assert.Equal(profilo.CaricoVelocita.UnoRmKg, dopo!.CaricoVelocita.UnoRmKg);
        Assert.Equal(_sessione, dopo.SessioneId);
    }

    [Fact]
    public void Eliminazione_SerieUsataDalProfilo_ProfiloRicalcolato()
    {
        SalvaSenzaCampioni(Squat.Id, 60, 1.0);
        SalvaSenzaCampioni(Squat.Id, 100, 0.8);
        SalvaSenzaCampioni(Squat.Id, 140, 0.6);
        long sbagliata = SalvaSenzaCampioni(Squat.Id, 160, 0.3);
        var profilo = new CreazioneProfilo(_db.Archivio).Crea(_sessione, Squat, MetricaPrincipale.Mpv).Profilo;

        var anteprima = _correzione.PreparaEliminazione(sbagliata);
        Assert.Contains(anteprima.Cambiamenti, t => t.StartsWith("Profilo di Squat: 1RM"));
        _correzione.Applica(anteprima);

        Assert.Equal([60, 100, 140], _db.Archivio.LeggiProfilo(profilo.Id)!.CaricoVelocita.Punti.Select(p => p.CaricoKg));
    }

    [Fact]
    public void Eliminazione_RestanoMenoDiTreCarichi_AvvisaCheIlProfiloSparisce()
    {
        long prima = SalvaSenzaCampioni(Squat.Id, 60, 1.0);
        SalvaSenzaCampioni(Squat.Id, 100, 0.8);
        SalvaSenzaCampioni(Squat.Id, 140, 0.6);
        var profilo = new CreazioneProfilo(_db.Archivio).Crea(_sessione, Squat, MetricaPrincipale.Mpv).Profilo;

        var anteprima = _correzione.PreparaEliminazione(prima);
        Assert.Contains(anteprima.Avvisi, t => t.Contains("verrà eliminato"));
        _correzione.Applica(anteprima);

        Assert.Null(_db.Archivio.LeggiProfilo(profilo.Id));
        Assert.Equal(2, _db.Archivio.SerieDellaSessione(_sessione).Count);
    }

    [Fact]
    public void Eliminazione_UnicaSerie_RifiutataELaSessioneResta()
    {
        long unica = Salva(Squat.Id, 40, Squat2(3, 300));
        Assert.Throws<ArgumentException>(() => _correzione.PreparaEliminazione(unica));
        Assert.Single(_db.Archivio.SerieDellaSessione(_sessione));
    }
}
