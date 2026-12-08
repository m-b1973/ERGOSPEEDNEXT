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
            new Sezione("Atleti", new AtletiViewModel(servizi)),
            new Sezione("Profili", new SegnapostoViewModel("Profili",
                "Profili carico-velocità e forza-velocità, 1RM stimato e zone: arrivano con il prossimo aggiornamento.")),
            new Sezione("Storico e report", new StoricoViewModel(servizi)),
            new Sezione("Impostazioni", Impostazioni),
        ];
        _sezioneSelezionata = Sezioni[0];
        servizi.Sensore.StatoCambiato += (_, stato) => Application.Current.Dispatcher.InvokeAsync(() => AggiornaStato(stato));
        AggiornaStato(servizi.Sensore.Stato);
    }

    public IReadOnlyList<Sezione> Sezioni { get; }
    public LiveViewModel Live { get; }
    public ImpostazioniViewModel Impostazioni { get; }

    partial void OnSezioneSelezionataChanged(Sezione value)
    {
        if (value.Contenuto is ISezioneAttivabile sezione) sezione.Attivata();
    }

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
