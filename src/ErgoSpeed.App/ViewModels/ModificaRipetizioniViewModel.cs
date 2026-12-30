using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.App.ViewModels;

/// <summary>Una ripetizione nella modifica: com'era e che cosa le si assegna adesso.</summary>
public sealed partial class RigaModifica : ObservableObject
{
    private readonly long _esercizioPrima;
    private readonly double _caricoPrima;
    private readonly bool _esclusaPrima;
    private readonly Esercizio _originale;

    public RigaModifica(RiepilogoSerie serie, RipetizioneArchiviata r, Esercizio esercizio)
    {
        SerieId = serie.Id;
        Serie = serie.Ordine;
        Numero = r.Misure.Numero;
        Profondita = Formato.Num(r.Misure.EccentricoDaInizialeMm, "0");
        Velocita = Formato.Num(serie.Metrica == MetricaPrincipale.Mpv ? r.Misure.Propulsiva.MpvMs : r.Misure.Concentrica.VelocitaMediaMs, "0.00");
        _esercizioPrima = esercizio.Id;
        _caricoPrima = serie.CaricoKg;
        _esclusaPrima = r.Esclusa;
        _esercizio = _originale = esercizio;
        _caricoKg = serie.CaricoKg;
        _esclusa = r.Esclusa;
    }

    public long SerieId { get; }
    public int Serie { get; }
    public int Numero { get; }
    public string Profondita { get; }
    public string Velocita { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NomeEsercizio), nameof(Colore), nameof(Peso))]
    private Esercizio _esercizio;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Carico), nameof(Colore), nameof(Peso))]
    private double _caricoKg;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Stato), nameof(Colore), nameof(Peso))]
    private bool _esclusa;

    public string NomeEsercizio => Esercizio.Nome;
    public string Carico => Formato.Kg(CaricoKg);
    public string Stato => Esclusa ? "esclusa" : "";

    public bool Cambiata => Esercizio.Id != _esercizioPrima || Math.Abs(CaricoKg - _caricoPrima) > 1e-9 || Esclusa != _esclusaPrima;

    /// <summary>Le righe cambiate sono in giallo, le escluse in grigio.</summary>
    public Brush Colore => Cambiata ? Colori.Giallo : Esclusa ? Colori.TestoSecondario : Colori.Testo;
    public System.Windows.FontWeight Peso => Cambiata ? System.Windows.FontWeights.SemiBold : System.Windows.FontWeights.Normal;

    public void Ripristina()
    {
        Esercizio = _originale;
        CaricoKg = _caricoPrima;
        Esclusa = _esclusaPrima;
    }

    public RipetizioneDaModificare Richiesta => new(SerieId, Numero, Esercizio.Id, CaricoKg, Esclusa);
}

/// <summary>
/// Modifica delle ripetizioni di una serie, nella tabella dello Storico: si scelgono le ripetizioni, si assegnano
/// esercizio, carico o esclusione e il programma ne ricava se correggere, dividere o riunire (CorrezioneSerie). Lavora
/// sul gruppo della serie scelta: lei e le altre parti della stessa divisione.
/// </summary>
public sealed partial class ModificaRipetizioniViewModel : ObservableObject
{
    private readonly Servizi _servizi;
    private readonly CorrezioneSerie _correzione;
    private AnteprimaCorrezione? _anteprima;

    public ModificaRipetizioniViewModel(Servizi servizi, IReadOnlyList<RiepilogoSerie> serieDellaSessione, long serieId)
    {
        _servizi = servizi;
        _correzione = new CorrezioneSerie(servizi.Archivio);
        foreach (var e in servizi.Archivio.Esercizi()) Esercizi.Add(e);
        var gruppo = CorrezioneSerie.Gruppo(serieDellaSessione, serieId);
        foreach (var s in gruppo)
        {
            var esercizio = Esercizi.First(e => e.Id == s.EsercizioId);
            foreach (var r in servizi.Archivio.LeggiSerie(s.Id, conCampioni: false).Ripetizioni)
                Righe.Add(new RigaModifica(s, r, esercizio));
        }
        if (Righe.Count == 0) throw new InvalidOperationException("La serie non ha ripetizioni da modificare.");
        var scelta = gruppo.First(s => s.Id == serieId);
        _esercizioScelto = Esercizi.First(e => e.Id == scelta.EsercizioId);
        _caricoTesto = Formato.Num(scelta.CaricoKg, "0.##");
        Titolo = gruppo.Count == 1
            ? $"Modifica delle ripetizioni della serie {scelta.Ordine}"
            : $"Modifica delle ripetizioni delle serie {gruppo[0].Ordine}–{gruppo[^1].Ordine} (parti di una serie divisa)";
        Aggiorna();
    }

    public string Titolo { get; }
    public ObservableCollection<RigaModifica> Righe { get; } = [];
    public ObservableCollection<Esercizio> Esercizi { get; } = [];

    /// <summary>Le righe scelte nella tabella: le aggiorna la vista.</summary>
    public IReadOnlyList<RigaModifica> Selezionate { get; private set; } = [];

    [ObservableProperty] private Esercizio _esercizioScelto;
    [ObservableProperty] private string _caricoTesto;
    [ObservableProperty] private string _nuovoEsercizioNome = "";
    [ObservableProperty] private string _testoSelezione = "Nessuna ripetizione selezionata: fai clic sulle righe (Maiusc per un intervallo, Ctrl per aggiungerne).";
    [ObservableProperty] private string _cambiamenti = "";
    [ObservableProperty] private string _avvisi = "";
    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio = Colori.TestoSecondario;
    [ObservableProperty] private bool _salvabile;

