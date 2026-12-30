using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using ErgoSpeed.Reports;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.App.ViewModels;

/// <summary>
/// Dati del grafico a barre. Colori: uno per ripetizione (null = esclusa); conta solo con la velocità, le altre misure
/// hanno il colore della fase. Linea: soglia di perdita oppure profondità di riferimento.
/// </summary>
public sealed record DatiBarre(MisuraBarre Misura, IReadOnlyList<double> Valori, IReadOnlyList<ColoreZona?> Colori, double? Linea);

public enum TipoMisura { Velocita, Concentrica, Eccentrica }

/// <summary>Una misura che si può scegliere per il grafico a barre.</summary>
public sealed partial class MisuraBarre(string id, string nome, string unita, string formato, TipoMisura tipo,
    Func<Ripetizione, double>? valore = null) : ObservableObject
{
    public MisuraBarre(MisuraAllenamento m)
        : this(m.Id, m.Intestazione, m.Unita, m.Formato, m.Eccentrica ? TipoMisura.Eccentrica : TipoMisura.Concentrica, m.Valore) { }

    public string Id => id;
    public string Unita => unita;
    public string Formato => formato;
    public TipoMisura Tipo => tipo;
    /// <summary>null per la velocità principale: dipende dalla metrica della serie.</summary>
    public Func<Ripetizione, double>? Valore => valore;
    /// <summary>Per la velocità è lo stesso nome del display e cambia con la metrica scelta in Impostazioni.</summary>
    [ObservableProperty] private string _nome = nome;
}

/// <summary>Un valore dell'ultima ripetizione nel display, accanto alla velocità principale.</summary>
public sealed partial class ValoreDisplay(MisuraAllenamento misura) : ObservableObject
{
    public string Nome => misura.NomeDisplay ?? misura.Intestazione;
    [ObservableProperty] private string _testo = "–";

    public void Mostra(Ripetizione? r) => Testo = r is null ? "–" : Formato.Num(misura.Valore(r), misura.Formato);
}

/// <summary>Una ripetizione nella tabella: i testi delle metriche dell'elenco unico per Id.</summary>
public sealed class RigaRipetizione(RipetizioneDalVivo r, ContestoMetrica c, bool provvisoria = false)
{
    public int Numero => r.Numero;
    public Ripetizione Misure => r.Misure;
    public IReadOnlyDictionary<string, string> Testi { get; } = CatalogoMetriche.DiRipetizione.ToDictionary(m => m.Id,
        m => m.Id == "perdita" ? provvisoria ? "provvisoria" : TestoPerdita(r, m, c)
            : Formato.Num(m.Valore!(c), m.Formato) + (r.FuoriProfondita && m.Id == IdProfondita(r.Misure) ? $" ({Scostamento(r)})" : ""));
    public Brush Colore => r.Esclusa || provvisoria ? Colori.TestoSecondario : Colori.Zona(r.Perdita?.Colore);

    /// <summary>Colonna con la profondità confrontata con il riferimento: la salita negli esercizi che cominciano da lì.</summary>
    private static string IdProfondita(Ripetizione r) => double.IsFinite(r.EccentricoDaInizialeMm) ? "da_iniziale_ecc" : "ampiezza";

    public static string Scostamento(RipetizioneDalVivo r) =>
        (r.ScostamentoMm > 0 ? "+" : "") + Formato.Num(r.ScostamentoMm ?? 0, "0");

    private static string TestoPerdita(RipetizioneDalVivo r, DefinizioneMetrica m, ContestoMetrica c) =>
        r.Esclusa ? "esclusa" : r.Perdita is null ? "" : Formato.Num(m.Valore!(c), m.Formato) + "%";
}

public sealed partial class LiveViewModel : ObservableObject, ISezioneAttivabile
{
    public const double SecondiTraccia = 6;
    private const string ChiaveBarre = "Allenamento.MisuraBarre";

    private readonly Servizi _servizi;
    private readonly DispatcherTimer _timer;
    private SessioneAllenamento? _sessione;
    private SerieDalVivo? _serie;
    private bool _segnaleAcustico;
    private int _tick;
    private volatile ErroreSalvataggio? _ultimoErrore;
    private double? _massaLetta;
    private Esercizio? _esercizioSerie;
    private HashSet<long>? _atletiPrimaDelNuovo;
    private RiferimentoProfondita? _riferimentoMostrato;
    private IReadOnlyList<RipetizioneDalVivo> _ripetizioni = [];

