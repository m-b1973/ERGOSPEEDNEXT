using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.Data;
using ErgoSpeed.Reports;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace ErgoSpeed.App.ViewModels;

/// <summary>Voce di un filtro: Id null = tutti.</summary>
public sealed record Voce(string Nome, long? Id);

/// <summary>Metrica scelta per un grafico dello Storico; Id vuoto = nessuna (solo per la seconda).</summary>
public sealed record VoceGrafico(string Id, string Nome, string Unita)
{
    public static VoceGrafico Nessuna { get; } = new("", "— nessuna —", "");
    public override string ToString() => Nome;
}

public sealed class RigaSessione(RiepilogoSessione s)
{
    public long Id => s.Id;
    public RiepilogoSessione Dati => s;
    public string Data => Formato.Data(s.DataOra);
    public string Atleta => s.NomeAtleta;
    /// <summary>Gli esercizi e, se la sessione non è un normale allenamento, di che tipo è.</summary>
    public string Contenuto => s.Tipo == TipoSessione.Profilo ? s.Esercizi + " (profilo)" : s.Esercizi;
    public int Serie => s.NumeroSerie;
    public string Titolo => $"{s.NomeAtleta} · {Formato.Data(s.DataOra)}";
    public string Sottotitolo => string.Join(" · ", new[]
    {
        s.Tipo == TipoSessione.Profilo ? "Sessione di profilo" : "Allenamento", s.Esercizi,
        s.NumeroSerie == 1 ? "1 serie" : $"{s.NumeroSerie} serie", "massa " + Formato.Kg(s.MassaCorporeaKg),
        s.Importata ? "importata" : "",
    }.Where(t => t.Length > 0));
    public string Note => s.Note ?? "";
}

public sealed partial class RigaSerie(RiepilogoSerie s) : ObservableObject
{
    /// <summary>Video collegati; cambia senza ricaricare la tabella.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TestoVideo))]
    private int _numeroVideo = s.NumeroVideo;

    public string TestoVideo => NumeroVideo == 0 ? "" : NumeroVideo.ToString();
    public long Id => s.Id;
    public RiepilogoSerie Dati => s;
    public int Ordine => s.Ordine;
    public string Esercizio => s.NomeEsercizio;
    public string Carico => Formato.Kg(s.CaricoKg);
    public string Stato => s.Stato == StatoSerie.Interrotta ? "interrotta" : "completa";
    public string Origine => s.Origine switch
    {
        OrigineSerie.ImportataGrezza => "da file grezzo",
        OrigineSerie.ImportataRiepilogo => "da riepilogo (misure del vecchio programma)",
        _ => "acquisita",
    };
    public int Ripetizioni => s.RipetizioniValide;
    /// <summary>Le correzioni fatte dopo il salvataggio, in una riga; il testo completo nel suggerimento.</summary>
    public string Correzioni => s.Correzioni?.Replace("\n", " · ") ?? "";
    public string? CorrezioniComplete => s.Correzioni;
    public string Migliore => s.Migliore is { } v
        ? $"{Formato.Num(v, "0.00")} m/s ({(s.Metrica == MetricaPrincipale.Mpv ? "MPV" : "V media")})" : "–";
}

/// <summary>Una ripetizione nella tabella dello Storico: i testi delle metriche dell'elenco unico per Id.</summary>
public sealed class RigaRipetizioneStorico(RipetizioneArchiviata r, ContestoMetrica c)
{
    public string Numero => r.Esclusa ? $"{r.Misure.Numero} (esclusa)" : $"{r.Misure.Numero}";
    public Ripetizione Misure => r.Misure;
    public bool Esclusa => r.Esclusa;
    /// <summary>Per leggere qualunque metrica dell'elenco unico, anche nei grafici.</summary>
    public ContestoMetrica Contesto => c;
    public IReadOnlyDictionary<string, string> Testi { get; } = CatalogoMetriche.DiRipetizione
        .ToDictionary(m => m.Id, m => Formato.Num(m.Valore!(c), m.Formato));
    public Brush Colore => r.Esclusa ? Colori.TestoSecondario : Colori.Testo;
}

public sealed partial class StoricoViewModel : ObservableObject, ISezioneAttivabile
{
    public const int Limite = 500;
    private const string ChiaveColonne = "Storico.Colonne";

    private readonly Servizi _servizi;
    private bool _caricamento;

