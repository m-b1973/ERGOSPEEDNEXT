using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public class SerieDalVivoTest
{
    private static readonly ImpostazioniSerie Impostazioni = new(new ParametriRilevamento(), CaricoKg: 100,
        MassaSistemaKg: 180, MetricaPrincipale.Mpv, new ImpostazioniPerdita(0.10));

    private readonly SensoreFinto _sensore = new();
    private double _adesso;

    private SerieDalVivo Crea() => new(_sensore, Impostazioni, () => _adesso);

    /// <summary>Due squat: il secondo sale in 0,9 s invece di 0,6 s, quindi è circa un terzo più lento.</summary>
    private static List<Campione> SecondaLenta() =>
        new Traiettoria(700).Fermo(0.5)
            .VaiA(100, 0.8).Fermo(0.3).VaiA(700, 0.6).Fermo(0.5)
            .VaiA(100, 0.8).Fermo(0.3).VaiA(700, 0.9).Fermo(0.8)
            .Campioni();

    [Fact]
    public async Task TreSquatUguali_TreRipetizioniVerdiConRiferimentoSerie()
    {
        var serie = Crea();
        var traiettoria = Traiettoria.Squat(3);
        await serie.AvviaAsync();

        _adesso = _sensore.EmettiFinoA(traiettoria.Campioni(), traiettoria.Durata);
        serie.Aggiorna();

        Assert.Equal(3, serie.Ripetizioni.Count);
        Assert.All(serie.Ripetizioni, r =>
        {
            Assert.False(r.Esclusa);
            Assert.Equal(TipoRiferimento.Serie, r.Perdita!.Tipo);
            Assert.Equal(ColoreZona.Verde, r.Perdita.Colore);
            Assert.InRange(r.Perdita.Perdita, -0.02, 0.02);
        });
    }

    [Fact]
    public async Task TracciaConPausa_MostraTuttaLaSerie_ERiparteColMovimento()
    {
        var serie = Crea();
        var campioni = new Traiettoria(700).Fermo(0.5).VaiA(100, 0.8).Fermo(0.3).VaiA(700, 0.6)
            .Fermo(0.5).VaiA(100, 0.8).Fermo(0.3).VaiA(700, 0.6).Fermo(18).VaiA(400, 0.6).Campioni();
        await serie.AvviaAsync();

        _adesso = _sensore.EmettiFinoA(campioni, 5);
        serie.Aggiorna();
        Assert.False(serie.TracciaConPausa(6).Ferma);

        _adesso = _sensore.EmettiFinoA(campioni, 20, daS: 5);
        serie.Aggiorna();
        Assert.Equal(2, serie.Ripetizioni.Count);
        var pausa = serie.TracciaConPausa(6);
        Assert.True(pausa.Ferma);
        Assert.InRange(pausa.Punti[0].TempoS, 0, 0.6);
        Assert.InRange(pausa.Punti[^1].TempoS, 4.3, 5.2);
        Assert.True(pausa.Punti.Max(p => p.PosizioneMm) - pausa.Punti.Min(p => p.PosizioneMm) > 595);

        _adesso = _sensore.EmettiFinoA(campioni, 23, daS: 20);
        serie.Aggiorna();
        var ripresa = serie.TracciaConPausa(6);
        Assert.False(ripresa.Ferma);
        Assert.True(ripresa.Punti[^1].TempoS > 22);
        Assert.InRange(serie.Posizione.Mm!.Value, -301, -299);
        serie.AzzeraPosizione();
        Assert.Equal(new StatoPosizione(0, null), serie.Posizione);
    }

    [Fact]
    public async Task TracciaIntera_SenzaLeAttese_AncheSeAllaFineSiToccaIlFilo()
    {
        var serie = Crea();
        var campioni = new Traiettoria(700).Fermo(60).VaiA(100, 0.8).Fermo(0.3).VaiA(700, 0.6).Fermo(500).VaiA(650, 0.2)
            .Fermo(1).Campioni();
        await serie.AvviaAsync();
        _adesso = _sensore.EmettiFinoA(campioni, 570);
        serie.Aggiorna();
        await serie.FermaAsync();

        var traccia = serie.TracciaIntera();

        Assert.InRange(traccia[0].TempoS, 59.3, 60.2);
        Assert.InRange(traccia[^1].TempoS, 62, 65.5);
    }

    [Fact]
    public async Task Squat_LAlzataIniziale_SiNotificaSenzaRipetizioni_ESiVedeNellaTraccia()
    {
        var serie = Crea();
        var campioni = new Traiettoria(0).Fermo(1).VaiA(540, 1).Fermo(2).VaiA(30, 0.8).Fermo(0.3).VaiA(540, 0.6).Fermo(1).Campioni();
        var conteggi = new List<int>();
        serie.RipetizioniAggiornate += (_, r) => conteggi.Add(r.Count);
        await serie.AvviaAsync();

        _adesso = _sensore.EmettiFinoA(campioni, 3);
        serie.Aggiorna();
        Assert.Equal([0], conteggi);
        var (inizio, fine) = Assert.Single(serie.SaliteIniziali);
        Assert.InRange(inizio, 0.9, 1.2);
        Assert.InRange(fine, 1.8, 2.1);

        _adesso = _sensore.EmettiFinoA(campioni, 7, daS: 3);
        serie.Aggiorna();
        Assert.Single(serie.Ripetizioni);
        Assert.InRange(serie.TracciaIntera()[0].TempoS, 0.4, 1.1);
    }

    [Fact]
    public async Task SaltiSingoli_LAtterraggioNonCompareMaiComeRipetizione()
    {
        var serie = Crea();
        var campioni = DallaPosizioneInizialeTest.SaltoSingolo(DallaPosizioneInizialeTest.SaltoSingolo(new Traiettoria(700).Fermo(0.5))).Campioni();
        var nuove = new List<int>();
        serie.NuovaRipetizione += (_, r) => nuove.Add(r.Numero);
        await serie.AvviaAsync();

        double prima = 0;
        for (double t = 0.05; t <= campioni[^1].TempoS; prima = t, t += 0.05)
        {
            _adesso = _sensore.EmettiFinoA(campioni, t, daS: prima);
            serie.Aggiorna();
        }

        Assert.Equal([1, 2], nuove);
        Assert.Equal(2, serie.Atterraggi.Count);
        Assert.Equal(2, (await serie.FermaAsync()).Ripetizioni.Count);
    }

    [Fact]
    public async Task Trazioni_LaSalitaAllaSbarra_LasciaIlPostoAllaPrimaTrazione()
    {
        var serie = new SerieDalVivo(_sensore, Impostazioni with { Parametri = new ParametriRilevamento { IniziaConEccentrica = false } }, () => _adesso);
        var campioni = new Traiettoria(0).Fermo(1).VaiA(600, 0.6).Fermo(3).VaiA(1100, 0.9).Fermo(0.3).VaiA(600, 1).Fermo(1).Campioni();
        var nuove = new List<double>();
        serie.NuovaRipetizione += (_, r) => nuove.Add(r.Misure.Concentrica.AmpiezzaMm);
        await serie.AvviaAsync();

        _adesso = _sensore.EmettiFinoA(campioni, 3);
        serie.Aggiorna();
        Assert.Single(serie.Ripetizioni);
        Assert.True(serie.PrimaProvvisoria);
        serie.AnnullaUltima(); // l'allenatore la esclude a mano

        _adesso = _sensore.EmettiFinoA(campioni, 7, daS: 3);
        serie.Aggiorna();

        var trazione = Assert.Single(serie.Ripetizioni);
        Assert.False(trazione.Esclusa);
        Assert.Single(serie.SaliteIniziali);
        Assert.False(serie.PrimaProvvisoria);
        Assert.InRange(trazione.Misure.Concentrica.AmpiezzaMm, 490, 502);
        Assert.Equal(2, nuove.Count);
        Assert.InRange(serie.Posizione.Mm!.Value, -5, 5);
        Assert.InRange(serie.Posizione.EstremoMm!.Value, 490, 502);
    }

    [Fact]
    public async Task RipetizioneAppenaChiusa_NotificataUnaSolaVolta()
    {
        var serie = Crea();
        var campioni = Traiettoria.Squat(3).Campioni();
        var notificate = new List<int>();
        serie.NuovaRipetizione += (_, r) => notificate.Add(r.Numero);
        await serie.AvviaAsync();

        _adesso = _sensore.EmettiFinoA(campioni, 2.68);
        serie.Aggiorna();
        serie.Aggiorna();
        Assert.Equal(new[] { 1 }, notificate);

        _adesso = _sensore.EmettiFinoA(campioni, 4.88, daS: 2.68);
        serie.Aggiorna();
        Assert.Equal(new[] { 1, 2 }, notificate);
    }

    [Fact]
    public async Task SecondaRipetizioneLenta_RossaENotificata()
    {
        var serie = Crea();
        var campioni = SecondaLenta();
        var nuove = new List<RipetizioneDalVivo>();
        serie.NuovaRipetizione += (_, r) => nuove.Add(r);
        await serie.AvviaAsync();

        _adesso = _sensore.EmettiFinoA(campioni, campioni[^1].TempoS + 0.5);
        serie.Aggiorna();

        Assert.Equal(2, nuove.Count);
        Assert.Equal(ColoreZona.Verde, nuove[0].Perdita!.Colore);
        Assert.Equal(ColoreZona.Rosso, nuove[1].Perdita!.Colore);
        Assert.InRange(nuove[1].Perdita!.Perdita, 0.2, 0.45);
    }

    [Fact]
    public async Task EscludereLaPrima_LaSecondaDiventaIlRiferimento()
    {
        var serie = Crea();
        var campioni = SecondaLenta();
        IReadOnlyList<RipetizioneDalVivo>? ultimoAggiornamento = null;
        serie.RipetizioniAggiornate += (_, r) => ultimoAggiornamento = r;
        await serie.AvviaAsync();
        _adesso = _sensore.EmettiFinoA(campioni, campioni[^1].TempoS + 0.5);
        serie.Aggiorna();

        serie.Escludi(1, true);

        Assert.NotNull(ultimoAggiornamento);
        Assert.True(ultimoAggiornamento[0].Esclusa);
        Assert.Null(ultimoAggiornamento[0].Perdita);
        Assert.Equal(ColoreZona.Verde, ultimoAggiornamento[1].Perdita!.Colore);
        Assert.Equal(0, ultimoAggiornamento[1].Perdita!.Perdita, 9);
    }

    [Fact]
    public async Task AnnullaUltima_EscludeDallUltimaFinoAllaPrima()
    {
        var serie = Crea();
        var traiettoria = Traiettoria.Squat(2);
        await serie.AvviaAsync();
        _adesso = _sensore.EmettiFinoA(traiettoria.Campioni(), traiettoria.Durata);
        serie.Aggiorna();

        Assert.True(serie.AnnullaUltima());
        Assert.Equal(new[] { false, true }, serie.Ripetizioni.Select(r => r.Esclusa));
        Assert.True(serie.AnnullaUltima());
        Assert.False(serie.AnnullaUltima());
    }

    [Fact]
    public async Task Ferma_EsitoCompletoConTuttiICampioniESensoreLiberato()
    {
        var serie = Crea();
        var campioni = Traiettoria.Squat(3).Campioni();
        await serie.AvviaAsync();
        _adesso = _sensore.EmettiFinoA(campioni, double.MaxValue);

        var esito = await serie.FermaAsync();

        Assert.Equal(StatoSerie.Completa, esito.Stato);
        Assert.Equal(campioni, esito.Campioni);
        Assert.Equal(3, esito.Ripetizioni.Count);
        Assert.True(_sensore.Fermato);
        Assert.Equal(0, _sensore.Iscritti);
        Assert.False(serie.InCorso);
    }

    [Fact]
    public async Task Scollegamento_SerieInterrottaConIDatiRaccolti()
    {
        var serie = Crea();
        var campioni = Traiettoria.Squat(3).Campioni();
        EsitoSerie? interrotta = null;
        serie.Interrotta += (_, e) => interrotta = e;
        await serie.AvviaAsync();
        _adesso = _sensore.EmettiFinoA(campioni, 2.68);

        _sensore.Scollega();

        Assert.NotNull(interrotta);
        Assert.Equal(StatoSerie.Interrotta, interrotta.Stato);
        Assert.Equal(campioni.Count(c => c.TempoS <= 2.68), interrotta.Campioni.Count);
        Assert.Single(interrotta.Ripetizioni);
        Assert.False(serie.InCorso);
        Assert.Equal(0, _sensore.Iscritti);
        await Assert.ThrowsAsync<InvalidOperationException>(() => serie.FermaAsync());
    }

    [Fact]
    public async Task AvvioNonRiuscito_ErroreENessunaIscrizione()
    {
        _sensore.ErroreAvvio = new InvalidOperationException("Sensore non collegato.");
        var serie = Crea();

        var errore = await Assert.ThrowsAsync<InvalidOperationException>(() => serie.AvviaAsync());

        Assert.Equal("Sensore non collegato.", errore.Message);
        Assert.Equal(0, _sensore.Iscritti);
        Assert.False(serie.InCorso);
    }

    [Fact]
    public async Task Traccia_SoloGliUltimiSecondi()
    {
        var serie = Crea();
        var campioni = Traiettoria.Squat(3).Campioni();
        await serie.AvviaAsync();
        _sensore.EmettiFinoA(campioni, double.MaxValue);

        var traccia = serie.Traccia(1.0);

        Assert.NotEmpty(traccia);
        Assert.All(traccia, p => Assert.True(p.TempoS >= campioni[^1].TempoS - 1.0));
        Assert.Equal(campioni[^1].TempoS, traccia[^1].TempoS);
    }

    [Fact]
    public async Task ScollegamentoDuranteLAvvio_SoloLErroreNessunaSerieInterrotta()
    {
        var sensore = new SensoreFinto { ScollegaDuranteAvvio = true };
        var serie = new SerieDalVivo(sensore, Impostazioni, () => _adesso);
        EsitoSerie? interrotta = null;
        serie.Interrotta += (_, e) => interrotta = e;

        await Assert.ThrowsAsync<InvalidOperationException>(() => serie.AvviaAsync());

        Assert.Null(interrotta);
        Assert.False(serie.InCorso);
        Assert.Equal(0, sensore.Iscritti);
    }

    [Fact]
    public async Task IniziaConConcentrica_LaDiscesaArrivaQuandoSiChiudeSenzaSecondoBip()
    {
        // stacco: la ripetizione compare a fine salita senza eccentrica; la discesa che segue deve aggiornare la riga
        var impostazioni = Impostazioni with
        {
            Parametri = new ParametriRilevamento() with { IniziaConEccentrica = false }
        };
        var serie = new SerieDalVivo(_sensore, impostazioni, () => _adesso);
        var campioni = new Traiettoria(100).Fermo(0.5).VaiA(700, 0.6).Fermo(0.5).VaiA(100, 0.8).Fermo(0.8).Campioni();
        IReadOnlyList<RipetizioneDalVivo>? ultimoAggiornamento = null;
        int bip = 0;
        serie.RipetizioniAggiornate += (_, r) => ultimoAggiornamento = r;
        serie.NuovaRipetizione += (_, _) => bip++;
        await serie.AvviaAsync();

        double inviato = _sensore.EmettiFinoA(campioni, 1.6);
        _adesso = 1.6;
        serie.Aggiorna();
        Assert.Single(ultimoAggiornamento!);
        Assert.Null(ultimoAggiornamento![0].Misure.Eccentrica);

        _sensore.EmettiFinoA(campioni, 3.2, inviato);
        _adesso = 3.2;
        serie.Aggiorna();

        Assert.Single(ultimoAggiornamento!);
        Assert.NotNull(ultimoAggiornamento![0].Misure.Eccentrica);
        Assert.Equal(1, bip);
    }

    [Fact]
    public async Task RitardoDalVivo_RipetizioneVisibileEntro150msDallaFineDellaSalita()
    {
        // §3: valore mostrato entro 200 ms dalla fine della ripetizione; aggiornamento ogni 50 ms come nell'interfaccia
        var sensore = new SensoreFinto();
        double adesso = 0;
        var serie = new SerieDalVivo(sensore, Impostazioni, () => adesso);
        await serie.AvviaAsync();
        var campioni = Traiettoria.Squat(3).Campioni();
        var ritardi = new List<double>();
        double inviatoFinoA = double.NegativeInfinity;
        for (int passo = 1; passo <= 150; passo++)
        {
            double t = passo * 0.05;
            inviatoFinoA = sensore.EmettiFinoA(campioni, t, inviatoFinoA);
            adesso = t;
            serie.Aggiorna();
            int viste = serie.Ripetizioni.Count;
            // la salita della ripetizione k (da 0) finisce a 2,2 + 2,2k secondi
            while (ritardi.Count < viste) ritardi.Add(t - (2.2 + 2.2 * ritardi.Count));
        }

        Assert.Equal(3, ritardi.Count);
        Assert.All(ritardi, r => Assert.InRange(r, 0, 0.15));
    }
}
