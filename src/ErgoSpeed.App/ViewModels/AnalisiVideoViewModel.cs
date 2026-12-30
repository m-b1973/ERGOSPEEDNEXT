using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.Analysis.Video;
using ErgoSpeed.Data;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.App.ViewModels;

public sealed record VoceSessione(RiepilogoSessione Dati)
{
    public string Nome => $"{Formato.Data(Dati.DataOra)} · {Dati.Esercizi}";
}

public sealed record VoceSerieVideo(RiepilogoSerie Dati)
{
    public string Nome => $"Serie {Dati.Ordine}: {Dati.NomeEsercizio}, {Formato.Kg(Dati.CaricoKg)}" +
                          (Dati.NumeroVideo == 0 ? "" : $" · {Dati.NumeroVideo} video");
}

/// <summary>Una ripetizione con i suoi istanti notevoli e l'intervallo che occupa nella serie.</summary>
public sealed record VoceRipetizioneVideo(Ripetizione Misure, double InizioS, double FineS, IReadOnlyList<PuntoChiave> Punti)
{
    public string Nome => $"Ripetizione {Misure.Numero}";
}

/// <summary>
/// Video di una serie accanto a velocità e posizione. Qui ci sono i dati e la sincronizzazione; il lettore sta nella vista, che
/// comunica l'istante mostrato con <see cref="Muovi"/> e si sposta quando arriva <see cref="SaltoRichiesto"/>.
/// </summary>
public sealed partial class AnalisiVideoViewModel : ObservableObject, ISezioneAttivabile
{
    private readonly Servizi _servizi;
    private bool _caricamento;
    private (long Sessione, long Serie)? _daAprire;

    /// <summary>La posizione del filo campione per campione, contata dalla posizione iniziale come nell'analisi della ripetizione.</summary>
    public double[] QuoteMm { get; private set; } = [];

    /// <summary>Da dove si contano le posizioni.</summary>
    public string OrigineMm { get; private set; } = "";

