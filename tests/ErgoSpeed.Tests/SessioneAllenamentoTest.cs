using ErgoSpeed.Analysis.Formati;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class SessioneAllenamentoTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();
    private readonly SensoreFinto _sensore = new();
    private readonly Atleta _atleta;
    private readonly string _emergenza;

    public SessioneAllenamentoTest()
    {
        long id = _db.Archivio.CreaAtleta("Mario", "Rossi");
        _atleta = _db.Archivio.Atleti().Single(a => a.Id == id);
        _emergenza = Path.Combine(_db.Cartella, "emergenza");
    }

    public void Dispose() => _db.Dispose();

    private SessioneAllenamento Crea(double massa = 80) =>
        new(_db.Archivio, _sensore, _atleta, massa, _emergenza, () => new DateTime(2026, 12, 7, 18, 0, 0), () => 100);

    [Fact]
    public async Task PrimaSerie_CreaSessioneESalvaTutto()
    {
        var sessione = Crea();
        var campioni = Traiettoria.Squat(3).Campioni();
        SerieRegistrata? notificata = null;
        sessione.SerieSalvata += (_, r) => notificata = r;

        await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze());
        _sensore.EmettiFinoA(campioni, double.MaxValue);
        var registrata = await sessione.FermaSerieAsync();

        Assert.NotNull(registrata);
        Assert.Equal(registrata, notificata);
        Assert.Equal((1, StatoSerie.Completa), (registrata.Numero, registrata.Stato));
        var letta = _db.Archivio.LeggiSerie(registrata.SerieId);
        Assert.Equal(campioni, letta.Campioni);
        Assert.Equal(3, letta.Ripetizioni.Count);
        Assert.Equal("serie", letta.Riferimento);
        Assert.Equal(sessione.SessioneId, letta.SessioneId);
        Assert.Equal(80, _db.Archivio.UltimaMassaCorporea(_atleta.Id));
    }

    [Fact]
    public async Task DueSerie_StessaSessioneEOrdineProgressivo()
    {
        var sessione = Crea();
        var campioni = Traiettoria.Squat(1).Campioni();

        await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze());
        _sensore.EmettiFinoA(campioni, double.MaxValue);
        var prima = await sessione.FermaSerieAsync();
        await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 110, new Preferenze());
        _sensore.EmettiFinoA(campioni, double.MaxValue);
        var seconda = await sessione.FermaSerieAsync();

        Assert.Equal(2, seconda!.Numero);
        Assert.Equal(2, _db.Archivio.LeggiSerie(seconda.SerieId).Ordine);
        Assert.Equal(_db.Archivio.LeggiSerie(prima!.SerieId).SessioneId, _db.Archivio.LeggiSerie(seconda.SerieId).SessioneId);
        Assert.Equal(110, _db.Archivio.LeggiSerie(seconda.SerieId).CaricoKg);
    }

    [Fact]
    public async Task ImpostazioniDellaSerie_DallEsercizioEDalleSoglie()
    {
        var sessione = Crea(massa: 80);
        var squat = _db.Esercizio("Squat");
        _db.Archivio.ImpostaSogliaAtletaEsercizio(_atleta.Id, squat.Id, 0.2);

        var serieSquat = await sessione.AvviaSerieAsync(squat, 100, new Preferenze(SogliaPerdita: 0.1));
        await sessione.FermaSerieAsync();
        var seriePanca = await sessione.AvviaSerieAsync(_db.Esercizio("Panca piana"), 60, new Preferenze(SogliaPerdita: 0.1));

        Assert.Equal(180, serieSquat.Impostazioni.MassaSistemaKg);
        Assert.Equal(0.2, serieSquat.Impostazioni.Perdita.Soglia);
        Assert.Equal(60, seriePanca.Impostazioni.MassaSistemaKg);
        Assert.Equal(0.1, seriePanca.Impostazioni.Perdita.Soglia);
        Assert.True(serieSquat.Impostazioni.Parametri.IniziaConEccentrica);
        Assert.Equal(100, serieSquat.Impostazioni.Parametri.AmpiezzaMinimaMm);
    }

    [Fact]
    public async Task Scollegamento_SerieInterrottaSalvataDaSola()
    {
        var sessione = Crea();
        SerieRegistrata? notificata = null;
        sessione.SerieSalvata += (_, r) => notificata = r;
        await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze());
        _sensore.EmettiFinoA(Traiettoria.Squat(3).Campioni(), 2.68);

        _sensore.Scollega();
        await sessione.AttendiSalvataggiAsync();

        Assert.NotNull(notificata);
        Assert.Equal(StatoSerie.Interrotta, notificata.Stato);
        Assert.Equal(StatoSerie.Interrotta, _db.Archivio.LeggiSerie(notificata.SerieId).Stato);
        Assert.Single(_db.Archivio.LeggiSerie(notificata.SerieId).Ripetizioni);
        Assert.False(sessione.SerieCorrente!.InCorso);
        Assert.Equal(1, sessione.SerieSalvate);
    }

    [Fact]
    public async Task ScollegamentoConDatabaseBloccato_IlSensoreNonAspettaIlSalvataggio()
    {
        var sessione = Crea();
        ErroreSalvataggio? errore = null;
        sessione.ErroreSalvataggio += (_, e) => errore = e;
        await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze());
        _sensore.EmettiFinoA(Traiettoria.Squat(2).Campioni(), double.MaxValue);
        using var blocco = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_db.Archivio.PercorsoDb};Pooling=False");
        blocco.Open();
        using (var cmd = blocco.CreateCommand())
        {
            cmd.CommandText = "BEGIN EXCLUSIVE";
            cmd.ExecuteNonQuery();
        }

        var cronometro = System.Diagnostics.Stopwatch.StartNew();
        _sensore.Scollega();
        cronometro.Stop();
        await sessione.AttendiSalvataggiAsync();

        Assert.True(cronometro.Elapsed < TimeSpan.FromSeconds(1), $"Scollega ha aspettato {cronometro.Elapsed.TotalSeconds:0.0} s");
        Assert.NotNull(errore?.PercorsoEmergenza);
    }

    [Fact]
    public async Task SalvataggioNonRiuscito_CampioniNellaCartellaDiEmergenza()
    {
        var sessione = Crea();
        var campioni = Traiettoria.Squat(1).Campioni();
        ErroreSalvataggio? errore = null;
        sessione.ErroreSalvataggio += (_, e) => errore = e;
        var inesistente = _db.Esercizio("Squat") with { Id = 999 };

        await sessione.AvviaSerieAsync(inesistente, 100, new Preferenze());
        _sensore.EmettiFinoA(campioni, double.MaxValue);
        var registrata = await sessione.FermaSerieAsync();

        Assert.Null(registrata);
        Assert.NotNull(errore);
        Assert.NotNull(errore.PercorsoEmergenza);
        Assert.StartsWith(_emergenza, errore.PercorsoEmergenza);
        Assert.Equal(campioni.Count, FormatoErgoSpeed.LeggiFileGrezzo(errore.PercorsoEmergenza).Count);
    }

    [Fact]
    public async Task SerieGiaInCorso_Errore()
    {
        var sessione = Crea();
        await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze()));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1500)]
    [InlineData(double.NaN)]
    public async Task CaricoNonValido_Errore(double carico)
    {
        var sessione = Crea();

        var errore = await Assert.ThrowsAsync<ArgumentException>(
            () => sessione.AvviaSerieAsync(_db.Esercizio("Squat"), carico, new Preferenze()));

        Assert.Equal("Carico non valido: inserire un valore tra 0 e 1000 kg.", errore.Message);
        Assert.False(_sensore.Avviato);
    }

    [Fact]
    public void MassaNonValida_ErroreAllaCreazione()
    {
        Assert.Throws<ArgumentException>(() => Crea(massa: 0));
    }

    [Fact]
    public async Task DatabaseBloccato_ErroreEntroPochiSecondiConCsvNominatoEScrittoNelLog()
    {
        var log = new LogInMemoria();
        var sessione = new SessioneAllenamento(_db.Archivio, _sensore, _atleta, 80, _emergenza,
            () => new DateTime(2026, 12, 7, 18, 0, 0), () => 100, log);
        ErroreSalvataggio? errore = null;
        sessione.ErroreSalvataggio += (_, e) => errore = e;
        await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze());
        _sensore.EmettiFinoA(Traiettoria.Squat(1).Campioni(), double.MaxValue);

        // un altro programma (backup, sincronizzazione, seconda copia) tiene il database bloccato in scrittura
        using var blocco = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_db.Archivio.PercorsoDb};Pooling=False");
        blocco.Open();
        using (var cmd = blocco.CreateCommand())
        {
            cmd.CommandText = "BEGIN EXCLUSIVE";
            cmd.ExecuteNonQuery();
        }
        var cronometro = System.Diagnostics.Stopwatch.StartNew();
        var registrata = await sessione.FermaSerieAsync();
        cronometro.Stop();

        Assert.Null(registrata);
        Assert.True(cronometro.Elapsed < TimeSpan.FromSeconds(10), $"attesa di {cronometro.Elapsed.TotalSeconds:0.0} s");
        Assert.NotNull(errore?.PercorsoEmergenza);
        string nome = Path.GetFileName(errore.PercorsoEmergenza);
        Assert.Contains("Mario_Rossi", nome);
        Assert.Contains("Squat", nome);
        Assert.Contains("100kg", nome);
        Assert.Contains(log.Righe, r => r.Contains("Salvataggio della serie non riuscito") && r.Contains(errore.PercorsoEmergenza));
    }

    [Fact]
    public async Task SoglieDiRilevamento_PreseDalleImpostazioni()
    {
        _db.Archivio.SalvaRilevamento(new ImpostazioniRilevamento(0.3, 0.07, 0.2));
        var sessione = Crea();

        var serie = await sessione.AvviaSerieAsync(_db.Esercizio("Stacco da terra"), 100, new Preferenze());

        var p = serie.Impostazioni.Parametri;
        Assert.Equal((0.3, 0.07, 0.2, false), (p.DurataMinimaS, p.SogliaVelocitaMs, p.FermoFineFaseS, p.IniziaConEccentrica));
    }

    [Fact]
    public async Task SessioneEliminataNelFrattempo_LaSerieSuccessivaNeApreUnaNuova()
    {
        var sessione = Crea();
        await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze());
        _sensore.EmettiFinoA(Traiettoria.Squat(2).Campioni(), double.MaxValue);
        await sessione.FermaSerieAsync();
        _db.Archivio.EliminaSessione(sessione.SessioneId!.Value);

        await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 110, new Preferenze());
        _sensore.EmettiFinoA(Traiettoria.Squat(2).Campioni(), double.MaxValue);
        var seconda = await sessione.FermaSerieAsync();

        Assert.NotNull(seconda);
        Assert.Equal(1, seconda.Numero);
        var rimasta = Assert.Single(_db.Archivio.Sessioni(new FiltroSessioni()));
        Assert.Equal(sessione.SessioneId, rimasta.Id);
        Assert.Equal(110, _db.Archivio.LeggiSerie(seconda.SerieId).CaricoKg);
    }

    /// <summary>Profilo dello squat di _atleta: v = 1,5 − 0,008·carico su 60–140 kg, R² 1, 1RM 150 kg.</summary>
    private ProfiloSalvato ProfiloSquat(MetricaPrincipale metrica = MetricaPrincipale.Mpv)
    {
        var cv = ErgoSpeed.Analysis.Profili.CalcoloProfili.CaricoVelocita(
            new[] { 60.0, 100, 140 }.Select(c => new ErgoSpeed.Analysis.Profili.PuntoCaricoVelocita(c, 1.5 - 0.008 * c)),
            0.30, metrica);
        _db.Archivio.SalvaProfilo(_atleta.Id, _db.Esercizio("Squat").Id, new DateTime(2026, 11, 12), null, cv, null);
        return _db.Archivio.UltimoProfilo(_atleta.Id, _db.Esercizio("Squat").Id)!;
    }

    [Fact]
    public async Task ConProfiloValido_RiferimentoDalProfiloESalvatoNellaSerie()
    {
        var profilo = ProfiloSquat();
        var sessione = Crea();

        var serie = await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze());
        _sensore.EmettiFinoA(Traiettoria.Squat(2).Campioni(), double.MaxValue);
        var registrata = await sessione.FermaSerieAsync();

        Assert.Equal(profilo.Id, sessione.ProfiloSerieCorrente!.Id);
        Assert.NotNull(serie.Impostazioni.Profilo);
        var salvata = _db.Archivio.LeggiSerie(registrata!.SerieId);
        Assert.Equal(("profilo", (long?)profilo.Id), (salvata.Riferimento, salvata.ProfiloId));
    }

    [Fact]
    public async Task CaricoFuoriDalProfilo_RiferimentoSerieENessunProfiloId()
    {
        ProfiloSquat();
        var sessione = Crea();

        await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 180, new Preferenze());
        _sensore.EmettiFinoA(Traiettoria.Squat(2).Campioni(), double.MaxValue);
        var registrata = await sessione.FermaSerieAsync();

        var salvata = _db.Archivio.LeggiSerie(registrata!.SerieId);
        Assert.Equal(("serie", (long?)null), (salvata.Riferimento, salvata.ProfiloId));
    }

    [Fact]
    public async Task SessioneDiProfilo_NessunProfiloComeRiferimentoETipoSalvato()
    {
        ProfiloSquat();
        var sessione = new SessioneAllenamento(_db.Archivio, _sensore, _atleta, 80, _emergenza,
            () => new DateTime(2026, 12, 7, 18, 0, 0), () => 100, tipo: TipoSessione.Profilo);

        var serie = await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze());
        _sensore.EmettiFinoA(Traiettoria.Squat(2).Campioni(), double.MaxValue);
        await sessione.FermaSerieAsync();

        Assert.Null(serie.Impostazioni.Profilo);
        Assert.Null(sessione.ProfiloSerieCorrente);
        Assert.Equal(TipoSessione.Profilo, _db.Archivio.LeggiSessione(sessione.SessioneId!.Value).Tipo);
    }

    [Fact]
    public async Task ZonaObiettivo_TrasformataInVelocitaDalProfiloESalvataNellaSessione()
    {
        var profilo = ProfiloSquat();
        var sessione = new SessioneAllenamento(_db.Archivio, _sensore, _atleta, 80, _emergenza,
            () => new DateTime(2026, 12, 7, 18, 0, 0), () => 100, zonaObiettivo: (70, 80));

        var serie = await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze());
        _sensore.EmettiFinoA(Traiettoria.Squat(2).Campioni(), double.MaxValue);
        await sessione.FermaSerieAsync();

        Assert.Equal(profilo.CaricoVelocita.IntervalloVelocita(70, 80), serie.Impostazioni.ZonaObiettivo);
        var letta = _db.Archivio.LeggiSessione(sessione.SessioneId!.Value);
        Assert.Equal((70.0, 80.0), (letta.ZonaMinPercento!.Value, letta.ZonaMaxPercento!.Value));
    }

    [Fact]
    public async Task ZonaSenzaProfiloUtilizzabile_NessunaZona_R2MinimoDallePreferenze()
    {
        ProfiloSquat(MetricaPrincipale.VelocitaMedia);
        var sessione = new SessioneAllenamento(_db.Archivio, _sensore, _atleta, 80, _emergenza,
            () => new DateTime(2026, 12, 7, 18, 0, 0), () => 100, zonaObiettivo: (70, 80));

        var serie = await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze(R2Minimo: 0.97));

        Assert.Null(serie.Impostazioni.ZonaObiettivo);
        Assert.Equal(0.97, serie.Impostazioni.Perdita.R2Minimo);
    }

    [Theory]
    [InlineData(80, 70)]
    [InlineData(30, 70)]
    [InlineData(70, 110)]
    public void ZonaNonValida_RifiutataSubito(double min, double max)
    {
        Assert.Throws<ArgumentException>(() => new SessioneAllenamento(_db.Archivio, _sensore, _atleta, 80,
            zonaObiettivo: (min, max)));
    }

    [Fact]
    public async Task ProfiloEliminatoDuranteLaSerie_SerieSalvataSenzaCollegamento()
    {
        var profilo = ProfiloSquat();
        var sessione = Crea();
        await sessione.AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze());
        _sensore.EmettiFinoA(Traiettoria.Squat(2).Campioni(), double.MaxValue);

        _db.Archivio.EliminaProfilo(profilo.Id);
        var registrata = await sessione.FermaSerieAsync();

        Assert.NotNull(registrata);
        var salvata = _db.Archivio.LeggiSerie(registrata.SerieId);
        Assert.Equal(("profilo", (long?)null), (salvata.Riferimento, salvata.ProfiloId));
    }
}