    [ObservableProperty] private Voce? _atletaFiltro;
    [ObservableProperty] private Voce? _esercizioFiltro;
    [ObservableProperty] private DateTime? _da;
    [ObservableProperty] private DateTime? _a;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SessioneAperta), nameof(NessunaSessione), nameof(NoteModificate), nameof(MassaModificata))]
    private RigaSessione? _sessioneSelezionata;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TitoloRipetizioni), nameof(SerieScelta))]
    private RigaSerie? _serieSelezionata;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoteModificate))]
    private string _noteSessione = "";

    [ObservableProperty] private string _riepilogoElenco = "";
    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio;

    public StoricoViewModel(Servizi servizi)
    {
        _servizi = servizi;
        _coloreMessaggio = Colori.TestoSecondario;
        Colonne = new SceltaColonne(ChiaveColonne, _servizi.Archivio.LeggiImpostazione, SalvaColonne);

        OpzioniBarre = ColonneAllenamento.Scelte.Select(m => new VoceGrafico(m.Id, m.Intestazione, m.Unita)).ToList();
        OpzioniBarreSeconda = [VoceGrafico.Nessuna, .. OpzioniBarre];
        OpzioniTracciaSeconda = [VoceGrafico.Nessuna, .. OpzioniTraccia];
        _caricamento = true; // la lettura delle scelte non deve riscriverle
        var (b1, b2) = LeggiScelta(ChiaveBarre, "mpv", "v_media_ecc");
        _barraPrima = OpzioniBarre.FirstOrDefault(v => v.Id == b1) ?? OpzioniBarre[0];
        _barraSeconda = OpzioniBarreSeconda.FirstOrDefault(v => v.Id == b2) ?? VoceGrafico.Nessuna;
        var (t1, t2) = LeggiScelta(ChiaveTraccia, CurvaPosizione, "");
        _curvaPrima = OpzioniTraccia.FirstOrDefault(v => v.Id == t1) ?? OpzioniTraccia[0];
        _curvaSeconda = OpzioniTracciaSeconda.FirstOrDefault(v => v.Id == t2) ?? VoceGrafico.Nessuna;
        try
        {
            _elencoNascosto = _servizi.Archivio.LeggiImpostazione(ChiaveElenco) == "nascosto";
        }
        catch (SqliteException)
        {
            // l'elenco resta visibile
        }
        _caricamento = false;
    }

    private const string ChiaveElenco = "Storico.Elenco";

    /// <summary>Elenco delle sessioni nascosto per dare tutta la larghezza ai grafici; si ricorda tra un avvio e l'altro.</summary>
    [ObservableProperty] private bool _elencoNascosto;

    partial void OnElencoNascostoChanged(bool value)
    {
        if (_caricamento) return;
        try
        {
            _servizi.Archivio.ScriviImpostazione(ChiaveElenco, value ? "nascosto" : "visibile");
        }
        catch (SqliteException e)
        {
            Mostra($"Scelta dell'elenco non salvata: {e.Message}", errore: true);
        }
    }

    private const string ChiaveBarre = "Storico.GraficoBarre";
    private const string ChiaveTraccia = "Storico.GraficoTraccia";
    public const string CurvaPosizione = "posizione";
    public const string CurvaVelocita = "velocita";
    public const string CurvaAccelerazione = "accelerazione";

    /// <summary>Metriche delle barre: le stesse della tabella delle ripetizioni.</summary>
    public IReadOnlyList<VoceGrafico> OpzioniBarre { get; }
    public IReadOnlyList<VoceGrafico> OpzioniBarreSeconda { get; }

    /// <summary>Curve nel tempo: dalla posizione del filo, filtrata come per le metriche.</summary>
    public IReadOnlyList<VoceGrafico> OpzioniTraccia { get; } =
    [
        new(CurvaPosizione, "Posizione (mm)", "mm"),
        new(CurvaVelocita, "Velocità (m/s)", "m/s"),
        new(CurvaAccelerazione, "Accelerazione (m/s²)", "m/s²"),
    ];
    public IReadOnlyList<VoceGrafico> OpzioniTracciaSeconda { get; }

    [ObservableProperty] private VoceGrafico _barraPrima;
    [ObservableProperty] private VoceGrafico _barraSeconda;
    [ObservableProperty] private VoceGrafico _curvaPrima;
    [ObservableProperty] private VoceGrafico _curvaSeconda;

    /// <summary>Cambiata una delle metriche dei grafici: la vista li ridisegna.</summary>
    public event EventHandler? GraficiCambiati;

    partial void OnBarraPrimaChanged(VoceGrafico value) => SalvaGrafico(ChiaveBarre, BarraPrima, BarraSeconda);
    partial void OnBarraSecondaChanged(VoceGrafico value) => SalvaGrafico(ChiaveBarre, BarraPrima, BarraSeconda);
    partial void OnCurvaPrimaChanged(VoceGrafico value) => SalvaGrafico(ChiaveTraccia, CurvaPrima, CurvaSeconda);
    partial void OnCurvaSecondaChanged(VoceGrafico value) => SalvaGrafico(ChiaveTraccia, CurvaPrima, CurvaSeconda);

    private (string Prima, string Seconda) LeggiScelta(string chiave, string prima, string seconda)
    {
        try
        {
            if (_servizi.Archivio.LeggiImpostazione(chiave) is { } testo && testo.Split(';') is [var a, var b])
                return (a, b);
        }
        catch (SqliteException)
        {
            // restano le metriche di partenza
        }
        return (prima, seconda);
    }

    private void SalvaGrafico(string chiave, VoceGrafico? prima, VoceGrafico? seconda)
    {
        if (_caricamento || prima is null || seconda is null) return;
        GraficiCambiati?.Invoke(this, EventArgs.Empty);
        try
        {
            _servizi.Archivio.ScriviImpostazione(chiave, $"{prima.Id};{seconda.Id}");
        }
        catch (SqliteException e)
        {
            Mostra($"Scelta delle metriche del grafico non salvata: {e.Message}", errore: true);
        }
    }

    /// <summary>Colonne della tabella delle ripetizioni e loro ordine, scelti come in Allenamento ma ricordati a parte.</summary>
    public SceltaColonne Colonne { get; }

    private void SalvaColonne(string chiave, string valore)
    {
        try
        {
            _servizi.Archivio.ScriviImpostazione(chiave, valore);
        }
        catch (SqliteException e)
        {
            Mostra($"Scelta delle colonne non salvata: {e.Message}", errore: true);
        }
    }

    public ObservableCollection<Voce> FiltriAtleta { get; } = [];
    public ObservableCollection<Voce> FiltriEsercizio { get; } = [];
    public ObservableCollection<RigaSessione> Sessioni { get; } = [];
    public ObservableCollection<RigaSerie> Serie { get; } = [];
    public ObservableCollection<RigaRipetizioneStorico> Ripetizioni { get; } = [];

    public bool SessioneAperta => SessioneSelezionata is not null;
    public bool NessunaSessione => SessioneSelezionata is null;
    public bool NoteModificate => SessioneSelezionata is { } s && NoteSessione != s.Note;

    public string TitoloRipetizioni => SerieSelezionata is { } s
        ? $"Ripetizioni della serie {s.Ordine}: {s.Esercizio}, {s.Carico}" : "Ripetizioni";

    /// <summary>Per i grafici della vista; null = nessuna serie selezionata.</summary>
    public event EventHandler<SerieSalvata?>? SerieCaricata;

    /// <summary>Ripetizione scelta nella tabella o con un clic sui grafici: i grafici la evidenziano.</summary>
    [ObservableProperty] private RigaRipetizioneStorico? _ripetizioneSelezionata;

    public event EventHandler? SelezioneCambiata;

    partial void OnRipetizioneSelezionataChanged(RigaRipetizioneStorico? value) => SelezioneCambiata?.Invoke(this, EventArgs.Empty);

    public int IndiceSelezionato => RipetizioneSelezionata is { } r ? Ripetizioni.IndexOf(r) : -1;

    public void SelezionaRipetizione(int indice)
    {
        if (indice >= 0 && indice < Ripetizioni.Count) RipetizioneSelezionata = Ripetizioni[indice];
    }

    public void SelezionaAlTempo(double tempoS)
    {
        if (IntervalloRipetizione.AlTempo(Ripetizioni.Select(r => r.Misure).ToList(), tempoS) is { } i) SelezionaRipetizione(i);
    }

    /// <summary>Serie disegnata adesso: la vista, ricreata a ogni apertura della sezione, la ridisegna quando si collega.</summary>
    public SerieSalvata? SerieMostrata { get; private set; }

    public void Attivata()
    {
        try
        {
            _caricamento = true;
            long? atleta = AtletaFiltro?.Id, esercizio = EsercizioFiltro?.Id;
            FiltriAtleta.Clear();
            FiltriAtleta.Add(new Voce("Tutti gli atleti", null));
            foreach (var a in _servizi.Archivio.Atleti()) FiltriAtleta.Add(new Voce(a.NomeCompleto, a.Id));
            FiltriEsercizio.Clear();
            FiltriEsercizio.Add(new Voce("Tutti gli esercizi", null));
            foreach (var e in _servizi.Archivio.Esercizi()) FiltriEsercizio.Add(new Voce(e.Nome, e.Id));
            AtletaFiltro = FiltriAtleta.FirstOrDefault(v => v.Id == atleta) ?? FiltriAtleta[0];
            EsercizioFiltro = FiltriEsercizio.FirstOrDefault(v => v.Id == esercizio) ?? FiltriEsercizio[0];
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
        }
        finally
        {
            _caricamento = false;
        }
        CaricaSessioni();
    }

    partial void OnAtletaFiltroChanged(Voce? value) => CaricaSessioni();
    partial void OnEsercizioFiltroChanged(Voce? value) => CaricaSessioni();
    partial void OnDaChanged(DateTime? value) => CaricaSessioni();
    partial void OnAChanged(DateTime? value) => CaricaSessioni();

    partial void OnSessioneSelezionataChanged(RigaSessione? value)
    {
        Serie.Clear();
        Ripetizioni.Clear();
        MostraSerie(null);
        Modifica = null;
        NoteSessione = value?.Note ?? "";
        MassaTesto = value is null ? "" : Formato.Num(value.Dati.MassaCorporeaKg, "0.##");
        if (value is null) return;
        try
        {
            foreach (var s in _servizi.Archivio.SerieDellaSessione(value.Id)) Serie.Add(new RigaSerie(s));
            SerieSelezionata = Serie.FirstOrDefault();
        }
        catch (SqliteException e)
        {
            Mostra(e.Message, errore: true);
        }
    }

    partial void OnSerieSelezionataChanged(RigaSerie? value)
    {
        Modifica = null;
        Ripetizioni.Clear();
        CaricaVideo();
        if (value is null)
        {
            MostraSerie(null);
            return;
        }
        try
        {
            var serie = _servizi.Archivio.LeggiSerie(value.Id);
            var sessione = SessioneSelezionata?.Dati;
            var esercizio = _servizi.Archivio.Esercizi().FirstOrDefault(e => e.Id == serie.EsercizioId);
            var profilo = sessione is null ? null
                : _servizi.Archivio.UltimoProfilo(sessione.AtletaId, serie.EsercizioId)?.CaricoVelocita;
            var contesti = ContestiMetriche.DellaSerie(serie, sessione?.MassaCorporeaKg ?? double.NaN, profilo,
                esercizio?.MvtMs ?? double.NaN);
            for (int i = 0; i < serie.Ripetizioni.Count; i++)
                Ripetizioni.Add(new RigaRipetizioneStorico(serie.Ripetizioni[i], contesti[i]));
            MostraSerie(serie);
        }
        catch (Exception e) when (e is SqliteException or KeyNotFoundException or NotSupportedException)
        {
            Mostra($"Serie non leggibile: {e.Message}", errore: true);
        }
    }

    public bool SerieScelta => SerieSelezionata is not null;

    /// <summary>La modifica delle ripetizioni in corso; null = la tabella mostra le misure.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InModifica), nameof(FuoriModifica))]
    private ModificaRipetizioniViewModel? _modifica;

    public bool InModifica => Modifica is not null;
    public bool FuoriModifica => Modifica is null;

    /// <summary>La massa corporea della sessione, correggibile nell'intestazione.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MassaModificata))]
    private string _massaTesto = "";

    public bool MassaModificata => SessioneSelezionata is { } s && MassaTesto != Formato.Num(s.Dati.MassaCorporeaKg, "0.##");

    [RelayCommand]
    private void ModificaRipetizioni()
    {
        if (SerieSelezionata is not { } serie) return;
        try
        {
            var modifica = new ModificaRipetizioniViewModel(_servizi, Serie.Select(r => r.Dati).ToList(), serie.Id);
            modifica.Salvata += (_, _) =>
            {
                Modifica = null;
                Ricarica(modifica.SerieDaMostrare);
                Mostra(modifica.Esito, errore: false);
            };
            Modifica = modifica;
        }
        catch (Exception e) when (e is SqliteException or KeyNotFoundException or InvalidOperationException
                                      or NotSupportedException)
        {
            Mostra($"Serie non modificabile: {e.Message}", errore: true);
        }
    }

    [RelayCommand]
    private void AnnullaModifica() => Modifica = null;

    [RelayCommand]
    private void SalvaMassa()
    {
        if (SessioneSelezionata is not { } sessione) return;
        if (!Live.Numeri.ProvaLeggi(MassaTesto, out double massa))
        {
            Mostra("Massa corporea non valida: scrivi un numero in kg.", errore: true);
            return;
        }
        var correzione = new Live.CorrezioneSerie(_servizi.Archivio);
        Live.AnteprimaCorrezione anteprima;
        try
        {
            anteprima = correzione.PreparaMassa(sessione.Id, massa, DateTime.Now);
        }
        catch (Exception e) when (e is ArgumentException or KeyNotFoundException or SqliteException or NotSupportedException)
        {
            Mostra(e.Message, errore: true);
            return;
        }
        if (anteprima.NienteDaFare) return;
        string testo = string.Join("\n", anteprima.Cambiamenti.Select(t => "• " + t)) +
                       (anteprima.Avvisi.Count > 0 ? "\n\n" + string.Join("\n", anteprima.Avvisi.Select(t => "⚠ " + t)) : "") +
                       "\n\nPrima di salvare viene fatto un backup dell'archivio. Correggere la massa?";
        if (MessageBox.Show(testo, "Massa corporea della sessione", MessageBoxButton.YesNo, MessageBoxImage.Question,
                MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try
        {
            Backup.Crea(_servizi.Archivio, DateTime.Now);
            correzione.Applica(anteprima);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException
                                      or KeyNotFoundException or SqliteException)
        {
            Mostra($"Massa non salvata: {e.Message}", errore: true);
            return;
        }
        Ricarica(SerieSelezionata?.Id ?? 0);
        Mostra($"Massa corporea della sessione corretta in {Formato.Kg(massa)}.", errore: false);
    }

    /// <summary>Dopo una correzione: rilegge elenco, sessione e serie, e torna sulla serie indicata.</summary>
    private void Ricarica(long serieId)
    {
        long? sessione = SessioneSelezionata?.Id;
        SessioneSelezionata = null;
        CaricaSessioni();
        SessioneSelezionata = Sessioni.FirstOrDefault(r => r.Id == sessione) ?? SessioneSelezionata;
        SerieSelezionata = Serie.FirstOrDefault(r => r.Id == serieId) ?? SerieSelezionata;
    }

    [RelayCommand]
    private void AzzeraFiltri()
    {
        _caricamento = true;
        AtletaFiltro = FiltriAtleta.FirstOrDefault();
        EsercizioFiltro = FiltriEsercizio.FirstOrDefault();
        Da = A = null;
        _caricamento = false;
        CaricaSessioni();
    }

    [RelayCommand]
    private void SalvaNote()
    {
        if (SessioneSelezionata is not { } s) return;
        try
        {
            _servizi.Archivio.AggiornaNoteSessione(s.Id, NoteSessione);
            CaricaSessioni();
            Mostra("Note salvate.", errore: false);
        }
        catch (SqliteException e)
        {
            Mostra(e.Message, errore: true);
        }
    }

    /// <summary>Elimina solo la serie scelta nella tabella: il resto della sessione rimane.</summary>
    [RelayCommand]
    private void EliminaSerie()
    {
        if (SessioneSelezionata is not { } sessione || SerieSelezionata is not { } serie) return;
        var correzione = new Live.CorrezioneSerie(_servizi.Archivio);
        try
        {
            var anteprima = correzione.PreparaEliminazione(serie.Id);
            // il numero della riga e cosa contiene, per non sbagliare serie
            string testo = $"Eliminare solo la serie {serie.Ordine} di {sessione.Atleta} del {sessione.Data}?\n\n" +
                           string.Join("\n", anteprima.Cambiamenti.Select(t => "• " + t)) +
                           (anteprima.Avvisi.Count > 0 ? "\n\n" + string.Join("\n", anteprima.Avvisi.Select(t => "⚠ " + t)) : "") +
                           "\n\nLe altre serie della sessione restano. Prima viene fatto un backup dell'archivio." +
                           (serie.NumeroVideo > 0 ? " I file dei video collegati restano nella loro cartella." : "");
            if (MessageBox.Show(testo, "Elimina serie", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No)
                != MessageBoxResult.Yes) return;
            Backup.Crea(_servizi.Archivio, DateTime.Now);
            correzione.Applica(anteprima);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException
                                      or KeyNotFoundException or SqliteException or NotSupportedException)
        {
            Mostra($"Serie non eliminata: {e.Message}", errore: true);
            return;
        }
        Ricarica(0);
        Mostra($"Serie {serie.Ordine} eliminata: le altre serie della sessione sono rimaste.", errore: false);
    }

    [RelayCommand]
    private void EliminaSessione()
    {
        if (SessioneSelezionata is not { } s) return;
        var risposta = MessageBox.Show(
            $"Eliminare TUTTA la sessione di {s.Atleta} del {s.Data}?\n\n" +
            (s.Serie == 1 ? "Verrà cancellata la sua serie" : $"Verranno cancellate tutte le sue {s.Serie} serie") +
            " con ripetizioni e campioni. " + (s.Serie > 1 ? "Per togliere solo una serie usa invece «Elimina serie». " : "") +
            "Prima viene fatto un backup dell'archivio. I file dei video collegati restano nella loro cartella.",
            "Elimina sessione", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (risposta != MessageBoxResult.Yes) return;
        try
        {
            Backup.Crea(_servizi.Archivio, DateTime.Now);
            _servizi.Archivio.EliminaSessione(s.Id);
            SessioneSelezionata = null;
            CaricaSessioni();
            Mostra("Sessione eliminata.", errore: false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SqliteException)
        {
            Mostra($"Sessione non eliminata: {e.Message}", errore: true);
        }
    }

    /// <summary>Video della serie scelta.</summary>
    public ObservableCollection<VideoCollegato> Video { get; } = [];

    private void CaricaVideo()
    {
        Video.Clear();
        if (SerieSelezionata is not { } serie) return;
        try
        {
            foreach (var v in _servizi.Archivio.VideoDellaSerie(serie.Id)) Video.Add(v);
            serie.NumeroVideo = Video.Count;
        }
        catch (SqliteException e)
        {
            Mostra($"Video non leggibili: {e.Message}", errore: true);
        }
    }

    /// <summary>Copia i video scelti nella cartella dei video e li collega alla serie; intanto il programma resta usabile.</summary>
    [RelayCommand]
    private async Task AggiungiVideo()
    {
        if (SessioneSelezionata is not { } sessione || SerieSelezionata is not { } serie) return;
        if (VideoSuDisco.Scegli(serie.Dati) is { Count: > 0 } file) await CollegaVideo(sessione, serie, file);
    }

    internal async Task CollegaVideo(RigaSessione sessione, RigaSerie serie, IReadOnlyList<string> file)
    {
        int fatti = 0;
        try
        {
            foreach (string origine in file)
            {
                Mostra($"Copio il video {fatti + 1} di {file.Count} nella cartella dei video…", errore: false);
                await VideoSuDisco.CollegaAsync(_servizi.Archivio, sessione.Dati, serie.Dati, origine);
                fatti++;
            }
            Mostra(fatti == 1 ? $"Video collegato alla serie {serie.Ordine}." : $"{fatti} video collegati alla serie {serie.Ordine}.",
                errore: false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or SqliteException)
        {
            Mostra($"Video non collegato: {e.Message}", errore: true);
        }
        // durante la copia si può essere passati a un'altra serie
        if (SerieSelezionata?.Id == serie.Id) CaricaVideo();
        else if (Serie.FirstOrDefault(r => r.Id == serie.Id) is { } riga) riga.NumeroVideo += fatti;
    }

    /// <summary>L'utente vuole vedere il video della serie accanto ai grafici: ci pensa la sezione Analisi video.</summary>
    public event EventHandler<(long Sessione, long Serie)>? AnalisiVideoRichiesta;

    [RelayCommand]
    private void AnalizzaVideo()
    {
        if (SessioneSelezionata is { } sessione && SerieSelezionata is { } serie) AnalisiVideoRichiesta?.Invoke(this, (sessione.Id, serie.Id));
    }

    [RelayCommand]
    private void ApriVideo(VideoCollegato video)
    {
        try
        {
            string cartella = _servizi.Archivio.LeggiCartellaVideo();
            if (CartellaVideo.Trova(video.Percorso, cartella) is not { } percorso)
            {
                Mostra($"«{video.Nome}» non si trova più: è stato spostato, rinominato o cancellato. Rimettilo in {cartella} " +
                       "con lo stesso nome, oppure togli il collegamento con ✕.", errore: true);
                return;
            }
            Process.Start(new ProcessStartInfo(percorso) { UseShellExecute = true });
        }
        catch (Exception e) when (e is Win32Exception or SqliteException)
        {
            Mostra($"Video non aperto: {e.Message}", errore: true);
        }
    }

    [RelayCommand]
    private void TogliVideo(VideoCollegato video)
    {
        if (MessageBox.Show($"Togliere «{video.Nome}» dalla serie?\n\nIl file resta nella cartella dei video.", "Video della serie",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try
        {
            _servizi.Archivio.ScollegaVideo(video.Id);
            CaricaVideo();
            Mostra("Collegamento tolto: il file resta nella cartella dei video.", errore: false);
        }
        catch (SqliteException e)
        {
            Mostra(e.Message, errore: true);
        }
    }

    [RelayCommand]
    private void ApriCartellaVideo()
    {
        try
        {
            Esportazione.ApriCartella(_servizi.Archivio.LeggiCartellaVideo());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or Win32Exception or SqliteException)
        {
            Mostra($"Cartella dei video non disponibile: {e.Message}", errore: true);
        }
    }

    /// <summary>Servono i campioni: le serie importate da riepilogo non li hanno.</summary>
    [ObservableProperty] private bool _analisiPossibile;

    [RelayCommand]
    private void AnalizzaRipetizione()
    {
        if (SerieMostrata is not { } serie || SessioneSelezionata is not { } sessione || SerieSelezionata is not { } riga || !AnalisiPossibile) return;
        try
        {
            var esercizio = _servizi.Archivio.Esercizi().First(e => e.Id == serie.EsercizioId);
            var vm = new AnalisiRipetizioneViewModel(_servizi,
                $"{sessione.Titolo} · serie {riga.Ordine}: {riga.Esercizio}, {riga.Carico}", serie, esercizio, Ripetizioni.ToList(), IndiceSelezionato,
                _servizi.Archivio.UltimoProfilo(sessione.Dati.AtletaId, serie.EsercizioId)?.CaricoVelocita,
                NomeFile.Video(sessione.Dati, riga.Dati));
            new Views.AnalisiRipetizioneWindow(vm) { Owner = Application.Current.MainWindow }.ShowDialog();
            // al ritorno resta scelta l'ultima ripetizione guardata
            SelezionaRipetizione(vm.Indice);
        }
        catch (Exception e) when (e is SqliteException or InvalidOperationException)
        {
            Mostra($"Analisi non disponibile: {e.Message}", errore: true);
        }
    }

    [RelayCommand]
    private void Confronta()
    {
        if (SessioneSelezionata is not { } s) return;
        var vm = new AndamentoViewModel(_servizi, s.Dati, SerieSelezionata?.Dati.EsercizioId);
        var finestra = new Views.AndamentoWindow(vm) { Owner = Application.Current.MainWindow };
        finestra.ShowDialog();
    }

    [RelayCommand]
    private void Importa()
    {
        var dialogo = new OpenFileDialog
        {
            Title = "File del vecchio ErgoSpeed da importare",
            Filter = "File di ErgoSpeed (*.csv)|*.csv|Tutti i file (*.*)|*.*",
        };
        if (dialogo.ShowDialog() != true) return;
        ImportaViewModel vm;
        try
        {
            vm = new ImportaViewModel(_servizi, dialogo.FileName);
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
            return;
        }
        var finestra = new Views.ImportaWindow(vm) { Owner = Application.Current.MainWindow };
        if (finestra.ShowDialog() != true || vm.Esito is not { } esito) return;
        Attivata();
        SessioneSelezionata = Sessioni.FirstOrDefault(r => r.Id == esito.SessioneId);
        Mostra(vm.Messaggio, errore: false);
    }

    [RelayCommand]
    private void ReportPdf()
    {
        if (SessioneSelezionata is not { } s) return;
        Mostra(Esportazione.Salva("Report PDF della sessione", Esportazione.FiltroPdf, NomeFile.Sessione(s.Dati, ".pdf"),
            percorso => PdfSessione.Salva(LetturaReport.Sessione(_servizi.Archivio, s.Id),
                _servizi.Archivio.LeggiPreferenze().R2Minimo, percorso), apri: true));
    }

    [RelayCommand]
    private void ExcelSessione()
    {
        if (SessioneSelezionata is not { } s) return;
        Mostra(Esportazione.Salva("Excel della sessione", Esportazione.FiltroExcel, NomeFile.Sessione(s.Dati, ".xlsx"),
            percorso =>
            {
                DatiSessione[] dati = [LetturaReport.Sessione(_servizi.Archivio, s.Id)];
                EsportazioneExcel.Salva(dati, LetturaReport.Profili(_servizi.Archivio, dati), percorso);
            }, apri: false));
    }

    [RelayCommand]
    private void CsvRipetizioni()
    {
        if (SessioneSelezionata is not { } s) return;
        Mostra(Esportazione.Salva("CSV delle ripetizioni", Esportazione.FiltroCsv, NomeFile.Sessione(s.Dati, " ripetizioni.csv"),
            percorso =>
            {
                var dati = LetturaReport.Sessione(_servizi.Archivio, s.Id);
                EsportazioneCsv.Salva(percorso, w => EsportazioneCsv.Ripetizioni([dati], w));
            }, apri: false));
    }

    [RelayCommand]
    private void CsvCampioni()
    {
        if (SessioneSelezionata is not { } s) return;
        if (SerieSelezionata is not { } serie)
        {
            Mostra("Scegli prima una serie nella tabella.", errore: true);
            return;
        }
        if (serie.Dati.Origine == OrigineSerie.ImportataRiepilogo)
        {
            Mostra("Questa serie non ha i campioni grezzi: è stata importata da un riepilogo del vecchio programma.", errore: true);
            return;
        }
        Mostra(Esportazione.Salva("CSV dei campioni della serie", Esportazione.FiltroCsv,
            NomeFile.Sessione(s.Dati, $" serie {serie.Ordine} campioni.csv"),
            percorso =>
            {
                var salvata = _servizi.Archivio.LeggiSerie(serie.Id);
                EsportazioneCsv.Salva(percorso, w => EsportazioneCsv.Campioni(salvata, s.Dati.MassaCorporeaKg, w));
            }, apri: false));
    }

    [RelayCommand]
    private void ExcelPeriodo()
    {
        var filtro = new FiltroSessioni(AtletaFiltro?.Id, EsercizioFiltro?.Id, Da, A);
        int numero;
        try
        {
            numero = _servizi.Archivio.Sessioni(filtro).Count;
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
            return;
        }
        if (numero == 0)
        {
            Mostra("Nessuna sessione da esportare con i filtri attuali.", errore: true);
            return;
        }
        string? atleta = AtletaFiltro is { Id: not null } voce ? voce.Nome : null;
        // la lettura delle serie avviene dopo la scelta del file: annullando la finestra non si legge nulla
        Mostra(Esportazione.Salva($"Excel di {numero} sessioni", Esportazione.FiltroExcel,
            NomeFile.Periodo(atleta, Da, A, ".xlsx"),
            percorso =>
            {
                var dati = LetturaReport.Sessioni(_servizi.Archivio, filtro);
                EsportazioneExcel.Salva(dati, LetturaReport.Profili(_servizi.Archivio, dati), percorso);
            }, apri: false));
    }

    private void Mostra((string Testo, bool Errore)? esito)
    {
        if (esito is { } e) Mostra(e.Testo, e.Errore);
    }

    private void CaricaSessioni()
    {
        if (_caricamento) return;
        try
        {
            var filtro = new FiltroSessioni(AtletaFiltro?.Id, EsercizioFiltro?.Id, Da, A);
            var elenco = _servizi.Archivio.Sessioni(filtro, Limite + 1);
            long? selezionata = SessioneSelezionata?.Id;
            Sessioni.Clear();
            foreach (var s in elenco.Take(Limite)) Sessioni.Add(new RigaSessione(s));
            RiepilogoElenco = elenco.Count > Limite
                ? $"Mostrate le ultime {Limite} sessioni: restringi i filtri per vedere le altre."
                : Sessioni.Count == 1 ? "1 sessione" : $"{Sessioni.Count} sessioni";
            // senza una scelta si apre la più recente: la pagina non resta vuota
            SessioneSelezionata = Sessioni.FirstOrDefault(r => r.Id == selezionata) ?? Sessioni.FirstOrDefault();
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
        }
    }

    private void MostraSerie(SerieSalvata? serie)
    {
        SerieMostrata = serie;
        AnalisiPossibile = serie is { Campioni.Count: > 1, Ripetizioni.Count: > 0 };
        SerieCaricata?.Invoke(this, serie);
    }

    private void Mostra(string testo, bool errore)
    {
        Messaggio = testo;
        ColoreMessaggio = errore ? Colori.Rosso : Colori.TestoSecondario;
    }
}
