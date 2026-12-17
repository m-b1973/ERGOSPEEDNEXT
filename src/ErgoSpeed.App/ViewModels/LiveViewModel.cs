using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.App.ViewModels;

/// <summary>Dati del grafico a barre: un colore per ripetizione (null = esclusa) e la linea della soglia.</summary>
public sealed record DatiBarre(IReadOnlyList<double> Valori, IReadOnlyList<ColoreZona?> Colori, double? LineaSoglia);

public sealed class RigaRipetizione(RipetizioneDalVivo r)
{
    public int Numero => r.Numero;
    public Ripetizione Misure => r.Misure;
    public string Mpv => r.Misure.Propulsiva.MpvMs.ToString("0.00", CultureInfo.CurrentCulture);
    public string VelocitaMedia => r.Misure.Concentrica.VelocitaMediaMs.ToString("0.00", CultureInfo.CurrentCulture);
    public string VelocitaPicco => r.Misure.Concentrica.VelocitaPiccoMs.ToString("0.00", CultureInfo.CurrentCulture);
    public string SpazioPicco => r.Misure.Concentrica.PosizionePiccoMm.ToString("0", CultureInfo.CurrentCulture);
    public string Ampiezza => r.Misure.Concentrica.AmpiezzaMm.ToString("0", CultureInfo.CurrentCulture);
    public string Durata => r.Misure.Concentrica.DurataS.ToString("0.00", CultureInfo.CurrentCulture);
    public string PercentualePropulsiva => (r.Misure.Propulsiva.PercentualePropulsiva * 100).ToString("0", CultureInfo.CurrentCulture);
    public string Potenza => r.Misure.Propulsiva.PotenzaMediaW.ToString("0", CultureInfo.CurrentCulture);
    public string EccDurata => TestiEccentrica.Durata(r.Misure);
    public string EccVelocitaMedia => TestiEccentrica.VelocitaMedia(r.Misure);
    public string EccVelocitaPicco => TestiEccentrica.VelocitaPicco(r.Misure);
    public string RapportoTempi => TestiEccentrica.Rapporto(r.Misure);
    public string Perdita => r.Esclusa ? "esclusa"
        : r.Perdita is { } p ? Math.Max(0, p.Perdita).ToString("P0", CultureInfo.CurrentCulture) : "";
    public Brush Colore => r.Esclusa ? Colori.TestoSecondario : Colori.Zona(r.Perdita?.Colore);
}

public sealed partial class LiveViewModel : ObservableObject, ISezioneAttivabile
{
    public const double SecondiTraccia = 6;

    private readonly Servizi _servizi;
    private readonly DispatcherTimer _timer;
    private SessioneAllenamento? _sessione;
    private SerieDalVivo? _serie;
    private bool _segnaleAcustico;
    private int _tick;
    private volatile ErroreSalvataggio? _ultimoErrore;
    private double? _massaLetta;