    [ObservableProperty] private Voce? _atletaScelto;
    [ObservableProperty] private VoceSessione? _sessioneScelta;
    [ObservableProperty] private VoceSerieVideo? _serieScelta;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HaVideo), nameof(Sincronizzato), nameof(StatoSincronia), nameof(ColoreSincronia), nameof(Rotazione))]
    private VideoCollegato? _videoScelto;

    [ObservableProperty] private VoceRipetizioneVideo? _ripetizioneScelta;
    [ObservableProperty] private VoceAllineamento? _puntoScelto;

    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio;
    [ObservableProperty] private string _testoTempo = "–";
    [ObservableProperty] private string _testoPosizione = "–";
    [ObservableProperty] private string _testoDaIniziale = "";
    [ObservableProperty] private string _testoVelocita = "–";
    [ObservableProperty] private string _testoRipetizione = "–";

    public AnalisiVideoViewModel(Servizi servizi)
    {
        _servizi = servizi;
        _coloreMessaggio = Colori.TestoSecondario;
    }

    public ObservableCollection<Voce> Atleti { get; } = [];
    public ObservableCollection<VoceSessione> Sessioni { get; } = [];
    public ObservableCollection<VoceSerieVideo> Serie { get; } = [];
    public ObservableCollection<VideoCollegato> Video { get; } = [];
    public ObservableCollection<VoceRipetizioneVideo> Ripetizioni { get; } = [];
    public ObservableCollection<VoceAllineamento> Punti { get; } = [];

    public SegnaleFiltrato Segnale { get; private set; } = SegnaleFiltrato.Vuoto;

    /// <summary>Il file del video scelto; null se non c'è o non si trova più.</summary>
    public string? Percorso { get; private set; }

    public Fotogrammi Fotogrammi { get; private set; } = new(VideoSuDisco.FotogrammiPredefiniti);

    /// <summary>Istante del video mostrato adesso.</summary>
    public double TempoVideoS { get; private set; }

    /// <summary>Istante della serie che corrisponde al video; null se non è sincronizzato.</summary>
    public double? TempoSerieS => VideoScelto?.Sincronia?.SerieS(TempoVideoS);

    private int _orientamento;

    /// <summary>Gradi in senso orario: quelli scritti nel file più quelli scelti con «Ruota».</summary>
    public int Rotazione => (_orientamento + (VideoScelto?.Rotazione ?? 0)) % 360;

    public bool HaVideo => Percorso is not null;
    public bool Sincronizzato => VideoScelto?.Sincronia is not null;

    public string StatoSincronia => VideoScelto?.Sincronia switch
    {
        null when !HaVideo => "",
        null => "Da sincronizzare",
        { Secondo: null } => "Sincronizzato",
        { Rapporto: > 0.98 and < 1.02 } => "Sincronizzato su due punti, velocità normale",
        { Rapporto: var r } => $"Sincronizzato su due punti: video {(r > 1 ? "rallentato" : "accelerato")} {Formato.Num(r > 1 ? r : 1 / r, "0.0")}×",
    };

    public Brush ColoreSincronia => Sincronizzato ? Colori.Verde : Colori.Giallo;

    /// <summary>La serie è cambiata: grafici da ridisegnare.</summary>
    public event EventHandler? SerieCambiata;
    /// <summary>Un altro file da aprire, oppure nessuno.</summary>
    public event EventHandler? VideoCambiato;
    /// <summary>L'istante mostrato o la sincronizzazione sono cambiati: cursore e punti da aggiornare.</summary>
    public event EventHandler? CursoreMosso;
    /// <summary>Il lettore deve andare a questo istante del video.</summary>
    public event EventHandler<double>? SaltoRichiesto;

    /// <summary>La sezione, quando si apre, mostra questa serie (dallo Storico).</summary>
    public void Prepara(long sessioneId, long serieId) => _daAprire = (sessioneId, serieId);

    public void Attivata()
    {
        long? sessione = _daAprire?.Sessione ?? SessioneScelta?.Dati.Id, serie = _daAprire?.Serie ?? SerieScelta?.Dati.Id;
        long? video = VideoScelto?.Id;
        double tempo = TempoVideoS;
        _daAprire = null;
        Prova("Archivio non disponibile", () =>
        {
            long? atleta = sessione is { } id && _servizi.Archivio.Sessioni(new FiltroSessioni(SessioneId: id)).FirstOrDefault() is { } s
                ? s.AtletaId : AtletaScelto?.Id;
            _caricamento = true;
            try
            {
                Atleti.Clear();
                foreach (var a in _servizi.Archivio.Atleti()) Atleti.Add(new Voce(a.NomeCompleto, a.Id));
                AtletaScelto = Atleti.FirstOrDefault(v => v.Id == atleta) ?? Atleti.FirstOrDefault();
            }
            finally
            {
                _caricamento = false;
            }
            CaricaSessioni(sessione, serie);
            // riaprendo la sezione si torna dov'era
            if (VideoScelto is not null && Video.FirstOrDefault(v => v.Id == video) is { } stesso)
            {
                VideoScelto = stesso;
                Vai(tempo);
            }
        });
    }

    partial void OnAtletaSceltoChanged(Voce? value)
    {
        if (!_caricamento) Prova("Sessioni non leggibili", () => CaricaSessioni(null, null));
    }

    partial void OnSessioneSceltaChanged(VoceSessione? value)
    {
        if (!_caricamento) Prova("Serie non leggibili", () => CaricaSerie(null));
    }

    partial void OnSerieSceltaChanged(VoceSerieVideo? value)
    {
        if (!_caricamento) Prova("Serie non leggibile", ApriSerie);
    }

    partial void OnVideoSceltoChanged(VideoCollegato? value)
    {
        if (!_caricamento) ApriVideo();
    }

    partial void OnRipetizioneSceltaChanged(VoceRipetizioneVideo? value)
    {
        if (_caricamento) return;
        CaricaPunti();
        VaiAlPunto();
        CursoreMosso?.Invoke(this, EventArgs.Empty);
    }

    partial void OnPuntoSceltoChanged(VoceAllineamento? value)
    {
        if (_caricamento) return;
        VaiAlPunto();
        CursoreMosso?.Invoke(this, EventArgs.Empty);
    }

    private void CaricaSessioni(long? sessione, long? serie)
    {
        _caricamento = true;
        try
        {
            Sessioni.Clear();
            if (AtletaScelto?.Id is { } atleta)
                foreach (var s in _servizi.Archivio.Sessioni(new FiltroSessioni(atleta), StoricoViewModel.Limite)) Sessioni.Add(new VoceSessione(s));
            SessioneScelta = Sessioni.FirstOrDefault(s => s.Dati.Id == sessione) ?? Sessioni.FirstOrDefault();
        }
        finally
        {
            _caricamento = false;
        }
        CaricaSerie(serie);
    }

    private void CaricaSerie(long? serie)
    {
        _caricamento = true;
        try
        {
            Serie.Clear();
            if (SessioneScelta is { } sessione)
                foreach (var s in _servizi.Archivio.SerieDellaSessione(sessione.Dati.Id)) Serie.Add(new VoceSerieVideo(s));
            // senza una richiesta precisa si parte dalla prima che ha un video
            SerieScelta = Serie.FirstOrDefault(s => s.Dati.Id == serie) ?? Serie.FirstOrDefault(s => s.Dati.NumeroVideo > 0) ?? Serie.FirstOrDefault();
        }
        finally
        {
            _caricamento = false;
        }
        ApriSerie();
    }

    private void ApriSerie()
    {
        _caricamento = true;
        try
        {
            Segnale = SegnaleFiltrato.Vuoto;
            (QuoteMm, OrigineMm) = ([], "");
            Ripetizioni.Clear();
            Punti.Clear();
            Video.Clear();
            RipetizioneScelta = null;
            VideoScelto = null;
            if (SerieScelta is { } scelta)
            {
                var serie = _servizi.Archivio.LeggiSerie(scelta.Dati.Id);
                bool versoAlto = _servizi.Archivio.Esercizi().First(e => e.Id == serie.EsercizioId).ConcentricaVersoAlto;
                if (serie.Campioni.Count > 1) Segnale = ElaborazioneSegnale.Elabora(serie.Campioni);
                var misure = serie.Ripetizioni.Select(r => r.Misure).ToList();
                // un solo zero per tutta la serie; senza ripetizioni resta quello del sensore
                var (zeroMm, iniziale) = misure.Count > 0 ? PuntiChiave.Zero(Segnale, misure, 0, versoAlto) : (0, false);
                OrigineMm = iniziale ? "dalla posizione iniziale" : misure.Count > 0 ? "dall'inizio della prima salita" : "dallo zero del sensore";
                QuoteMm = Segnale.PosizioneM.Select(p => p * 1000 - zeroMm).ToArray();
                for (int i = 0; i < misure.Count; i++)
                {
                    var (inizio, fine) = IntervalloRipetizione.Di(misure[i]);
                    var punti = PuntiChiave.Di(Segnale, misure[i], versoAlto).Select(p => p with { PosizioneMm = p.PosizioneMm - zeroMm }).ToList();
                    // nei salti la ripetizione comprende volo e atterraggio, ma non entra in quella dopo
                    if (punti.Count > 0) fine = Math.Max(fine, punti[^1].TempoS);
                    if (i + 1 < misure.Count) fine = Math.Min(fine, IntervalloRipetizione.Di(misure[i + 1]).Inizio);
                    Ripetizioni.Add(new VoceRipetizioneVideo(misure[i], inizio, fine, punti));
                }
                RipetizioneScelta = Ripetizioni.FirstOrDefault();
                CaricaPunti();
                foreach (var v in _servizi.Archivio.VideoDellaSerie(serie.Id)) Video.Add(v);
                VideoScelto = Video.FirstOrDefault();
            }
        }
        finally
        {
            _caricamento = false;
        }
        SerieCambiata?.Invoke(this, EventArgs.Empty);
        ApriVideo();
    }

    /// <summary>I punti della ripetizione scelta; resta lo stesso di prima se c'è, altrimenti il più basso.</summary>
    private void CaricaPunti()
    {
        bool prima = _caricamento;
        _caricamento = true;
        var tipo = PuntoScelto?.Tipo ?? TipoPunto.PuntoBasso;
        Punti.Clear();
        foreach (var p in RipetizioneScelta?.Punti ?? []) Punti.Add(new VoceAllineamento(p.Tipo, p.Nome));
        PuntoScelto = Punti.FirstOrDefault(p => p.Tipo == tipo) ?? Punti.FirstOrDefault(p => p.Tipo == TipoPunto.PuntoBasso) ?? Punti.FirstOrDefault();
        _caricamento = prima;
    }

    private void ApriVideo()
    {
        Percorso = null;
        _orientamento = 0;
        TempoVideoS = 0;
        Mostra("", errore: false);
        if (VideoScelto is { } video)
            Prova("Video non disponibile", () =>
            {
                string cartella = _servizi.Archivio.LeggiCartellaVideo();
                Percorso = CartellaVideo.Trova(video.Percorso, cartella);
                if (Percorso is not null) _orientamento = VideoSuDisco.Orientamento(Percorso);
                if (Percorso is null)
                    Mostra($"«{video.Nome}» non si trova più: è stato spostato, rinominato o cancellato. Rimettilo in {cartella} con lo stesso nome.", errore: true);
                else if (VideoSuDisco.FotogrammiAlSecondo(Percorso) is { } fps) Fotogrammi = new Fotogrammi(fps);
                else
                {
                    Fotogrammi = new Fotogrammi(VideoSuDisco.FotogrammiPredefiniti);
                    Mostra("Windows non dice quanti fotogrammi al secondo ha il video: avanti e indietro si muovono di 1/30 di secondo.", errore: false);
                }
            });
        OnPropertyChanged(nameof(HaVideo));
        OnPropertyChanged(nameof(DettaglioVideo));
        OnPropertyChanged(nameof(Rotazione));
        AvvisaSincronia();
        VideoCambiato?.Invoke(this, EventArgs.Empty);
    }

    public string DettaglioVideo => HaVideo ? $"{Formato.Num(Fotogrammi.AlSecondo, "0.##")} fotogrammi/s" : "";

    /// <summary>Il punto scelto della ripetizione scelta, sul tempo della serie.</summary>
    public PuntoChiave? PuntoAttuale => RipetizioneScelta?.Punti.FirstOrDefault(p => p.Tipo == PuntoScelto?.Tipo);

    /// <summary>La vista dice quale istante del video sta mostrando.</summary>
    public void Muovi(double videoS)
    {
        TempoVideoS = videoS;
        Leggi();
        CursoreMosso?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Clic o trascinamento sui grafici: il video va all'istante corrispondente.</summary>
    public void VaiAllaSerie(double serieS)
    {
        if (VideoScelto?.Sincronia is { } s) Vai(s.VideoS(serieS));
        else if (HaVideo) Mostra("Prima sincronizza il video: poi un clic sul grafico lo porta a quell'istante.", errore: false);
    }

    private void Vai(double videoS)
    {
        // se il lettore non è ancora aperto, si parte da qui
        if (SaltoRichiesto is null) TempoVideoS = Math.Max(0, videoS);
        else SaltoRichiesto(this, videoS);
    }

    private void VaiAlPunto()
    {
        if (Sincronizzato && PuntoAttuale is { } p) VaiAllaSerie(p.TempoS);
    }

    [RelayCommand]
    private void RipetizionePrecedente() => Scorri(-1);

    [RelayCommand]
    private void RipetizioneSuccessiva() => Scorri(+1);

    /// <summary>Dalla ripetizione che si sta guardando, non da quella scelta prima.</summary>
    private void Scorri(int passo)
    {
        if (Ripetizioni.Count == 0) return;
        int ora = RipetizioneScelta is { } r ? Ripetizioni.IndexOf(r) : 0;
        if (TempoSerieS is { } t && IntervalloRipetizione.AlTempo(Ripetizioni.Select(x => x.Misure).ToList(), t) is { } i) ora = i;
        int nuova = Math.Clamp(ora + passo, 0, Ripetizioni.Count - 1);
        if (RipetizioneScelta != Ripetizioni[nuova]) RipetizioneScelta = Ripetizioni[nuova];
        else VaiAlPunto();
    }

    /// <summary>L'istante mostrato diventa quello del punto scelto; il video si considera a velocità normale.</summary>
    [RelayCommand]
    private void Sincronizza()
    {
        if (!HaVideo || PuntoAttuale is not { } p) return;
        Salva(new SincroniaVideo(new PuntoSincronia(TempoVideoS, p.TempoS)),
            $"Sincronizzato: «{p.Nome}» della ripetizione {RipetizioneScelta!.Misure.Numero}. Controlla un'altra ripetizione: se il video è al rallentatore serve il secondo punto.");
    }

    /// <summary>Secondo istante in comune: ricava di quanto il video è rallentato.</summary>
    [RelayCommand]
    private void SecondoPunto()
    {
        if (VideoScelto?.Sincronia is not { } s || PuntoAttuale is not { } p) return;
        var secondo = new PuntoSincronia(TempoVideoS, p.TempoS);
        if (SincroniaVideo.Problema(s.Primo, secondo) is { } problema)
        {
            Mostra(problema, errore: true);
            return;
        }
        Salva(s with { Secondo = secondo }, "Secondo punto salvato: adesso il grafico segue la velocità vera del video.");
    }

    /// <summary>Corregge di un fotogramma: il video resta fermo, il cursore si sposta sul grafico.</summary>
    [RelayCommand]
    private void Correggi(string verso)
    {
        if (VideoScelto?.Sincronia is not { } s) return;
        Salva(s.Sposta((verso == "+" ? -1 : 1) / Fotogrammi.AlSecondo), "Corretto di un fotogramma.");
    }

    [RelayCommand]
    private void TogliSincronia() => Salva(null, "Sincronizzazione tolta.");

    private void Salva(SincroniaVideo? s, string fatto)
    {
        if (VideoScelto is not { } video) return;
        Prova("Sincronizzazione non salvata", () =>
        {
            _servizi.Archivio.SalvaSincronia(video.Id, s);
            Sostituisci(video with { Sincronia = s });
            Mostra(fatto, errore: false);
        });
    }

    [RelayCommand]
    private void Ruota()
    {
        if (VideoScelto is not { } video) return;
        Prova("Rotazione non salvata", () =>
        {
            int gradi = (video.Rotazione + 90) % 360;
            _servizi.Archivio.SalvaRotazione(video.Id, gradi);
            Sostituisci(video with { Rotazione = gradi });
        });
    }

    /// <summary>Aggiorna il video scelto senza riaprire il file.</summary>
    private void Sostituisci(VideoCollegato nuovo)
    {
        _caricamento = true;
        int i = Video.ToList().FindIndex(v => v.Id == nuovo.Id);
        Video[i] = nuovo;
        VideoScelto = nuovo;
        _caricamento = false;
        AvvisaSincronia();
    }

    private void AvvisaSincronia()
    {
        OnPropertyChanged(nameof(Sincronizzato));
        OnPropertyChanged(nameof(StatoSincronia));
        OnPropertyChanged(nameof(ColoreSincronia));
        Leggi();
        CursoreMosso?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task AggiungiVideo()
    {
        if (SessioneScelta is not { } sessione || SerieScelta is not { } serie) return;
        await CollegaVideo(sessione, serie, VideoSuDisco.Scegli(serie.Dati));
    }

    internal async Task CollegaVideo(VoceSessione sessione, VoceSerieVideo serie, IReadOnlyList<string> file)
    {
        if (file.Count == 0) return;
        string? errore = null;
        try
        {
            for (int i = 0; i < file.Count; i++)
            {
                Mostra($"Copio il video {i + 1} di {file.Count} nella cartella dei video…", errore: false);
                await VideoSuDisco.CollegaAsync(_servizi.Archivio, sessione.Dati, serie.Dati, file[i]);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or SqliteException)
        {
            errore = $"Video non collegato: {e.Message}";
        }
        // durante la copia si può essere passati a un'altra serie
        if (SerieScelta?.Dati.Id == serie.Dati.Id)
            Prova("Serie non leggibile", () =>
            {
                var prima = Video.Select(v => v.Id).ToHashSet();
                CaricaSerie(serie.Dati.Id);
                if (Video.FirstOrDefault(v => !prima.Contains(v.Id)) is { } nuovo) VideoScelto = nuovo;
            });
        if (errore is not null) Mostra(errore, errore: true);
    }

    /// <summary>Numeri dell'istante mostrato.</summary>
    private void Leggi()
    {
        var s = Segnale;
        int i = TempoSerieS is { } t ? (int)Math.Round((t - s.T0) * s.Fs) : -1;
        if (i < 0 || i >= s.Lunghezza)
        {
            (TestoTempo, TestoPosizione, TestoDaIniziale, TestoVelocita) = ("–", "–", "", "–");
            TestoRipetizione = Sincronizzato ? "fuori dalla serie" : "–";
            return;
        }
        double ora = s.Tempo(i);
        TestoTempo = $"{Formato.Num(ora, "0.00")} s";
        TestoPosizione = $"{Formato.Num(Math.Round(QuoteMm[i]) + 0.0, "0")} mm";
        TestoDaIniziale = OrigineMm;
        TestoVelocita = $"{Formato.Num(s.VelocitaMs[i], "0.00")} m/s";
        TestoRipetizione = Ripetizioni.FirstOrDefault(r => ora >= r.InizioS && ora <= r.FineS) is { } rip ? $"ripetizione {rip.Misure.Numero}" : "tra le ripetizioni";
    }

    public void VideoNonLeggibile() =>
        Mostra("Windows non riesce a mostrare questo video. Se viene da un iPhone è probabilmente in formato HEVC: installa «Estensioni video HEVC» dal " +
               "Microsoft Store, oppure filma in formato «Più compatibile» (Impostazioni › Fotocamera › Formati).", errore: true);

    public void FuoriDalVideo() => Mostra("Il video non riprende quell'istante della serie.", errore: false);

    private void Prova(string cosa, Action azione)
    {
        try
        {
            azione();
        }
        catch (Exception e) when (e is SqliteException or IOException or KeyNotFoundException or NotSupportedException or InvalidOperationException)
        {
            Mostra($"{cosa}: {e.Message}", errore: true);
        }
    }

    private void Mostra(string testo, bool errore)
    {
        Messaggio = testo;
        ColoreMessaggio = errore ? Colori.Rosso : Colori.TestoSecondario;
    }
}