    [ObservableProperty] private Atleta? _atletaSelezionato;
    [ObservableProperty] private Esercizio? _esercizioSelezionato;
    [ObservableProperty] private string _massaCorporeaTesto = "";
    [ObservableProperty] private string _caricoTesto = "";
    [ObservableProperty] private bool _sessioneProfilo;
    [ObservableProperty] private string _zonaMinTesto = "";
    [ObservableProperty] private string _zonaMaxTesto = "";
    [ObservableProperty] private string _obiettivoTesto = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TestoAvviaFerma), nameof(ConfigurazioneModificabile))]
    private bool _serieInCorso;

    [ObservableProperty] private string _valoreGrande = "–";
    [ObservableProperty] private Brush _coloreGrande;
    [ObservableProperty] private string _dettaglioRipetizione = "";
    [ObservableProperty] private string _titoloGrande = "";
    [ObservableProperty] private string _profonditaTesto = "–";
    [ObservableProperty] private string _profonditaDettaglio = "";
    [ObservableProperty] private Brush _sfondoProfondita;
    [ObservableProperty] private Brush _coloreProfondita;
    [ObservableProperty] private MisuraBarre _misuraScelta;
    [ObservableProperty] private string _perditaTesto = "";
    [ObservableProperty] private string _intestazione = "Scegli atleta, esercizio e carico, poi premi AVVIA SERIE o la barra spaziatrice.";
    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio;

    public LiveViewModel(Servizi servizi)
    {
        _servizi = servizi;
        _coloreGrande = Colori.Accento;
        _coloreMessaggio = Colori.TestoSecondario;
        _sfondoProfondita = Colori.Pannello;
        _coloreProfondita = Colori.Testo;
        _misuraScelta = MisureBarre[0];
        try
        {
            ImpostaMetrica(servizi.Archivio.LeggiPreferenze().Metrica);
            string? barre = servizi.Archivio.LeggiImpostazione(ChiaveBarre);
            _misuraScelta = MisureBarre.FirstOrDefault(m => m.Id == barre) ?? _misuraScelta;
        }
        catch (SqliteException)
        {
            // restano le scelte di partenza
        }
        Colonne = new SceltaColonne(ColonneAllenamento.Chiave, servizi.Archivio.LeggiImpostazione, SalvaScelta);
        foreach (var e in servizi.Archivio.Esercizi()) Esercizi.Add(e);
        foreach (var a in servizi.Archivio.Atleti()) Atleti.Add(a);
        _esercizioSelezionato = Esercizi.MinBy(e => e.Id); // il primo della libreria (Squat), non quello che viene prima in ordine alfabetico
        AggiornaValori();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        _timer.Tick += AlTick;
        if (servizi.Avviso is { } avviso) MostraMessaggio(avviso, errore: true);
    }

    public ObservableCollection<Atleta> Atleti { get; } = [];
    public ObservableCollection<Esercizio> Esercizi { get; } = [];
    public ObservableCollection<RigaRipetizione> Righe { get; } = [];

    /// <summary>Metrica principale della serie mostrata: decide quale velocità della salita si vede.</summary>
    public MetricaPrincipale MetricaSerie => _serie?.Impostazioni.Metrica ?? MetricaPrincipale.Mpv;

    /// <summary>Colonne della tabella delle ripetizioni e loro ordine; la scelta viene ricordata.</summary>
    public SceltaColonne Colonne { get; }

    /// <summary>Misure del grafico a barre; la prima è la velocità principale della serie.</summary>
    public ObservableCollection<MisuraBarre> MisureBarre { get; } =
    [
        new("velocita", TitoloMetrica(MetricaPrincipale.Mpv), "m/s", "0.00", TipoMisura.Velocita),
        .. MisureAllenamento.DelGrafico(MetricaPrincipale.Mpv).Select(m => new MisuraBarre(m)),
    ];

    /// <summary>Valori dell'ultima ripetizione mostrati accanto alla velocità principale.</summary>
    [ObservableProperty] private IReadOnlyList<ValoreDisplay> _valoriDisplay = Valori(iniziaConEccentrica: true);
    private bool _valoriInDiscesa = true;

    private static IReadOnlyList<ValoreDisplay> Valori(bool iniziaConEccentrica) =>
        MisureAllenamento.Display(iniziaConEccentrica).Select(m => new ValoreDisplay(m)).ToList();

    /// <summary>Esercizio della serie mostrata oppure, prima della prima ripetizione, quello scelto.</summary>
    private bool IniziaInDiscesa => (_ripetizioni.Count > 0 ? _esercizioSerie : EsercizioSelezionato)?.IniziaConEccentrica ?? true;

    private void AggiornaValori()
    {
        if (_valoriInDiscesa != IniziaInDiscesa)
        {
            _valoriInDiscesa = IniziaInDiscesa;
            ValoriDisplay = Valori(_valoriInDiscesa);
        }
        var ultima = _ripetizioni.LastOrDefault(r => !r.Esclusa)?.Misure;
        foreach (var v in ValoriDisplay) v.Mostra(ultima);
    }

    /// <summary>Titolo del display e voci del grafico secondo la velocità principale: la MPV è una voce a parte solo se non è quella.</summary>
    private void ImpostaMetrica(MetricaPrincipale metrica)
    {
        TitoloGrande = MisureBarre[0].Nome = TitoloMetrica(metrica);
        var voci = MisureAllenamento.DelGrafico(metrica);
        // prima si cambia la scelta: togliere dalla tendina la voce selezionata la lascerebbe vuota
        if (MisuraScelta.Id != MisureBarre[0].Id && voci.All(m => m.Id != MisuraScelta.Id)) MisuraScelta = MisureBarre[0];
        foreach (var tolta in MisureBarre.Skip(1).Where(m => voci.All(v => v.Id != m.Id)).ToList()) MisureBarre.Remove(tolta);
        for (int i = 0; i < voci.Count; i++)
            if (MisureBarre.All(m => m.Id != voci[i].Id)) MisureBarre.Insert(i + 1, new MisuraBarre(voci[i]));
    }

    partial void OnMisuraSceltaChanged(MisuraBarre value)
    {
        SalvaScelta(ChiaveBarre, value.Id);
        AggiornaBarre();
    }

    private void SalvaScelta(string chiave, string valore)
    {
        try
        {
            _servizi.Archivio.ScriviImpostazione(chiave, valore);
        }
        catch (SqliteException e)
        {
            MostraMessaggio($"Scelta non salvata: {e.Message}", errore: true);
        }
    }

    public string TestoAvviaFerma => SerieInCorso ? "FERMA SERIE" : "AVVIA SERIE";
    public bool ConfigurazioneModificabile => !SerieInCorso;

    /// <summary>Salite iniziali che non contano, da segnare nella traccia.</summary>
    public IReadOnlyList<(double InizioS, double FineS)> SaliteIniziali => _serie?.SaliteIniziali ?? [];

    /// <summary>Atterraggi ammortizzati dopo un salto, che non contano, da segnare nella traccia.</summary>
    public IReadOnlyList<(double InizioS, double FineS)> Atterraggi => _serie?.Atterraggi ?? [];

    /// <summary>Ripetizioni più corte dello spostamento minimo dell'esercizio, che non contano, da segnare nella traccia.</summary>
    public IReadOnlyList<(double InizioS, double FineS)> SottoMinimo => _serie?.SottoMinimo ?? [];

    /// <summary>Zero della posizione nella traccia: lo stesso del display.</summary>
    public double OffsetPosizioneMm => _serie?.ZeroMm ?? 0;

    /// <summary>I grafici si disegnano nella vista: ScottPlot non si collega con i binding.</summary>
    public event EventHandler<DatiBarre>? BarreAggiornate;
    public event EventHandler<IReadOnlyList<PuntoTraccia>>? TracciaAggiornata;

    /// <summary>Ultimi dati dei grafici: la schermata li ridisegna quando viene ricreata (cambio di sezione).</summary>
    public DatiBarre? UltimeBarre { get; private set; }

    public IReadOnlyList<PuntoTraccia>? UltimaTraccia { get; private set; }

    /// <summary>true in pausa durante la serie: la traccia è ferma e mostra tutta la serie.</summary>
    public bool TracciaFerma { get; private set; }

    /// <summary>Ripetizione scelta nella tabella o con un clic sui grafici: i grafici la evidenziano.</summary>
    [ObservableProperty] private RigaRipetizione? _ripetizioneSelezionata;

    public event EventHandler? SelezioneCambiata;

    partial void OnRipetizioneSelezionataChanged(RigaRipetizione? value) => SelezioneCambiata?.Invoke(this, EventArgs.Empty);

    public int IndiceSelezionato => RipetizioneSelezionata is { } r ? Righe.IndexOf(r) : -1;

    /// <summary>Tutta la traccia della serie (per evidenziare una ripetizione a serie finita).</summary>
    public IReadOnlyList<PuntoTraccia> TracciaSerie() => _serie?.TracciaIntera() ?? [];

    public void SelezionaRipetizione(int indice)
    {
        if (indice >= 0 && indice < Righe.Count) RipetizioneSelezionata = Righe[indice];
    }

    public void SelezionaAlTempo(double tempoS)
    {
        if (IntervalloRipetizione.AlTempo(Righe.Select(r => r.Misure).ToList(), tempoS) is { } i) SelezionaRipetizione(i);
    }

    /// <summary>Serie in corso o salvataggi di serie interrotte non ancora conclusi: alla chiusura si aspetta.</summary>
    public bool DaConcludere => SerieInCorso || _sessione?.AttendiSalvataggiAsync().IsCompleted == false;

    /// <summary>Alla chiusura: ferma e salva la serie; se il salvataggio non riesce lo dice prima di uscire.</summary>
    public async Task FermaSeInCorsoAsync()
    {
        _ultimoErrore = null;
        if (SerieInCorso) await FermaAsync();
        if (_sessione is not null) await _sessione.AttendiSalvataggiAsync();
        if (_ultimoErrore is { } e)
        {
            MessageBox.Show(e.PercorsoEmergenza is { } percorso
                    ? $"La serie in corso non è stata salvata nel database ({e.Messaggio}).\n\nI campioni sono in:\n{percorso}"
                    : $"La serie in corso non è stata salvata ({e.Messaggio}): i dati sono andati persi.",
                "ErgoSpeed Next", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>All'apertura della sezione: atleti ed esercizi possono essere cambiati nelle altre schermate.</summary>
    public void Attivata()
    {
        if (SerieInCorso) return;
        try
        {
            long? atleta = AtletaSelezionato?.Id, esercizio = EsercizioSelezionato?.Id;
            string massa = MassaCorporeaTesto, obiettivo = ObiettivoTesto;
            double? letta = _massaLetta;
            Atleti.Clear();
            foreach (var a in _servizi.Archivio.Atleti()) Atleti.Add(a);
            Esercizi.Clear();
            foreach (var e in _servizi.Archivio.Esercizi()) Esercizi.Add(e);
            // tornando dalla sezione Atleti dopo "Nuovo atleta", quello appena creato è già scelto
            AtletaSelezionato = (_atletiPrimaDelNuovo is { } prima ? Atleti.LastOrDefault(a => !prima.Contains(a.Id)) : null)
                ?? Atleti.FirstOrDefault(a => a.Id == atleta);
            _atletiPrimaDelNuovo = null;
            EsercizioSelezionato = Esercizi.FirstOrDefault(e => e.Id == esercizio) ?? Esercizi.MinBy(e => e.Id);
            // il testo scritto resta, a meno che nel frattempo sia stata registrata una massa nuova (scheda Atleti)
            if (AtletaSelezionato?.Id == atleta && atleta is not null && _massaLetta == letta) MassaCorporeaTesto = massa;
            if (AtletaSelezionato?.Id == atleta && atleta is not null && EsercizioSelezionato?.Id == esercizio) ObiettivoTesto = obiettivo;
            if (Righe.Count == 0) ImpostaMetrica(_servizi.Archivio.LeggiPreferenze().Metrica);
            // atleta modificato o eliminato: la prossima serie apre una sessione nuova con i dati aggiornati
            if (_sessione is not null && _sessione.Atleta != AtletaSelezionato) _sessione = null;
        }
        catch (SqliteException e)
        {
            MostraMessaggio($"Archivio non disponibile: {e.Message}", errore: true);
        }
    }

    partial void OnEsercizioSelezionatoChanged(Esercizio? value)
    {
        CaricaObiettivo();
        AggiornaValori();
    }

    /// <summary>L'obiettivo di profondità è salvato per atleta ed esercizio.</summary>
    private void CaricaObiettivo()
    {
        ObiettivoTesto = "";
        if (AtletaSelezionato is not { } a || EsercizioSelezionato is not { } e) return;
        try
        {
            if (_servizi.Archivio.ObiettivoProfondita(a.Id, e.Id) is { } mm)
                ObiettivoTesto = mm.ToString("0.#", CultureInfo.CurrentCulture);
        }
        catch (SqliteException ex)
        {
            MostraMessaggio($"Archivio non disponibile: {ex.Message}", errore: true);
        }
    }

    partial void OnAtletaSelezionatoChanged(Atleta? value)
    {
        CaricaObiettivo();
        if (value is null) return;
        try
        {
            _massaLetta = _servizi.Archivio.UltimaMassaCorporea(value.Id);
            MassaCorporeaTesto = _massaLetta is { } m ? m.ToString("0.#", CultureInfo.CurrentCulture) : "";
        }
        catch (SqliteException e)
        {
            MostraMessaggio($"Archivio non disponibile: {e.Message}", errore: true);
        }
    }

    /// <summary>Gli atleti si creano nella sezione Atleti: la apre MainViewModel.</summary>
    public event EventHandler? NuovoAtletaRichiesto;

    [RelayCommand]
    private void NuovoAtleta()
    {
        _atletiPrimaDelNuovo = Atleti.Select(a => a.Id).ToHashSet();
        NuovoAtletaRichiesto?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task AvviaFermaAsync()
    {
        if (SerieInCorso) await FermaAsync();
        else await AvviaAsync();
    }

    [RelayCommand]
    private void AnnullaUltima()
    {
        if (_serie is not { InCorso: true } serie)
        {
            MostraMessaggio("Si può annullare una ripetizione solo durante la serie.", errore: false);
            return;
        }
        MostraMessaggio(serie.AnnullaUltima() ? "Ultima ripetizione esclusa dai calcoli." : "Nessuna ripetizione da annullare.",
            errore: false);
    }

    [RelayCommand]
    private void AzzeraPosizione()
    {
        if (_serie is not { InCorso: true } serie)
        {
            MostraMessaggio("Lo zero è dove comincia la prima ripetizione. Per sceglierlo tu, premi questo pulsante durante la serie.", errore: false);
            return;
        }
        serie.AzzeraPosizione();
        MostraPosizione(serie.Posizione);
        // in pausa la traccia è ferma e non si ridisegna da sola
        SelezioneCambiata?.Invoke(this, EventArgs.Empty);
        MostraMessaggio("Posizione azzerata: questo punto ora vale 0 mm.", errore: false);
    }

    private async Task AvviaAsync()
    {
        if (AtletaSelezionato is not { } atleta)
        {
            MostraMessaggio("Scegli un atleta, oppure creane uno nuovo.", errore: true);
            return;
        }
        if (EsercizioSelezionato is not { } esercizio)
        {
            MostraMessaggio("Scegli un esercizio.", errore: true);
            return;
        }
        if (!Numeri.ProvaLeggi(MassaCorporeaTesto, out double massa))
        {
            MostraMessaggio("Inserisci la massa corporea in kg, ad esempio 78,5.", errore: true);
            return;
        }
        if (!Numeri.ProvaLeggi(CaricoTesto, out double carico))
        {
            MostraMessaggio("Inserisci il carico in kg (0 se a corpo libero).", errore: true);
            return;
        }
        (double MinPercento, double MaxPercento)? zona = null;
        if (!string.IsNullOrWhiteSpace(ZonaMinTesto) || !string.IsNullOrWhiteSpace(ZonaMaxTesto))
        {
            if (!Numeri.ProvaLeggi(ZonaMinTesto, out double zonaMin) || !Numeri.ProvaLeggi(ZonaMaxTesto, out double zonaMax))
            {
                MostraMessaggio("Zona obiettivo: scrivi due percentuali dell'1RM, ad esempio 70 e 80, oppure lasciale vuote.",
                    errore: true);
                return;
            }
            zona = (zonaMin, zonaMax);
        }
        double? obiettivo = null;
        if (!string.IsNullOrWhiteSpace(ObiettivoTesto))
        {
            if (!Numeri.ProvaLeggi(ObiettivoTesto, out double mm))
            {
                MostraMessaggio("Obiettivo di profondità: scrivi i millimetri, ad esempio 600, oppure lascialo vuoto.", errore: true);
                return;
            }
            obiettivo = mm;
        }
        var tipo = SessioneProfilo ? TipoSessione.Profilo : TipoSessione.Allenamento;
        try
        {
            // atleta ed esercizio possono essere stati modificati o eliminati in un'altra schermata durante la serie precedente
            var atletaAttuale = _servizi.Archivio.Atleti().FirstOrDefault(a => a.Id == atleta.Id);
            var esercizioAttuale = _servizi.Archivio.Esercizi().FirstOrDefault(e => e.Id == esercizio.Id);
            if (atletaAttuale is null || esercizioAttuale is null)
            {
                Attivata();
                MostraMessaggio("L'atleta o l'esercizio scelto non è più nell'archivio: scegline un altro.", errore: true);
                return;
            }
            atleta = atletaAttuale;
            esercizio = esercizioAttuale;
        }
        catch (SqliteException e)
        {
            MostraMessaggio($"Archivio non disponibile: {e.Message}", errore: true);
            return;
        }

        try
        {
            _servizi.Archivio.ImpostaObiettivoProfondita(atleta.Id, esercizio.Id, obiettivo);
            if (_sessione is null || _sessione.Atleta != atleta || _sessione.MassaCorporeaKg != massa
                || _sessione.Tipo != tipo || _sessione.ZonaObiettivoPercento != zona)
            {
                var sessione = new SessioneAllenamento(_servizi.Archivio, _servizi.Sensore, atleta, massa, log: _servizi.Log,
                    tipo: tipo, zonaObiettivo: zona);
                sessione.SerieSalvata += (_, r) => SulThreadGrafico(() => AlSalvataggio(sessione, r));
                sessione.ErroreSalvataggio += (_, err) =>
                {
                    _ultimoErrore = err;
                    SulThreadGrafico(() => AlErroreSalvataggio(sessione, err));
                };
                _sessione = sessione;
            }

            var preferenze = _servizi.Archivio.LeggiPreferenze();
            _segnaleAcustico = preferenze.SegnaleAcustico;
            var serie = await _sessione.AvviaSerieAsync(esercizio, carico, preferenze, obiettivo);
            _serie = serie;
            _esercizioSerie = esercizio;
            _riferimentoMostrato = serie.Riferimento;
            TracciaFerma = false;
            MostraPosizione(serie.Posizione);
            serie.RipetizioniAggiornate += (_, r) => SulThreadGrafico(() =>
            {
                if (ReferenceEquals(_serie, serie)) MostraRipetizioni(r);
            });
            serie.NuovaRipetizione += (_, r) => AlNuovaRipetizione(r);

            MostraRipetizioni([]);
            string zonaTesto = zona is { } zp && serie.Impostazioni.ZonaObiettivo is { } zv
                ? $" · zona {Formato.Num(zp.MinPercento, "0")}–{Formato.Num(zp.MaxPercento, "0")}% 1RM = " +
                  $"{Formato.Num(zv.MinMs, "0.00")}–{Formato.Num(zv.MaxMs, "0.00")} m/s"
                : "";
            Intestazione = $"{atleta.NomeCompleto} · {esercizio.Nome} · {carico.ToString("0.#", CultureInfo.CurrentCulture)} kg · " +
                           $"serie {_sessione.SerieSalvate + 1}{zonaTesto}" +
                           (tipo == TipoSessione.Profilo ? " · sessione di profilo" : "");
            SerieInCorso = true;
            MostraMessaggio(zona is not null && serie.Impostazioni.ZonaObiettivo is null
                    ? "Zona obiettivo non applicata: serve un profilo carico-velocità valido per questo esercizio (schermata Profili)."
                    : "Serie in corso: premi FERMA SERIE o la barra spaziatrice alla fine. " + TestoRiferimento(serie), errore: false);
            _tick = 0;
            _timer.Start();
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or SqliteException)
        {
            MostraMessaggio(e.Message, errore: true);
        }
    }

    partial void OnSerieInCorsoChanged(bool value)
    {
        if (value || _serie is null) return;
        MostraPosizione(_serie.Posizione);
        TracciaFerma = false;
        UltimaTraccia = TracciaSerie();
        TracciaAggiornata?.Invoke(this, UltimaTraccia);
    }

    private async Task FermaAsync()
    {
        if (_sessione is null) return;
        _timer.Stop();
        try
        {
            await _sessione.FermaSerieAsync();
        }
        catch (Exception e) when (e is InvalidOperationException or SqliteException)
        {
            MostraMessaggio(e.Message, errore: true);
        }
        finally
        {
            // qualunque cosa succeda la schermata torna pronta per la serie successiva
            SerieInCorso = false;
        }
    }

    private void AlTick(object? sender, EventArgs e)
    {
        if (_serie is not { InCorso: true } serie) return;
        serie.Aggiorna();
        MostraPosizione(serie.Posizione);
        if (++_tick % 2 == 0)
        {
            // già ferma: non si ridisegna, così si può ingrandire con il mouse
            if (TracciaFerma && serie.InPausa) return;
            var traccia = serie.TracciaConPausa(SecondiTraccia);
            TracciaFerma = traccia.Ferma;
            UltimaTraccia = traccia.Punti;
            TracciaAggiornata?.Invoke(this, UltimaTraccia);
        }
    }

    /// <summary>
    /// Numero grande: posizione adesso, 0 alla partenza e negativa sotto. Sotto resta il punto più lontano della
    /// ripetizione, perché risalendo il numero grande torna subito verso 0.
    /// </summary>
    private void MostraPosizione(StatoPosizione stato)
    {
        ProfonditaTesto = Formato.Num(stato.Mm ?? double.NaN, "0");
        var riferimento = _serie?.Riferimento;
        StatoProfondita? raggiunta = riferimento is not null && stato.EstremoMm is { } punto
            ? riferimento.Stato(Math.Abs(punto), _serie!.Impostazioni.TolleranzaProfonditaMm) : null;
        // scendendo si è sempre sopra il riferimento: il rosso si decide solo quando si comincia a risalire
        SfondoProfondita = raggiunta switch
        {
            StatoProfondita.Raggiunta => Colori.Verde,
            StatoProfondita.Oltre => Colori.Giallo,
            StatoProfondita.NonRaggiunta when !stato.InCorso => Colori.Rosso,
            _ => Colori.Pannello,
        };
        ColoreProfondita = SfondoProfondita != Colori.Pannello ? Colori.TestoSuColore : Colori.Testo;
        var parti = new List<string>();
        if (stato.EstremoMm is { } estremo)
            parti.Add($"punto più {(estremo < 0 ? "basso" : "alto")} {Formato.Num(estremo, "0")}");
        if (riferimento is not null)
        {
            string nome = (riferimento.Origine == OrigineRiferimento.Obiettivo ? "obiettivo " : "riferimento ") +
                          Formato.Num(InseguitoreMovimento.VersoPartenza(_serie!.Impostazioni.Parametri) * riferimento.Mm, "0");
            double scarto = Math.Abs(stato.EstremoMm ?? 0) - riferimento.Mm;
            parti.Add(raggiunta switch
            {
                null => nome,
                StatoProfondita.Raggiunta => nome + " raggiunto",
                StatoProfondita.Oltre => $"{nome} superato di {Formato.Num(scarto, "0")}",
                _ => $"mancano {Formato.Num(-scarto, "0")}, {nome}",
            });
        }
        ProfonditaDettaglio = string.Join(" · ", parti);
    }

    private static string TestoRiferimento(SerieDalVivo serie)
    {
        if (serie.Riferimento is not { } r) return "La profondità di riferimento sarà quella della prima ripetizione.";
        string origine = r.Origine switch
        {
            OrigineRiferimento.Obiettivo => "obiettivo scritto",
            OrigineRiferimento.Seduta => "prima ripetizione della seduta",
            _ => "prima ripetizione",
        };
        return $"Profondità di riferimento: {Formato.Num(r.Mm, "0")} ± {Formato.Num(serie.Impostazioni.TolleranzaProfonditaMm, "0")} mm ({origine}).";
    }

    private static string TitoloMetrica(MetricaPrincipale m) =>
        m == MetricaPrincipale.Mpv ? "Velocità media di spinta, MPV (m/s)" : "Velocità media concentrica (m/s)";

    private void AlNuovaRipetizione(RipetizioneDalVivo r)
    {
        if (_segnaleAcustico && r.Perdita?.Colore == ColoreZona.Rosso) Task.Run(() => Console.Beep(880, 300));
    }

    private void AlSalvataggio(SessioneAllenamento sessione, SerieRegistrata r)
    {
        if (!ReferenceEquals(sessione, _sessione)) return;
        int valide = r.Esito.Ripetizioni.Count(x => !x.Esclusa);
        if (r.Stato == StatoSerie.Interrotta)
        {
            _timer.Stop();
            SerieInCorso = false;
            MostraMessaggio($"Sensore scollegato: serie {r.Numero} interrotta e salvata con {valide} ripetizioni. " +
                            "Ricollega il sensore per continuare.", errore: true);
        }
        else
        {
            var fuori = r.Esito.Ripetizioni.Where(x => x.FuoriProfondita).Select(x => $"{x.Numero} ({RigaRipetizione.Scostamento(x)})").ToList();
            MostraMessaggio($"Serie {r.Numero} salvata: {valide} ripetizioni." + (fuori.Count == 0 ? ""
                : $" Fuori dalla profondità di riferimento, in mm: {string.Join(", ", fuori)}."), errore: false);
        }
    }

    private void AlErroreSalvataggio(SessioneAllenamento sessione, ErroreSalvataggio e)
    {
        if (!ReferenceEquals(sessione, _sessione)) return;
        _timer.Stop();
        SerieInCorso = false;
        MostraMessaggio(e.PercorsoEmergenza is { } percorso
            ? $"Salvataggio nel database non riuscito ({e.Messaggio}). I campioni della serie sono in {percorso}."
            : $"Salvataggio non riuscito ({e.Messaggio}): i dati di questa serie sono andati persi.", errore: true);
    }

    private void MostraRipetizioni(IReadOnlyList<RipetizioneDalVivo> ripetizioni)
    {
        var metrica = MetricaSerie;
        _ripetizioni = ripetizioni;
        ImpostaMetrica(metrica);
        var contesti = ContestiMetriche.DelleRipetizioni(
            ripetizioni.Select(r => new RipetizioneArchiviata(r.Misure, r.Esclusa, r.Perdita?.Perdita)).ToList(), metrica,
            _sessione?.MassaCorporeaKg ?? double.NaN, _sessione?.ProfiloSerieCorrente?.CaricoVelocita,
            _esercizioSerie?.MvtMs ?? double.NaN);
        bool provvisoria = _serie?.PrimaProvvisoria == true;
        Righe.Clear();
        for (int i = 0; i < ripetizioni.Count; i++) Righe.Add(new RigaRipetizione(ripetizioni[i], contesti[i], provvisoria));

        // il riferimento nasce dalla prima ripetizione, e cambia se la si esclude
        if (_serie is { InCorso: true } inCorso && inCorso.Riferimento != _riferimentoMostrato)
        {
            _riferimentoMostrato = inCorso.Riferimento;
            MostraMessaggio(TestoRiferimento(inCorso), errore: false);
        }

        var ultima = ripetizioni.LastOrDefault(r => !r.Esclusa);
        AggiornaValori();
        if (ultima is null)
        {
            ValoreGrande = "–";
            ColoreGrande = Colori.Accento;
            DettaglioRipetizione = _serie is { SottoMinimo.Count: > 0 } corta
                ? $"Non contata: salita sotto il minimo di {corta.Impostazioni.Parametri.AmpiezzaMinimaMm:0} mm"
                : _serie is { SaliteIniziali.Count: > 0 } && ripetizioni.Count == 0 ? "Salita iniziale: non conta" : "";
            PerditaTesto = "";
        }
        else
        {
            ValoreGrande = ultima.Misure.Valore(metrica).ToString("0.00", CultureInfo.CurrentCulture);
            ColoreGrande = Colori.Zona(ultima.Perdita?.Colore);
            DettaglioRipetizione = $"Ripetizione {ultima.Numero}" + (provvisoria ? " (provvisoria)" : "") +
                (ultima.FuoriProfondita ? $" · profondità {RigaRipetizione.Scostamento(ultima)} mm" : "");
            string riferimento = ultima.Perdita?.Tipo == TipoRiferimento.Profilo
                ? $"rif. profilo {_sessione?.ProfiloSerieCorrente?.Data.ToString("dd/MM/yyyy", CultureInfo.CurrentCulture)}"
                : "rif. serie";
            PerditaTesto = ultima.Perdita is { } p
                ? $"Perdita {Math.Max(0, p.Perdita).ToString("P0", CultureInfo.CurrentCulture)} · {riferimento}" : "";
        }
        AggiornaBarre();
    }

    private void AggiornaBarre()
    {
        var misura = MisuraScelta;
        double Valore(Ripetizione r) => misura.Valore?.Invoke(r) ?? r.Valore(MetricaSerie);
        double? linea = misura.Id switch
        {
            "velocita" => _ripetizioni.LastOrDefault(r => !r.Esclusa)?.Perdita is { } q && _serie is not null
                ? q.RiferimentoMs * (1 - _serie.Impostazioni.Perdita.Soglia) : null,
            // si misura dalla posizione iniziale; negli esercizi che iniziano in salita è la strada della salita
            "da_iniziale_ecc" when IniziaInDiscesa => _serie?.Riferimento?.Mm,
            "ampiezza" or "ampiezza_ecc" when !IniziaInDiscesa => _serie?.Riferimento?.Mm,
            _ => null,
        };
        UltimeBarre = new DatiBarre(misura, _ripetizioni.Select(r => Valore(r.Misure)).ToList(),
            _ripetizioni.Select(r => r.Esclusa || _serie?.PrimaProvvisoria == true ? (ColoreZona?)null : r.Perdita?.Colore ?? ColoreZona.Verde).ToList(), linea);
        BarreAggiornate?.Invoke(this, UltimeBarre);
    }

    private void MostraMessaggio(string testo, bool errore)
    {
        Messaggio = testo;
        ColoreMessaggio = errore ? Colori.Rosso : Colori.TestoSecondario;
    }

    private static void SulThreadGrafico(Action azione) => Application.Current.Dispatcher.InvokeAsync(azione);
}
