using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Video;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using ErgoSpeed.Reports;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class VideoTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();
    private readonly long _sessione;
    private readonly string _cartella;

    public VideoTest()
    {
        long atleta = _db.Archivio.CreaAtleta("Mario", "Rossi");
        _sessione = _db.Archivio.CreaSessione(atleta, new DateTime(2026, 12, 20, 18, 5, 0), 80);
        _cartella = Path.Combine(_db.Cartella, "video");
    }

    public void Dispose() => _db.Dispose();

    private string File_(string nome, string contenuto = "filmato")
    {
        string percorso = Path.Combine(_db.Cartella, nome);
        File.WriteAllText(percorso, contenuto);
        return percorso;
    }

    private long Serie(int ripetizioni = 2)
    {
        var t = new Traiettoria(700).Fermo(0.5);
        for (int k = 0; k < ripetizioni; k++) t.VaiA(200, 0.8).Fermo(0.3).VaiA(700, 0.6).Fermo(0.8);
        var campioni = t.Fermo(0.5).Campioni();
        var esercizio = _db.Esercizio("Squat");
        var misure = Analysis.Ripetizioni.AnalisiSerie.Analizza(campioni,
            ParametriEsercizio.Da(esercizio, _db.Archivio.LeggiRilevamento()), 120);
        return _db.Archivio.SalvaSerie(new SerieDaSalvare(_sessione, esercizio.Id, 42.5, StatoSerie.Completa, "serie", 0.1,
            MetricaPrincipale.Mpv, campioni, misure.Select(m => new RipetizioneArchiviata(m, false, null)).ToList()));
    }

    [Fact]
    public async Task Aggiungi_CopiaConIlNomeELasciaLOriginale()
    {
        string origine = File_("VID_001.MP4");
        string messo = await CartellaVideo.AggiungiAsync(origine, _cartella, "Mario serie 1");
        Assert.Equal(Path.Combine(_cartella, "Mario serie 1.mp4"), messo);
        Assert.Equal("filmato", File.ReadAllText(messo));
        Assert.True(File.Exists(origine));
        Assert.Single(Directory.GetFiles(_cartella)); // niente file provvisori
    }

    [Fact]
    public async Task Aggiungi_NomeGiaUsato_NonSovrascrive()
    {
        string primo = await CartellaVideo.AggiungiAsync(File_("a.mp4", "uno"), _cartella, "serie");
        string secondo = await CartellaVideo.AggiungiAsync(File_("b.mp4", "due"), _cartella, "serie");
        Assert.Equal("serie (2).mp4", Path.GetFileName(secondo));
        Assert.Equal("uno", File.ReadAllText(primo));
    }

    [Fact]
    public async Task Aggiungi_GiaNellaCartella_NonCopia()
    {
        Directory.CreateDirectory(_cartella);
        string dentro = Path.Combine(_cartella, "ripresa.mov");
        File.WriteAllText(dentro, "x");
        Assert.Equal(dentro, await CartellaVideo.AggiungiAsync(dentro, _cartella, "serie"));
        Assert.Single(Directory.GetFiles(_cartella));
    }

    [Fact]
    public async Task Aggiungi_NonVideo_Rifiutato() =>
        await Assert.ThrowsAsync<ArgumentException>(() => CartellaVideo.AggiungiAsync(File_("a.exe"), _cartella, "serie"));

    [Fact]
    public async Task Aggiungi_CopiaInterrotta_NonLasciaPezzi()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CartellaVideo.AggiungiAsync(File_("a.mp4"), _cartella, "serie", new CancellationToken(true)));
        Assert.Empty(Directory.GetFiles(_cartella));
    }

    [Fact]
    public void Trova_CartellaSpostata_CercaConLoStessoNome()
    {
        Directory.CreateDirectory(_cartella);
        string qui = Path.Combine(_cartella, "a.mp4");
        File.WriteAllText(qui, "x");
        Assert.Equal(qui, CartellaVideo.Trova(@"Z:\vecchia\a.mp4", _cartella));
        Assert.Null(CartellaVideo.Trova(@"Z:\vecchia\b.mp4", _cartella));
    }

    [Fact]
    public void Collega_Scollega_EConta()
    {
        long id = Serie();
        _db.Archivio.CollegaVideo(id, @"C:\v\a.mp4");
        _db.Archivio.CollegaVideo(id, @"C:\V\A.mp4"); // lo stesso file
        _db.Archivio.CollegaVideo(id, @"C:\v\b.mp4");
        Assert.Equal(["a.mp4", "b.mp4"], _db.Archivio.VideoDellaSerie(id).Select(v => v.Nome));
        Assert.Equal(2, _db.Archivio.SerieDellaSessione(_sessione)[0].NumeroVideo);
        _db.Archivio.ScollegaVideo(_db.Archivio.VideoDellaSerie(id)[0].Id);
        Assert.Equal(["b.mp4"], _db.Archivio.VideoDellaSerie(id).Select(v => v.Nome));
        _db.Archivio.EliminaSessione(_sessione);
        Assert.Empty(_db.Archivio.VideoDellaSerie(id));
    }

    [Fact]
    public void DivisioneERiunione_IVideoRestano()
    {
        long id = Serie(4);
        _db.Archivio.CollegaVideo(id, @"C:\v\a.mp4");
        long squat = _db.Esercizio("Squat").Id;
        List<RipetizioneDaModificare> Rip() => _db.Archivio.SerieDellaSessione(_sessione)
            .SelectMany(s => _db.Archivio.LeggiSerie(s.Id).Ripetizioni
                .Select(x => new RipetizioneDaModificare(s.Id, x.Misure.Numero, squat, s.CaricoKg, false))).ToList();
        var correzione = new CorrezioneSerie(_db.Archivio);

        var r = Rip();
        r[2] = r[2] with { CaricoKg = 60 };
        r[3] = r[3] with { CaricoKg = 60 };
        correzione.Applica(correzione.PreparaModifica(r, new DateTime(2026, 12, 25)));
        var parti = _db.Archivio.SerieDellaSessione(_sessione);
        Assert.Equal([1, 1], parti.Select(s => s.NumeroVideo));

        _db.Archivio.CollegaVideo(parti[1].Id, @"C:\v\b.mp4"); // aggiunto solo alla seconda parte
        r = Rip().Select(x => x with { CaricoKg = 60 }).ToList();
        correzione.Applica(correzione.PreparaModifica(r, new DateTime(2026, 12, 25)));
        Assert.Single(_db.Archivio.SerieDellaSessione(_sessione));
        Assert.Equal(["a.mp4", "b.mp4"], _db.Archivio.VideoDellaSerie(id).Select(v => v.Nome));
    }

    [Fact]
    public void Sincronia_SalvataTolta_ESegueLaSerieDivisa()
    {
        long id = Serie(4);
        _db.Archivio.CollegaVideo(id, @"C:\v\a.mp4");
        var video = _db.Archivio.VideoDellaSerie(id)[0];
        Assert.Null(video.Sincronia);
        Assert.Equal(0, video.Rotazione);

        var uno = new SincroniaVideo(new PuntoSincronia(7.5, 1.25));
        _db.Archivio.SalvaSincronia(video.Id, uno);
        _db.Archivio.SalvaRotazione(video.Id, 90);
        Assert.Equal(uno, _db.Archivio.VideoDellaSerie(id)[0].Sincronia);
        var due = new SincroniaVideo(new PuntoSincronia(7.5, 1.25), new PuntoSincronia(47.5, 6.25));
        _db.Archivio.SalvaSincronia(video.Id, due);
        _db.Archivio.CollegaVideo(id, @"C:\v\a.mp4"); // già collegato: la sincronizzazione resta

        // le parti di una serie divisa tengono i tempi di prima, quindi vale anche per loro
        long squat = _db.Esercizio("Squat").Id;
        var correzione = new CorrezioneSerie(_db.Archivio);
        correzione.Applica(correzione.PreparaModifica(_db.Archivio.LeggiSerie(id).Ripetizioni.Select(x =>
            new RipetizioneDaModificare(id, x.Misure.Numero, squat, x.Misure.Numero > 2 ? 60 : 42.5, false)).ToList(), new DateTime(2026, 12, 25)));
        var parti = _db.Archivio.SerieDellaSessione(_sessione);
        Assert.Equal(2, parti.Count);
        Assert.All(parti, p => Assert.Equal((due, 90),
            (_db.Archivio.VideoDellaSerie(p.Id)[0].Sincronia!, _db.Archivio.VideoDellaSerie(p.Id)[0].Rotazione)));

        _db.Archivio.SalvaSincronia(video.Id, null);
        Assert.Null(_db.Archivio.VideoDellaSerie(id)[0].Sincronia);
    }

    [Fact]
    public void CartellaScelta_ENomeDelVideo()
    {
        Assert.Equal(CartellaVideo.Predefinita, _db.Archivio.LeggiCartellaVideo());
        _db.Archivio.ScriviCartellaVideo(_cartella);
        Assert.Equal(_cartella, _db.Archivio.LeggiCartellaVideo());
        Assert.Throws<ArgumentException>(() => _db.Archivio.ScriviCartellaVideo("video"));

        Serie();
        Assert.Equal("Mario Rossi 2026-12-20 18.05 serie 1 Squat 42,5 kg",
            NomeFile.Video(_db.Archivio.LeggiSessione(_sessione), _db.Archivio.SerieDellaSessione(_sessione)[0]));
    }
}
