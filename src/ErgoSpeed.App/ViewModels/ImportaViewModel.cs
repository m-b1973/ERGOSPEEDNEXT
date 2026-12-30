using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Analysis.Formati;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.App.ViewModels;

public sealed partial class ImportaViewModel : ObservableObject
{
    private static readonly string[] FormatiData = ["dd/MM/yyyy HH:mm", "d/M/yyyy H:mm", "dd/MM/yyyy", "d/M/yyyy"];
    private static readonly CultureInfo Italiano = CultureInfo.GetCultureInfo("it-IT");

    private readonly Servizi _servizi;

    [ObservableProperty] private Atleta? _atletaSelezionato;
    [ObservableProperty] private Esercizio? _esercizioSelezionato;
    [ObservableProperty] private string _massaTesto = "";
    [ObservableProperty] private string _caricoTesto = "";
    [ObservableProperty] private string _dataOraTesto = "";
    [ObservableProperty] private bool _ancheSeGiaImportato;
    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio;

    public ImportaViewModel(Servizi servizi, string percorso)
    {
        _servizi = servizi;
        _coloreMessaggio = Colori.TestoSecondario;
        Percorso = percorso;
        foreach (var a in servizi.Archivio.Atleti()) Atleti.Add(a);
        Esercizi = servizi.Archivio.Esercizi();
        DateTime? data = null;
        try
        {
            Tipo = FormatoRiepilogo.Riconosci(percorso);
            if (Tipo == TipoFileVecchio.Riepilogo)
            {
                var riepilogo = FormatoRiepilogo.LeggiFile(percorso);
                data = riepilogo.DataOra;
                var prima = riepilogo.Righe[0];
                _esercizioSelezionato = Esercizi.OrderBy(e => e.Id).FirstOrDefault(e =>
                    e.Nome.StartsWith(prima.Esercizio, StringComparison.CurrentCultureIgnoreCase));
                string carichi = string.Join(", ", riepilogo.Righe.Select(r => r.CaricoKg).Distinct()
                    .Select(c => Formato.Num(c, "0.#")));
                Descrizione = $"Riepilogo del vecchio programma: atleta «{prima.Nome}», esercizio «{prima.Esercizio}», " +
                              $"{riepilogo.Righe.Count} ripetizioni, carichi {carichi} kg. Le misure si importano come sono " +
                              "(velocità media, senza MPV né fase propulsiva) e restano marcate come importate.";
            }
            else if (Tipo == TipoFileVecchio.Grezzo)
            {
                data = Importazione.DataDalNome(percorso);
                Descrizione = "Registrazione grezza del vecchio programma: le ripetizioni vengono ricalcolate con il nuovo " +
                              "algoritmo. Indica esercizio e carico.";
            }
            else
            {
                Descrizione = "Il file non è né una registrazione né un riepilogo del vecchio ErgoSpeed: non si può importare.";
            }
            data ??= File.GetLastWriteTime(percorso);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException)
        {
            Tipo = TipoFileVecchio.Sconosciuto;
            Descrizione = $"Il file non si può leggere: {e.Message}";
        }
        _dataOraTesto = data?.ToString("dd/MM/yyyy HH:mm", Italiano) ?? "";
        _esercizioSelezionato ??= Esercizi.MinBy(e => e.Id);
        try
        {
            // anche una copia dello stesso file in un'altra cartella risulta già importata
            GiaImportato = Tipo != TipoFileVecchio.Sconosciuto && new Importazione(servizi.Archivio).GiaImportato(percorso);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Tipo = TipoFileVecchio.Sconosciuto;
            Descrizione = $"Il file non si può leggere: {e.Message}";
        }
    }

    public string Percorso { get; }
    public string NomeFile => Path.GetFileName(Percorso);
    public TipoFileVecchio Tipo { get; }
    public string Descrizione { get; } = "";
    public bool Importabile => Tipo != TipoFileVecchio.Sconosciuto;
    public bool CaricoVisibile => Tipo == TipoFileVecchio.Grezzo;
    public bool GiaImportato { get; }
    public ObservableCollection<Atleta> Atleti { get; } = [];
    public IReadOnlyList<Esercizio> Esercizi { get; }
    public EsitoImportazione? Esito { get; private set; }

    /// <summary>true = importazione riuscita, la finestra si chiude.</summary>
    public event EventHandler<bool>? Chiudi;

    partial void OnAtletaSelezionatoChanged(Atleta? value)
    {
        try
        {
            if (value is not null && _servizi.Archivio.UltimaMassaCorporea(value.Id) is { } kg)
                MassaTesto = Formato.Num(kg, "0.#");
        }
        catch (SqliteException e)
        {
            Errore($"Archivio non disponibile: {e.Message}");
        }
    }

    [RelayCommand]
    private void Importa()
    {
        if (!Importabile) return;
        if (AtletaSelezionato is not { } atleta)
        {
            Errore("Scegli l'atleta a cui appartiene il file.");
            return;
        }
        if (EsercizioSelezionato is not { } esercizio)
        {
            Errore("Scegli l'esercizio.");
            return;
        }
        if (!Numeri.ProvaLeggi(MassaTesto, out double massa))
        {
            Errore("Inserisci la massa corporea in kg, ad esempio 78,5.");
            return;
        }
        double carico = 0;
        if (CaricoVisibile && !Numeri.ProvaLeggi(CaricoTesto, out carico))
        {
            Errore("Inserisci il carico in kg (0 se a corpo libero).");
            return;
        }
        if (!DateTime.TryParseExact(DataOraTesto.Trim(), FormatiData, Italiano, DateTimeStyles.None, out var dataOra))
        {
            Errore("Data non valida: scrivila come 02/11/2024 13:14.");
            return;
        }
        if (GiaImportato && !AncheSeGiaImportato)
        {
            Errore("Questo file è già stato importato: spunta la casella per importarlo di nuovo.");
            return;
        }
        try
        {
            var importazione = new Importazione(_servizi.Archivio);
            var preferenze = _servizi.Archivio.LeggiPreferenze();
            Esito = Tipo == TipoFileVecchio.Grezzo
                ? importazione.ImportaGrezzo(Percorso, atleta, massa, esercizio, carico, dataOra, preferenze, AncheSeGiaImportato)
                : importazione.ImportaRiepilogo(Percorso, atleta, massa, esercizio, dataOra, preferenze, AncheSeGiaImportato);
            Messaggio = $"Importate da {NomeFile}: {Esito.Serie.Count} serie con {Esito.Ripetizioni} ripetizioni.";
            Chiudi?.Invoke(this, true);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or FormatException or IOException
                                      or UnauthorizedAccessException or SqliteException)
        {
            Errore(e.Message);
        }
    }

    [RelayCommand]
    private void Annulla() => Chiudi?.Invoke(this, false);

    private void Errore(string testo)
    {
        Messaggio = testo;
        ColoreMessaggio = Colori.Rosso;
    }
}
