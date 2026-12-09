using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using ErgoSpeed.Reports;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.App.ViewModels;

public sealed record RigaMassa(string Data, string Kg);

public sealed record RigaSessioneAtleta(string Data, string Esercizi, string Serie, string Note);

public sealed partial class AtletiViewModel : ObservableObject, ISezioneAttivabile
{
    public const string TutteLeSquadre = "Tutte le squadre";

    private readonly Servizi _servizi;
    private List<Atleta> _tutti = [];
    private bool _nuovo;

    [ObservableProperty] private string _ricerca = "";
    [ObservableProperty] private string _squadraFiltro = TutteLeSquadre;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SchedaVisibile), nameof(TitoloScheda), nameof(AtletaEsistente))]
    private Atleta? _atletaSelezionato;

    [ObservableProperty] private string _nome = "";
    [ObservableProperty] private string _cognome = "";
    [ObservableProperty] private string _squadra = "";
    [ObservableProperty] private DateTime? _dataNascita;
    [ObservableProperty] private string _note = "";
    [ObservableProperty] private string _nuovaMassaTesto = "";
    [ObservableProperty] private Esercizio? _esercizioSoglia;
    [ObservableProperty] private string _sogliaPersonaleTesto = "";
    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio;

    public AtletiViewModel(Servizi servizi)
    {
        _servizi = servizi;
        _coloreMessaggio = Colori.TestoSecondario;
    }

    public ObservableCollection<Atleta> Atleti { get; } = [];
    public ObservableCollection<string> Squadre { get; } = [];
    public ObservableCollection<RigaMassa> StoricoMassa { get; } = [];
    public ObservableCollection<RigaSessioneAtleta> UltimeSessioni { get; } = [];
    public ObservableCollection<Esercizio> Esercizi { get; } = [];
    public ObservableCollection<RigaProfilo> ProfiliAtleta { get; } = [];

    public bool SchedaVisibile => AtletaSelezionato is not null || _nuovo;
    public bool AtletaEsistente => AtletaSelezionato is not null;
    public string TitoloScheda => AtletaSelezionato?.NomeCompleto ?? "Nuovo atleta";

    public void Attivata()
    {
        long? selezionato = AtletaSelezionato?.Id;
        try
        {
            _tutti = _servizi.Archivio.Atleti().ToList();
            string squadra = SquadraFiltro;
            Squadre.Clear();
            Squadre.Add(TutteLeSquadre);
            foreach (var s in _servizi.Archivio.Squadre()) Squadre.Add(s);
            SquadraFiltro = Squadre.Contains(squadra) ? squadra : TutteLeSquadre;
            Esercizi.Clear();
            foreach (var e in _servizi.Archivio.Esercizi()) Esercizi.Add(e);
            EsercizioSoglia ??= Esercizi.FirstOrDefault();
            Filtra();
            AtletaSelezionato = Atleti.FirstOrDefault(a => a.Id == selezionato);
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
        }
    }

    partial void OnRicercaChanged(string value) => Filtra();

    partial void OnSquadraFiltroChanged(string value) => Filtra();

    partial void OnAtletaSelezionatoChanged(Atleta? value)
    {
        if (value is not null) _nuovo = false;
        OnPropertyChanged(nameof(SchedaVisibile));
        Nome = value?.Nome ?? "";
        Cognome = value?.Cognome ?? "";
        Squadra = value?.Squadra ?? "";
        DataNascita = value?.DataNascita?.ToDateTime(TimeOnly.MinValue);
        Note = value?.Note ?? "";
        CaricaDettagli();
    }

    partial void OnEsercizioSogliaChanged(Esercizio? value) => CaricaSogliaPersonale();

    [RelayCommand]
    private void Nuovo()
    {
        AtletaSelezionato = null;
        _nuovo = true;
        OnPropertyChanged(nameof(SchedaVisibile));
        Mostra("Scrivi i dati del nuovo atleta e premi Salva.", errore: false);
    }

    [RelayCommand]
    private void Salva()
    {
        try
        {
            DateOnly? nascita = DataNascita is { } d ? DateOnly.FromDateTime(d) : null;
            long id;
            if (AtletaSelezionato is { } atleta)
            {
                id = atleta.Id;
                _servizi.Archivio.AggiornaAtleta(new Atleta(id, Nome, Cognome, Squadra, nascita, Note));
            }
            else
            {
                id = _servizi.Archivio.CreaAtleta(Nome, Cognome, Squadra, nascita, Note);
            }
            _nuovo = false;
            AtletaSelezionato = null;
            Attivata();
            AtletaSelezionato = Atleti.FirstOrDefault(a => a.Id == id) ?? _tutti.FirstOrDefault(a => a.Id == id);
            Mostra("Dati dell'atleta salvati.", errore: false);
        }
        catch (Exception e) when (e is ArgumentException or SqliteException)
        {
            Mostra(e.Message, errore: true);
        }
    }

    [RelayCommand]
    private void Elimina()
    {
        if (AtletaSelezionato is not { } atleta) return;
        try
        {
            int sessioni = _servizi.Archivio.Sessioni(new FiltroSessioni(AtletaId: atleta.Id)).Count;
            var risposta = MessageBox.Show(
                $"Eliminare {atleta.NomeCompleto}?\n\nVerranno cancellate anche le sue {sessioni} sessioni con tutte le serie, " +
                "lo storico della massa corporea e le soglie personali. L'operazione non si può annullare.",
                "Elimina atleta", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (risposta != MessageBoxResult.Yes) return;
            _servizi.Archivio.EliminaAtleta(atleta.Id);
            AtletaSelezionato = null;
            Attivata();
            Mostra($"{atleta.NomeCompleto} eliminato.", errore: false);
        }
        catch (SqliteException e)
        {
            Mostra(e.Message, errore: true);
        }
    }

    [RelayCommand]
    private void AggiungiMassa()
    {
        if (AtletaSelezionato is not { } atleta) return;
        if (!Numeri.ProvaLeggi(NuovaMassaTesto, out double kg))
        {
            Mostra("Inserisci la massa in kg, ad esempio 78,5.", errore: true);
            return;
        }
        try
        {
            _servizi.Archivio.RegistraMassaCorporea(atleta.Id, DateTime.Now, kg);
            NuovaMassaTesto = "";
            CaricaDettagli();
            Mostra("Massa corporea registrata.", errore: false);
        }
        catch (Exception e) when (e is ArgumentException or SqliteException)
        {
            Mostra(e.Message, errore: true);
        }
    }

    [RelayCommand]
    private void SalvaSoglia()
    {
        if (AtletaSelezionato is not { } atleta || EsercizioSoglia is not { } esercizio) return;
        if (!Numeri.ProvaLeggi(SogliaPersonaleTesto, out double percentuale))
        {
            Mostra("Inserisci la soglia in %, ad esempio 15.", errore: true);
            return;
        }
        try
        {
            _servizi.Archivio.ImpostaSogliaAtletaEsercizio(atleta.Id, esercizio.Id, percentuale / 100);
            Mostra($"Soglia personale per {esercizio.Nome}: {Formato.Num(percentuale, "0.#")}%.", errore: false);
        }
        catch (Exception e) when (e is ArgumentException or SqliteException)
        {
            Mostra(e.Message, errore: true);
        }
    }

    [RelayCommand]
    private void RimuoviSoglia()
    {
        if (AtletaSelezionato is not { } atleta || EsercizioSoglia is not { } esercizio) return;
        try
        {
            _servizi.Archivio.ImpostaSogliaAtletaEsercizio(atleta.Id, esercizio.Id, null);
            CaricaSogliaPersonale();
            Mostra($"Per {esercizio.Nome} vale di nuovo la soglia dell'esercizio o quella generale.", errore: false);
        }
        catch (SqliteException e)
        {
            Mostra(e.Message, errore: true);
        }
    }

    private void Filtra()
    {
        string testo = Ricerca.Trim();
        var visibili = _tutti.Where(a =>
            (SquadraFiltro == TutteLeSquadre || string.Equals(a.Squadra, SquadraFiltro, StringComparison.OrdinalIgnoreCase)) &&
            (testo.Length == 0 || a.NomeCompleto.Contains(testo, StringComparison.CurrentCultureIgnoreCase) ||
             (a.Squadra?.Contains(testo, StringComparison.CurrentCultureIgnoreCase) ?? false)));
        long? selezionato = AtletaSelezionato?.Id;
        Atleti.Clear();
        foreach (var a in visibili) Atleti.Add(a);
        if (selezionato is not null) AtletaSelezionato = Atleti.FirstOrDefault(a => a.Id == selezionato);
    }

    private void CaricaDettagli()
    {
        StoricoMassa.Clear();
        UltimeSessioni.Clear();
        ProfiliAtleta.Clear();
        if (AtletaSelezionato is not { } atleta) return;
        try
        {
            foreach (var m in _servizi.Archivio.StoricoMassa(atleta.Id))
                StoricoMassa.Add(new RigaMassa(m.Data.ToString("dd/MM/yyyy", CultureInfo.CurrentCulture), Formato.Kg(m.Kg)));
            foreach (var s in _servizi.Archivio.Sessioni(new FiltroSessioni(AtletaId: atleta.Id), limite: 10))
                UltimeSessioni.Add(new RigaSessioneAtleta(Formato.Data(s.DataOra), s.Esercizi, $"{s.NumeroSerie} serie", s.Note ?? ""));
            double r2Minimo = _servizi.Archivio.LeggiPreferenze().R2Minimo;
            var nomi = _servizi.Archivio.Esercizi().ToDictionary(e => e.Id, e => e.Nome);
            foreach (var p in _servizi.Archivio.UltimiProfili(atleta.Id)) ProfiliAtleta.Add(new RigaProfilo(p, r2Minimo, nomi));
            CaricaSogliaPersonale();
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
        }
    }

    private void CaricaSogliaPersonale()
    {
        if (AtletaSelezionato is not { } atleta || EsercizioSoglia is not { } esercizio)
        {
            SogliaPersonaleTesto = "";
            return;
        }
        try
        {
            double? soglia = _servizi.Archivio.SogliaAtletaEsercizio(atleta.Id, esercizio.Id);
            SogliaPersonaleTesto = soglia is { } s ? Formato.Num(s * 100, "0.#") : "";
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
        }
    }

    [RelayCommand]
    private void ReportPdfAtleta()
    {
        if (AtletaSelezionato is not { } atleta) return;
        var esito = Esportazione.Salva("Report PDF dei profili", Esportazione.FiltroPdf,
            NomeFile.Atleta(atleta, DateTime.Today, ".pdf"),
            percorso => PdfAtleta.Salva(LetturaReport.Atleta(_servizi.Archivio, atleta.Id, DateTime.Now),
                _servizi.Archivio.LeggiPreferenze().R2Minimo, percorso), apri: true);
        if (esito is { } e) Mostra(e.Testo, e.Errore);
    }

    private void Mostra(string testo, bool errore)
    {
        Messaggio = testo;
        ColoreMessaggio = errore ? Colori.Rosso : Colori.TestoSecondario;
    }
}