    public bool CiSonoSelezionate => Selezionate.Count > 0;

    /// <summary>Esito dell'ultimo salvataggio, per il messaggio dello Storico.</summary>
    public string Esito { get; private set; } = "";

    /// <summary>La serie su cui tornare dopo il salvataggio: la prima del gruppo, che resta sempre.</summary>
    public long SerieDaMostrare => Righe[0].SerieId;

    public event EventHandler? Salvata;

    public void CambiaSelezione(IEnumerable<RigaModifica> righe)
    {
        Selezionate = Righe.Where(righe.Contains).ToList();
        OnPropertyChanged(nameof(CiSonoSelezionate));
        TestoSelezione = Selezionate.Count switch
        {
            0 => "Nessuna ripetizione selezionata: fai clic sulle righe (Maiusc per un intervallo, Ctrl per aggiungerne).",
            1 => $"Selezionata la ripetizione {Selezionate[0].Numero} della serie {Selezionate[0].Serie}.",
            _ => $"Selezionate {Selezionate.Count} ripetizioni.",
        };
    }

    [RelayCommand]
    private void AssegnaEsercizio()
    {
        if (!CiSonoSelezionate) return;
        foreach (var r in Selezionate) r.Esercizio = EsercizioScelto;
        Aggiorna();
    }

    [RelayCommand]
    private void AssegnaCarico()
    {
        if (!CiSonoSelezionate) return;
        if (!Numeri.ProvaLeggi(CaricoTesto, out double carico) || carico < 0 || carico > 1000)
        {
            Mostra("Carico non valido: scrivi un numero tra 0 e 1000 kg.", errore: true);
            return;
        }
        foreach (var r in Selezionate) r.CaricoKg = carico;
        Aggiorna();
    }

    [RelayCommand]
    private void Escludi() => CambiaEsclusione(true);

    [RelayCommand]
    private void Includi() => CambiaEsclusione(false);

    private void CambiaEsclusione(bool esclusa)
    {
        if (!CiSonoSelezionate) return;
        foreach (var r in Selezionate) r.Esclusa = esclusa;
        Aggiorna();
    }

    /// <summary>Nuovo esercizio con le stesse impostazioni di quello scelto (verso, quota di massa, soglie).</summary>
    [RelayCommand]
    private void AggiungiEsercizio()
    {
        string nome = NuovoEsercizioNome.Trim();
        if (nome.Length == 0)
        {
            Mostra("Scrivi il nome del nuovo esercizio, ad esempio «Squat 90°».", errore: true);
            return;
        }
        try
        {
            long id = _servizi.Archivio.CreaEsercizio(EsercizioScelto with { Nome = nome });
            var tutti = _servizi.Archivio.Esercizi().ToList();
            int posto = tutti.FindIndex(e => e.Id == id);
            var nuovo = tutti[posto];
            Esercizi.Insert(Math.Min(posto, Esercizi.Count), nuovo); // al suo posto in ordine alfabetico
            EsercizioScelto = nuovo;
            NuovoEsercizioNome = "";
            Mostra($"Aggiunto «{nome}» alla libreria degli esercizi, con le impostazioni di quello che era scelto.", errore: false);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or SqliteException)
        {
            Mostra(e.Message, errore: true);
        }
    }

    /// <summary>Riporta tutte le ripetizioni come sono salvate.</summary>
    [RelayCommand]
    private void Ripristina()
    {
        foreach (var r in Righe) r.Ripristina();
        Aggiorna();
    }

    /// <summary>Ricalcola l'anteprima: cosa cambierà salvando.</summary>
    private void Aggiorna()
    {
        _anteprima = null;
        Salvabile = false;
        try
        {
            var anteprima = _correzione.PreparaModifica(Righe.Select(r => r.Richiesta).ToList(), DateTime.Now);
            Cambiamenti = anteprima.NienteDaFare
                ? "Niente da salvare: assegna esercizio, carico o esclusione alle ripetizioni selezionate."
                : string.Join("\n", anteprima.Cambiamenti.Select(t => "• " + t));
            Avvisi = string.Join("\n", anteprima.Avvisi.Select(t => "⚠ " + t));
            if (anteprima.NienteDaFare) return;
            _anteprima = anteprima;
            Salvabile = true;
            Mostra("Prima di salvare viene fatto un backup dell'archivio.", errore: false);
        }
        catch (Exception e) when (e is ArgumentException or KeyNotFoundException or InvalidOperationException
                                      or NotSupportedException or SqliteException)
        {
            Cambiamenti = "";
            Avvisi = "";
            Mostra(e.Message, errore: true);
        }
    }

    [RelayCommand]
    private void Salva()
    {
        if (_anteprima is not { NienteDaFare: false } anteprima) return;
        try
        {
            Backup.Crea(_servizi.Archivio, DateTime.Now);
            _correzione.Applica(anteprima);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException
                                      or KeyNotFoundException or SqliteException)
        {
            Mostra($"Modifica non salvata: {e.Message}", errore: true);
            return;
        }
        Esito = "Modifica salvata (backup fatto prima): " + string.Join("; ", anteprima.Cambiamenti) + ".";
        Salvata?.Invoke(this, EventArgs.Empty);
    }

    private void Mostra(string testo, bool errore)
    {
        Messaggio = testo;
        ColoreMessaggio = errore ? Colori.Rosso : Colori.TestoSecondario;
    }
}