    [ObservableProperty] private Atleta? _atletaSelezionato;
    [ObservableProperty] private Esercizio? _esercizioSelezionato;
    [ObservableProperty] private string _nuovoNome = "";
    [ObservableProperty] private string _nuovoCognome = "";
    [ObservableProperty] private string _massaCorporeaTesto = "";
    [ObservableProperty] private string _caricoTesto = "";
    [ObservableProperty] private bool _sessioneProfilo;
    [ObservableProperty] private string _zonaMinTesto = "";
    [ObservableProperty] private string _zonaMaxTesto = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TestoAvviaFerma), nameof(ConfigurazioneModificabile))]
    private bool _serieInCorso;

    [ObservableProperty] private string _valoreGrande = "–";
    [ObservableProperty] private Brush _coloreGrande;
    [ObservableProperty] private string _dettaglioRipetizione = "";
    [ObservableProperty] private string _discesaTesto = "";
    [ObservableProperty] private string _perditaTesto = "";
    [ObservableProperty] private string _riferimentoTesto = "";
    [ObservableProperty] private string _intestazione = "Scegli atleta, esercizio e carico, poi premi AVVIA SERIE o la barra spaziatrice.";
    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio;

    public LiveViewModel(Servizi servizi)
    {
        _servizi = servizi;
        _coloreGrande = Colori.Accento;
        _coloreMessaggio = Colori.TestoSecondario;
        foreach (var e in servizi.Archivio.Esercizi()) Esercizi.Add(e);
        foreach (var a in servizi.Archivio.Atleti()) Atleti.Add(a);
        _esercizioSelezionato = Esercizi.FirstOrDefault();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        _timer.Tick += AlTick;
        if (servizi.Avviso is { } avviso) MostraMessaggio(avviso, errore: true);
    }

    public ObservableCollection<Atleta> Atleti { get; } = [];
    public ObservableCollection<Esercizio> Esercizi { get; } = [];
    public ObservableCollection<RigaRipetizione> Righe { get; } = [];

    /// <summary>Metrica principale della serie mostrata: decide quale velocità della salita c'è nella tabella.</summary>
    public MetricaPrincipale MetricaSerie => _serie?.Impostazioni.Metrica ?? MetricaPrincipale.Mpv;

    public string TestoAvviaFerma => SerieInCorso ? "FERMA SERIE" : "AVVIA SERIE";
    public bool ConfigurazioneModificabile => !SerieInCorso;

    /// <summary>Spostamento sottratto alla posizione nella traccia (pulsante Azzera posizione).</summary>
    public double OffsetPosizioneMm { get; private set; }

    /// <summary>I grafici si disegnano nella vista: ScottPlot non si collega con i binding.</summary>
    public event EventHandler<DatiBarre>? BarreAggiornate;
    public event EventHandler<IReadOnlyList<PuntoTraccia>>? TracciaAggiornata;

    /// <summary>Ultimi dati dei grafici: la schermata li ridisegna quando viene ricreata (cambio di sezione).</summary>
    public DatiBarre? UltimeBarre { get; private set; }

    public IReadOnlyList<PuntoTraccia>? UltimaTraccia { get; private set; }

    /// <summary>Ripetizione scelta nella tabella o con un clic sui grafici: i grafici la evidenziano.</summary>
    [ObservableProperty] private RigaRipetizione? _ripetizioneSelezionata;

    public event EventHandler? SelezioneCambiata;

    partial void OnRipetizioneSelezionataChanged(RigaRipetizione? value) => SelezioneCambiata?.Invoke(this, EventArgs.Empty);

    public int IndiceSelezionato => RipetizioneSelezionata is { } r ? Righe.IndexOf(r) : -1;

    /// <summary>Tutta la traccia della serie (per evidenziare una ripetizione a serie finita).</summary>
    public IReadOnlyList<PuntoTraccia> TracciaSerie() => _serie?.Traccia(double.MaxValue) ?? [];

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
            string massa = MassaCorporeaTesto;
            double? letta = _massaLetta;
            Atleti.Clear();
            foreach (var a in _servizi.Archivio.Atleti()) Atleti.Add(a);
            Esercizi.Clear();
            foreach (var e in _servizi.Archivio.Esercizi()) Esercizi.Add(e);
            AtletaSelezionato = Atleti.FirstOrDefault(a => a.Id == atleta);
            EsercizioSelezionato = Esercizi.FirstOrDefault(e => e.Id == esercizio) ?? Esercizi.FirstOrDefault();
            // il testo scritto resta, a meno che nel frattempo sia stata registrata una massa nuova (scheda Atleti)
            if (AtletaSelezionato is not null && _massaLetta == letta) MassaCorporeaTesto = massa;
            // atleta modificato o eliminato: la prossima serie apre una sessione nuova con i dati aggiornati
            if (_sessione is not null && _sessione.Atleta != AtletaSelezionato) _sessione = null;
        }
        catch (SqliteException e)
        {
            MostraMessaggio($"Archivio non disponibile: {e.Message}", errore: true);
        }
    }

    partial void OnAtletaSelezionatoChanged(Atleta? value)
    {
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

    [RelayCommand]
    private void CreaAtleta()
    {
        try
        {
            long id = _servizi.Archivio.CreaAtleta(NuovoNome, NuovoCognome);
            var atleta = _servizi.Archivio.Atleti().Single(a => a.Id == id);
            Atleti.Add(atleta);
            AtletaSelezionato = atleta;
            NuovoNome = NuovoCognome = "";
            MostraMessaggio($"Atleta {atleta.NomeCompleto} creato.", errore: false);
        }
        catch (Exception e) when (e is ArgumentException or SqliteException)
        {
            MostraMessaggio(e.Message, errore: true);
        }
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
        var traccia = _serie?.Traccia(0.5);
        OffsetPosizioneMm = traccia is { Count: > 0 } ? traccia[^1].PosizioneMm : 0;
        MostraMessaggio("Posizione azzerata nella traccia.", errore: false);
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
            var serie = await _sessione.AvviaSerieAsync(esercizio, carico, preferenze);
            _serie = serie;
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
                    : "Serie in corso: premi FERMA SERIE o la barra spaziatrice alla fine.", errore: false);
            _tick = 0;
            _timer.Start();
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or SqliteException)
        {
            MostraMessaggio(e.Message, errore: true);
        }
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
        if (++_tick % 2 == 0)
        {
            UltimaTraccia = serie.Traccia(SecondiTraccia);
            TracciaAggiornata?.Invoke(this, UltimaTraccia);
        }
    }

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
            MostraMessaggio($"Serie {r.Numero} salvata: {valide} ripetizioni.", errore: false);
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
        Righe.Clear();
        foreach (var r in ripetizioni) Righe.Add(new RigaRipetizione(r));

        var ultima = ripetizioni.LastOrDefault(r => !r.Esclusa);
        if (ultima is null)
        {
            ValoreGrande = "–";
            ColoreGrande = Colori.Accento;
            DettaglioRipetizione = DiscesaTesto = PerditaTesto = RiferimentoTesto = "";
        }
        else
        {
            ValoreGrande = ultima.Misure.Valore(metrica).ToString("0.00", CultureInfo.CurrentCulture);
            ColoreGrande = Colori.Zona(ultima.Perdita?.Colore);
            DettaglioRipetizione = $"Ripetizione {ultima.Numero} · {(metrica == MetricaPrincipale.Mpv ? "MPV" : "velocità media")} m/s";
            DiscesaTesto = TestiEccentrica.Discesa(ultima.Misure);
            PerditaTesto = ultima.Perdita is { } p
                ? $"Perdita {Math.Max(0, p.Perdita).ToString("P0", CultureInfo.CurrentCulture)}" : "";
            RiferimentoTesto = ultima.Perdita?.Tipo == TipoRiferimento.Profilo
                ? $"rif. profilo {_sessione?.ProfiloSerieCorrente?.Data.ToString("dd/MM/yyyy", CultureInfo.CurrentCulture)}"
                : "rif. serie";
        }

        double? linea = ultima?.Perdita is { } q && _serie is not null
            ? q.RiferimentoMs * (1 - _serie.Impostazioni.Perdita.Soglia) : null;
        UltimeBarre = new DatiBarre(
            ripetizioni.Select(r => r.Misure.Valore(metrica)).ToList(),
            ripetizioni.Select(r => r.Esclusa ? (ColoreZona?)null : r.Perdita?.Colore ?? ColoreZona.Verde).ToList(),
            linea);
        BarreAggiornate?.Invoke(this, UltimeBarre);
    }

    private void MostraMessaggio(string testo, bool errore)
    {
        Messaggio = testo;
        ColoreMessaggio = errore ? Colori.Rosso : Colori.TestoSecondario;
    }

    private static void SulThreadGrafico(Action azione) => Application.Current.Dispatcher.InvokeAsync(azione);
}
