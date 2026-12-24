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

/// <summary>Un punto in cui dividere: dopo la ripetizione Numero, con quante ripetizioni restano nelle due parti.</summary>
public sealed record PuntoDivisione(int Numero, int Totale)
{
    public override string ToString() => $"dopo la ripetizione {Numero} ({Numero} + {Totale - Numero})";
}

/// <summary>Una ripetizione nell'elenco che aiuta a scegliere dove dividere: profondità e velocità.</summary>
public sealed record RigaDivisione(string Numero, string Profondita, string Velocita);

/// <summary>
/// Finestra di correzione di una serie salvata (esercizio, carico, massa corporea della sessione) o di divisione in due
/// parti. L'anteprima si aggiorna a ogni modifica e dice cosa cambierà, profili compresi; si salva solo con il pulsante,
/// dopo un backup dell'archivio.
/// </summary>
public sealed partial class CorrezioneSerieViewModel : ObservableObject
{
    private readonly Servizi _servizi;
    private readonly CorrezioneSerie _correzione;
    private readonly SerieSalvata _serie;
    private readonly RiepilogoSessione _sessione;
    private readonly bool _pronto;
    private AnteprimaCorrezione? _anteprima;

    public CorrezioneSerieViewModel(Servizi servizi, long serieId, bool dividi)
    {
        _servizi = servizi;
        _correzione = new CorrezioneSerie(servizi.Archivio);
        _coloreMessaggio = Colori.TestoSecondario;
        Dividi = dividi;
        _serie = servizi.Archivio.LeggiSerie(serieId, conCampioni: false);
        _sessione = servizi.Archivio.LeggiSessione(_serie.SessioneId);
        foreach (var e in servizi.Archivio.Esercizi()) Esercizi.Add(e);
        var esercizio = Esercizi.First(e => e.Id == _serie.EsercizioId);
        NomeEsercizioOriginale = esercizio.Nome;

        int n = _serie.Ripetizioni.Count;
        Titolo = dividi ? $"Dividi la serie {_serie.Ordine}" : $"Correggi la serie {_serie.Ordine}";
        Descrizione = $"{_sessione.NomeAtleta}, {Formato.Data(_sessione.DataOra)}: {esercizio.Nome}, {Formato.Kg(_serie.CaricoKg)}, " +
                      (n == 1 ? "1 ripetizione" : $"{n} ripetizioni") + ".";
        int altre = servizi.Archivio.SerieDellaSessione(_serie.SessioneId)
            .Count(s => s.EsercizioId == _serie.EsercizioId && s.Id != serieId);
        TestoAncheAlleAltre = altre == 1
            ? $"Cambia l'esercizio anche nell'altra serie di {esercizio.Nome} di questa sessione"
            : $"Cambia l'esercizio anche nelle altre {altre} serie di {esercizio.Nome} di questa sessione";
        AltreSerieStessoEsercizio = altre > 0;

        _esercizioScelto = _esercizioPrima = _esercizioSeconda = esercizio;
        _caricoTesto = _caricoPrimaTesto = _caricoSecondaTesto = Formato.Num(_serie.CaricoKg, "0.##");
        _massaTesto = Formato.Num(_sessione.MassaCorporeaKg, "0.##");
        for (int k = 1; k < n; k++) PuntiDivisione.Add(new PuntoDivisione(k, n));
        _puntoScelto = PuntiDivisione.Count > 0 ? PuntiDivisione[PuntiDivisione.Count / 2] : null;
        foreach (var r in _serie.Ripetizioni)
            Ripetizioni.Add(new RigaDivisione(r.Esclusa ? $"{r.Misure.Numero} (esclusa)" : $"{r.Misure.Numero}",
                Formato.Num(r.Misure.EccentricoDaInizialeMm, "0"), Formato.Num(r.Misure.Valore(_serie.Metrica), "0.00")));
        _nuovoEsercizioNome = esercizio.Nome + " ";
        _pronto = true;
        Aggiorna();
    }

    public bool Dividi { get; }
    public bool Correggi => !Dividi;
    public string Titolo { get; }
    public string Descrizione { get; }
    public string NomeEsercizioOriginale { get; }
    public string TestoAncheAlleAltre { get; }
    public bool AltreSerieStessoEsercizio { get; }
    public ObservableCollection<Esercizio> Esercizi { get; } = [];
    public ObservableCollection<PuntoDivisione> PuntiDivisione { get; } = [];
    public ObservableCollection<RigaDivisione> Ripetizioni { get; } = [];
    public ObservableCollection<string> Cambiamenti { get; } = [];
    public ObservableCollection<string> Avvisi { get; } = [];

    [ObservableProperty] private Esercizio? _esercizioScelto;
    [ObservableProperty] private string _caricoTesto;
    [ObservableProperty] private string _massaTesto;
    [ObservableProperty] private bool _ancheAlleAltre;
    [ObservableProperty] private PuntoDivisione? _puntoScelto;
    [ObservableProperty] private Esercizio? _esercizioPrima;
    [ObservableProperty] private string _caricoPrimaTesto;
    [ObservableProperty] private Esercizio? _esercizioSeconda;
    [ObservableProperty] private string _caricoSecondaTesto;
    [ObservableProperty] private string _nuovoEsercizioNome;
    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio;
    [ObservableProperty] private bool _salvabile;
    [ObservableProperty] private bool _ciSonoAvvisi;

    /// <summary>true = correzione salvata, la finestra si chiude.</summary>
    public event EventHandler<bool>? Chiudi;

