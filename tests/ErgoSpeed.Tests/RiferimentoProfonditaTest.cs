using ErgoSpeed.Analysis;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

/// <summary>
/// Profondità di riferimento della serie: l'obiettivo scritto prima oppure, senza, la prima ripetizione valida della seduta.
/// Fuori tolleranza una ripetizione conta lo stesso, ma è segnalata.
/// </summary>
public sealed class RiferimentoProfonditaTest : IDisposable
{
    private readonly DatabaseTemporaneo _db = new();
    private readonly SensoreFinto _sensore = new();
    private readonly Atleta _atleta;
    private DateTime _adesso = new(2026, 12, 25, 18, 0, 0);

    public RiferimentoProfonditaTest()
    {
        long id = _db.Archivio.CreaAtleta("Mario", "Rossi");
        _atleta = _db.Archivio.Atleti().Single(a => a.Id == id);
    }

    public void Dispose() => _db.Dispose();

    private SessioneAllenamento Sessione(double massa = 80) =>
        new(_db.Archivio, _sensore, _atleta, massa, Path.Combine(_db.Cartella, "emergenza"), () => _adesso, () => 1000);

    /// <summary>In piedi a 700 mm, una discesa per ogni profondità.</summary>
    private static List<Campione> Squat(params double[] profondita)
    {
        var t = new Traiettoria(700).Fermo(0.5);
        foreach (double mm in profondita) t.VaiA(700 - mm, 0.8).VaiA(700, 0.6).Fermo(0.5);
        return t.Campioni();
    }

    private async Task<SerieDalVivo> Registra(SessioneAllenamento sessione, List<Campione> campioni, double? obiettivo = null,
        string esercizio = "Squat", int? escludi = null)
    {
        var serie = await sessione.AvviaSerieAsync(_db.Esercizio(esercizio), 100, new Preferenze(), obiettivo);
        _sensore.EmettiFinoA(campioni, double.MaxValue);
        serie.Aggiorna();
        if (escludi is { } n) serie.Escludi(n, true);
        await sessione.FermaSerieAsync();
        return serie;
    }

    [Fact]
    public async Task SenzaObiettivo_ValeLaPrimaRipetizione_EQuelleFuoriTolleranzaContanoMaSonoSegnalate()
    {
        var serie = await Registra(Sessione(), Squat(400, 385, 340, 440));

        Assert.Equal(OrigineRiferimento.Serie, serie.Riferimento!.Origine);
        Assert.Equal(400, serie.Riferimento.Mm, 8.0);
        Assert.Equal(4, serie.Ripetizioni.Count(r => !r.Esclusa));
        Assert.Equal([false, false, true, true], serie.Ripetizioni.Select(r => r.FuoriProfondita));
        Assert.Equal(-60, serie.Ripetizioni[2].ScostamentoMm!.Value, 8.0);
        Assert.Equal(40, serie.Ripetizioni[3].ScostamentoMm!.Value, 8.0);
    }

    [Fact]
    public async Task ObiettivoScritto_ValeAncheControLaPrimaRipetizione()
    {
        var serie = await Registra(Sessione(), Squat(340, 400), obiettivo: 400);

        Assert.Equal(new RiferimentoProfondita(400, OrigineRiferimento.Obiettivo), serie.Riferimento);
        Assert.Equal([true, false], serie.Ripetizioni.Select(r => r.FuoriProfondita));
    }

    [Fact]
    public async Task PrimaRipetizioneEsclusa_IlRiferimentoPassaAllaSuccessiva()
    {
        var serie = await Registra(Sessione(), Squat(250, 400, 390), escludi: 1);

        Assert.Equal(400, serie.Riferimento!.Mm, 8.0);
        Assert.Equal([false, false, false], serie.Ripetizioni.Select(r => r.FuoriProfondita));
        Assert.Null(serie.Ripetizioni[0].ScostamentoMm);
    }

    [Fact]
    public async Task SecondaSerie_UsaLaPrimaRipetizioneDellaSeduta_AncheConUnaSessioneNuova()
    {
        await Registra(Sessione(), Squat(400, 380));

        // massa corretta tra una serie e l'altra: si apre un'altra sessione, ma la seduta è la stessa
        _adesso = _adesso.AddMinutes(20);
        var pesante = await Registra(Sessione(massa: 81), Squat(350, 345));

        Assert.Equal(OrigineRiferimento.Seduta, pesante.Riferimento!.Origine);
        Assert.Equal(400, pesante.Riferimento.Mm, 8.0);
        Assert.All(pesante.Ripetizioni, r => Assert.True(r.FuoriProfondita));
    }

