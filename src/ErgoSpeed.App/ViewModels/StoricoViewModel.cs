using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Reports;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace ErgoSpeed.App.ViewModels;

/// <summary>Voce di un filtro: Id null = tutti.</summary>
public sealed record Voce(string Nome, long? Id);

public sealed class RigaSessione(RiepilogoSessione s)
{
    public long Id => s.Id;
    public RiepilogoSessione Dati => s;
    public string Data => Formato.Data(s.DataOra);
    public string Atleta => s.NomeAtleta;
    public string Tipo => s.Tipo == TipoSessione.Profilo ? "Profilo" : "Allenamento";
    public string Esercizi => s.Esercizi;
    public int Serie => s.NumeroSerie;
    public string Massa => Formato.Kg(s.MassaCorporeaKg);
    public string Importata => s.Importata ? "importata" : "";
    public string Note => s.Note ?? "";
}

public sealed class RigaSerie(RiepilogoSerie s)
{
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
    public string Migliore => s.Migliore is { } v
        ? $"{Formato.Num(v, "0.00")} m/s ({(s.Metrica == MetricaPrincipale.Mpv ? "MPV" : "V media")})" : "–";
}

/// <summary>Una ripetizione nella tabella dello Storico: i testi delle metriche dell'elenco unico per Id.</summary>
public sealed class RigaRipetizioneStorico(RipetizioneArchiviata r, ContestoMetrica c)
{
    public int Numero => r.Misure.Numero;
    public Ripetizione Misure => r.Misure;
    public IReadOnlyDictionary<string, string> Testi { get; } = CatalogoMetriche.DiRipetizione
        .ToDictionary(m => m.Id, m => Formato.Num(m.Valore!(c), m.Formato));
    public string Perdita => r.Esclusa ? "esclusa" : Testi["perdita"] is var p && p != "–" ? p + "%" : "";
    public Brush Colore => r.Esclusa ? Colori.TestoSecondario : Colori.Testo;
}

/// <summary>Un gruppo di colonne della tabella delle ripetizioni che si può mostrare o nascondere.</summary>
public sealed partial class GruppoVisibile(GruppoMetrica gruppo, bool visibile) : ObservableObject
{
    public GruppoMetrica Gruppo => gruppo;
    public string Nome => CatalogoMetriche.NomeGruppo(gruppo);
    [ObservableProperty] private bool _visibile = visibile;
}

public sealed partial class StoricoViewModel : ObservableObject, ISezioneAttivabile
{
    public const int Limite = 500;

    private readonly Servizi _servizi;
    private bool _caricamento;

    [ObservableProperty] private Voce? _atletaFiltro;
    [ObservableProperty] private Voce? _esercizioFiltro;
    [ObservableProperty] private DateTime? _da;
    [ObservableProperty] private DateTime? _a;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SessioneAperta))]
    private RigaSessione? _sessioneSelezionata;

    [ObservableProperty] private RigaSerie? _serieSelezionata;
    [ObservableProperty] private string _noteSessione = "";
    [ObservableProperty] private string _riepilogoElenco = "";
    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio;

    public StoricoViewModel(Servizi servizi)
    {
        _servizi = servizi;
        _coloreMessaggio = Colori.TestoSecondario;
        IReadOnlySet<GruppoMetrica> visibili;
        try
        {
            visibili = GruppiColonne.Leggi(_servizi.Archivio.LeggiImpostazione(GruppiColonne.Chiave));
        }
        catch (SqliteException)
        {
            visibili = GruppiColonne.Predefiniti;
        }
        Gruppi = GruppiColonne.Tutti.Select(g => new GruppoVisibile(g, visibili.Contains(g))).ToList();
        foreach (var g in Gruppi) g.PropertyChanged += (_, _) => SalvaGruppi();
    }

    /// <summary>Gruppi di colonne della tabella delle ripetizioni; la scelta viene ricordata (§8).</summary>
    public IReadOnlyList<GruppoVisibile> Gruppi { get; }

    private void SalvaGruppi()
    {
        try
        {
            _servizi.Archivio.ScriviImpostazione(GruppiColonne.Chiave,
                GruppiColonne.Scrivi(Gruppi.Where(g => g.Visibile).Select(g => g.Gruppo)));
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
        NoteSessione = value?.Note ?? "";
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
        Ripetizioni.Clear();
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

    [RelayCommand]
    private void EliminaSessione()
    {
        if (SessioneSelezionata is not { } s) return;
        var risposta = MessageBox.Show(
            $"Eliminare la sessione di {s.Atleta} del {s.Data}?\n\nVerranno cancellate le sue {s.Serie} serie con ripetizioni " +
            "e campioni. L'operazione non si può annullare.",
            "Elimina sessione", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (risposta != MessageBoxResult.Yes) return;
        try
        {
            _servizi.Archivio.EliminaSessione(s.Id);
            SessioneSelezionata = null;
            CaricaSessioni();
            Mostra("Sessione eliminata.", errore: false);
        }
        catch (SqliteException e)
        {
            Mostra(e.Message, errore: true);
        }
    }

    [RelayCommand]
    private void Confronta()
    {
        if (SessioneSelezionata is not { } s) return;
        var finestra = new Views.ConfrontoWindow(new ConfrontoViewModel(_servizi, s.Dati)) { Owner = Application.Current.MainWindow };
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
                : $"{Sessioni.Count} sessioni";
            SessioneSelezionata = Sessioni.FirstOrDefault(r => r.Id == selezionata);
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
        }
    }

    private void MostraSerie(SerieSalvata? serie)
    {
        SerieMostrata = serie;
        SerieCaricata?.Invoke(this, serie);
    }

    private void Mostra(string testo, bool errore)
    {
        Messaggio = testo;
        ColoreMessaggio = errore ? Colori.Rosso : Colori.TestoSecondario;
    }
}
