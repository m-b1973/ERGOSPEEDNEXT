using System.IO;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using ErgoSpeed.Device;
using ErgoSpeed.Device.Usb;

namespace ErgoSpeed.App.ViewModels;

public sealed record Sezione(string Nome, object Contenuto);

public sealed partial class MainViewModel : ObservableObject
{
    private readonly Servizi _servizi;

    [ObservableProperty]
    private Sezione _sezioneSelezionata;

    [ObservableProperty]
    private string _testoStato = "";

    [ObservableProperty]
    private Brush _coloreStato = Brushes.Gray;

    public MainViewModel(Servizi servizi)
    {
        _servizi = servizi;
        Live = new LiveViewModel(servizi);
        Impostazioni = new ImpostazioniViewModel(servizi);
        Sezioni =
        [
            new Sezione("Allenamento", Live),
            new Sezione("Atleti", new SegnapostoViewModel("Atleti",
                "Archivio atleti con scheda, massa corporea e andamento: arriva con il prossimo aggiornamento. " +
                "Intanto gli atleti si creano dalla schermata Allenamento.")),
            new Sezione("Profili", new SegnapostoViewModel("Profili",
                "Profili carico-velocità e forza-velocità, 1RM stimato e zone: arrivano con il prossimo aggiornamento.")),
            new Sezione("Storico e report", new SegnapostoViewModel("Storico e report",
                "Sessioni salvate, confronti, report PDF ed Excel, importazione dei vecchi CSV: arrivano con il " +
                "prossimo aggiornamento. Le serie di oggi sono già salvate nel database.")),
            new Sezione("Impostazioni", Impostazioni),
        ];
        _sezioneSelezionata = Sezioni[0];
        servizi.Sensore.StatoCambiato += (_, stato) => Application.Current.Dispatcher.InvokeAsync(() => AggiornaStato(stato));
        AggiornaStato(servizi.Sensore.Stato);
    }

    public IReadOnlyList<Sezione> Sezioni { get; }
    public LiveViewModel Live { get; }
    public ImpostazioniViewModel Impostazioni { get; }

    private void AggiornaStato(StatoSensore stato)
    {
        string prefisso = _servizi.FileSimulatore is { } f ? $"Simulatore ({Path.GetFileName(f)}): " : "";
        string scheda = _servizi.Sensore is SensoreUsb { TipoScheda: { } tipo } ? $" (scheda tipo {tipo})" : "";
        (TestoStato, ColoreStato) = stato switch
        {
            StatoSensore.Collegato => (prefisso + "Sensore collegato" + scheda, Colori.Verde),
            StatoSensore.Acquisizione => (prefisso + "Acquisizione in corso", Colori.Accento),
            StatoSensore.Errore => (prefisso + "Errore del sensore", Colori.Rosso),
            _ => (prefisso + "Sensore non collegato – ricerca in corso…", Colori.Rosso),
        };
    }
}