    [Fact]
    public async Task TrentaMinutiSenzaSerie_CominciaUnaNuovaSeduta()
    {
        // prova del 25/12/2026: un'ora dopo valeva ancora la profondità della prova precedente
        var sessione = Sessione();
        await Registra(sessione, Squat(280));

        _adesso = _adesso.AddMinutes(31);
        Assert.Equal(324, (await Registra(sessione, Squat(324, 338))).Riferimento!.Mm, 8.0);
        _adesso = _adesso.AddMinutes(10);
        Assert.Equal(324, (await Registra(Sessione(), Squat(350))).Riferimento!.Mm, 8.0);
    }

    [Fact]
    public async Task PauseCorte_LaSedutaContinuaAncheOltreTrentaMinutiEAMezzanotte()
    {
        _adesso = new DateTime(2026, 12, 25, 23, 30, 0);
        var sessione = Sessione();
        await Registra(sessione, Squat(400));
        for (int i = 0; i < 3; i++)
        {
            _adesso = _adesso.AddMinutes(20);
            Assert.Equal(400, (await Registra(sessione, Squat(380))).Riferimento!.Mm, 8.0);
        }
    }

    [Fact]
    public async Task InMezzoUnAltroEsercizio_LaSedutaContinua()
    {
        var sessione = Sessione();
        await Registra(sessione, Squat(400));
        _adesso = _adesso.AddMinutes(20);
        await Registra(sessione, Squat(300), esercizio: "Panca piana");
        _adesso = _adesso.AddMinutes(20);

        Assert.Equal(400, (await Registra(sessione, Squat(380))).Riferimento!.Mm, 8.0);
    }

    [Fact]
    public async Task AltroGiornoOAltroEsercizio_SiRiparteDallaPrimaRipetizione()
    {
        await Registra(Sessione(), Squat(400));

        Assert.Equal(300, (await Registra(Sessione(), Squat(300), esercizio: "Panca piana")).Riferimento!.Mm, 8.0);
        _adesso = _adesso.AddDays(1);
        Assert.Equal(350, (await Registra(Sessione(), Squat(350))).Riferimento!.Mm, 8.0);
    }

    [Fact]
    public async Task PrimaDellaPrimaRipetizione_NessunRiferimento()
    {
        var serie = await Sessione().AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze());

        Assert.Null(serie.Riferimento);
    }

    [Fact]
    public async Task EsercizioCheIniziaInSalita_IlRiferimentoELaSalita()
    {
        var t = new Traiettoria(100).Fermo(0.5);
        foreach (double mm in new[] { 500.0, 440 }) t.VaiA(100 + mm, 0.7).Fermo(0.3).VaiA(100, 0.8).Fermo(0.5);
        var serie = await Registra(Sessione(), t.Campioni(), esercizio: "Stacco da terra");

        Assert.Equal(500, serie.Riferimento!.Mm, 8.0);
        Assert.Equal([false, true], serie.Ripetizioni.Select(r => r.FuoriProfondita));
    }

    [Fact]
    public async Task Tolleranza_Predefinita25_SiCambiaNellePreferenze()
    {
        Assert.Equal(25, new Preferenze().ToleranzaProfonditaMm);

        var serie = await Sessione().AvviaSerieAsync(_db.Esercizio("Squat"), 100, new Preferenze(ToleranzaProfonditaMm: 70));
        _sensore.EmettiFinoA(Squat(400, 340), double.MaxValue);
        await serie.FermaAsync();

        Assert.DoesNotContain(serie.Ripetizioni, r => r.FuoriProfondita);
    }

    [Theory]
    [InlineData(300, StatoProfondita.NonRaggiunta)]
    [InlineData(375, StatoProfondita.Raggiunta)]
    [InlineData(425, StatoProfondita.Raggiunta)]
    [InlineData(430, StatoProfondita.Oltre)]
    public void StatoDelDisplay(double mm, StatoProfondita atteso) =>
        Assert.Equal(atteso, new RiferimentoProfondita(400, OrigineRiferimento.Serie).Stato(mm, 25));
}