    /// <summary>Quello che è stato salvato, per il messaggio nello Storico.</summary>
    public string Esito { get; private set; } = "";

    partial void OnEsercizioSceltoChanged(Esercizio? value) => Aggiorna();
    partial void OnCaricoTestoChanged(string value) => Aggiorna();
    partial void OnMassaTestoChanged(string value) => Aggiorna();
    partial void OnAncheAlleAltreChanged(bool value) => Aggiorna();
    partial void OnPuntoSceltoChanged(PuntoDivisione? value) => Aggiorna();
    partial void OnEsercizioPrimaChanged(Esercizio? value) => Aggiorna();
    partial void OnCaricoPrimaTestoChanged(string value) => Aggiorna();
    partial void OnEsercizioSecondaChanged(Esercizio? value) => Aggiorna();
    partial void OnCaricoSecondaTestoChanged(string value) => Aggiorna();

    /// <summary>Ricalcola l'anteprima con i valori scritti; niente viene salvato.</summary>
    private void Aggiorna()
    {
        if (!_pronto) return;
        _anteprima = null;
        Salvabile = false;
        Cambiamenti.Clear();
        Avvisi.Clear();
        CiSonoAvvisi = false;
        try
        {
            if (Dividi)
            {
                if (PuntoScelto is not { } punto || EsercizioPrima is not { } e1 || EsercizioSeconda is not { } e2)
                {
                    Mostra("Scegli dove dividere e l'esercizio delle due parti.", errore: true);
                    return;
                }
                if (!Numeri.ProvaLeggi(CaricoPrimaTesto, out double c1) || !Numeri.ProvaLeggi(CaricoSecondaTesto, out double c2))
                {
                    Mostra("Inserisci il carico delle due parti in kg (0 se a corpo libero).", errore: true);
                    return;
                }
                _anteprima = _correzione.PreparaDivisione(_serie.Id, punto.Numero, new ParteDivisione(e1.Id, c1),
                    new ParteDivisione(e2.Id, c2), DateTime.Now);
            }
            else
            {
                if (EsercizioScelto is not { } esercizio)
                {
                    Mostra("Scegli l'esercizio.", errore: true);
                    return;
                }
                if (!Numeri.ProvaLeggi(CaricoTesto, out double carico))
                {
                    Mostra("Inserisci il carico in kg (0 se a corpo libero).", errore: true);
                    return;
                }
                if (!Numeri.ProvaLeggi(MassaTesto, out double massa))
                {
                    Mostra("Inserisci la massa corporea in kg, ad esempio 78,5.", errore: true);
                    return;
                }
                _anteprima = _correzione.Prepara(new RichiestaCorrezione(_serie.Id, esercizio.Id, carico, massa,
                    AncheAlleAltre && esercizio.Id != _serie.EsercizioId), DateTime.Now);
            }
        }
        catch (Exception e) when (e is ArgumentException or KeyNotFoundException or InvalidDataException or SqliteException)
        {
            Mostra(e.Message, errore: true);
            return;
        }
        if (_anteprima.NienteDaFare)
        {
            Mostra("Nessun cambiamento: modifica esercizio, carico o massa.", errore: false);
            return;
        }
        foreach (var t in _anteprima.Cambiamenti) Cambiamenti.Add(t);
        foreach (var t in _anteprima.Avvisi) Avvisi.Add(t);
        CiSonoAvvisi = Avvisi.Count > 0;
        Salvabile = true;
        Mostra("Prima di salvare viene fatto un backup dell'archivio.", errore: false);
    }

    /// <summary>Nuovo esercizio con le stesse impostazioni di quello della serie (verso, quota di massa, soglie).</summary>
    [RelayCommand]
    private void AggiungiEsercizio()
    {
        string nome = NuovoEsercizioNome.Trim();
        if (nome.Length == 0 || nome == NomeEsercizioOriginale)
        {
            Mostra("Scrivi il nome del nuovo esercizio, ad esempio «Squat 90°».", errore: true);
            return;
        }
        try
        {
            var modello = Esercizi.First(e => e.Id == _serie.EsercizioId);
            long id = _servizi.Archivio.CreaEsercizio(modello with { Nome = nome });
            var nuovo = _servizi.Archivio.Esercizi().First(e => e.Id == id);
            Esercizi.Add(nuovo);
            if (Correggi) EsercizioScelto = nuovo;
            Mostra($"Aggiunto «{nome}» alla libreria degli esercizi" +
                   (Dividi ? ": sceglilo per la parte giusta." : "."), errore: false);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or SqliteException)
        {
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
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SqliteException)
        {
            Mostra($"Backup non riuscito, quindi la correzione non è stata salvata: {e.Message}", errore: true);
            return;
        }
        try
        {
            _correzione.Applica(anteprima);
        }
        catch (Exception e) when (e is ArgumentException or KeyNotFoundException or SqliteException)
        {
            Mostra($"Correzione non salvata: {e.Message}", errore: true);
            return;
        }
        Esito = Dividi ? $"Serie {_serie.Ordine} divisa in due." : $"Serie {_serie.Ordine} corretta.";
        Chiudi?.Invoke(this, true);
    }

    [RelayCommand]
    private void Annulla() => Chiudi?.Invoke(this, false);

    private void Mostra(string testo, bool errore)
    {
        Messaggio = testo;
        ColoreMessaggio = errore ? Colori.Rosso : Colori.TestoSecondario;
    }
}
