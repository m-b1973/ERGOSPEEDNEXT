using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using Microsoft.Win32;

namespace ErgoSpeed.App.ViewModels;

public sealed record OpzioneMetrica(MetricaPrincipale Valore, string Nome);

public sealed partial class ImpostazioniViewModel : ObservableObject
{
    private readonly Servizi _servizi;

    [ObservableProperty] private OpzioneMetrica _metrica;
    [ObservableProperty] private string _sogliaPercentuale = "";
    [ObservableProperty] private bool _segnaleAcustico;
    [ObservableProperty] private string _fileSimulatore = "";
    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio;

    public ImpostazioniViewModel(Servizi servizi)
    {
        _servizi = servizi;
        _coloreMessaggio = Colori.TestoSecondario;
        var p = servizi.Archivio.LeggiPreferenze();
        _metrica = Metriche.Single(m => m.Valore == p.Metrica);
        _sogliaPercentuale = (p.SogliaPerdita * 100).ToString("0.#", CultureInfo.CurrentCulture);
        _segnaleAcustico = p.SegnaleAcustico;
        _fileSimulatore = p.SimulatoreFile ?? "";
    }

    public IReadOnlyList<OpzioneMetrica> Metriche { get; } =
    [
        new(MetricaPrincipale.Mpv, "MPV – velocità media propulsiva"),
        new(MetricaPrincipale.VelocitaMedia, "Velocità media concentrica"),
    ];

    public string SensoreInUso => _servizi.FileSimulatore is { } f ? $"Simulatore: {f}" : "Sensore USB ErgoSpeed";
    public string CartellaDati => Archivio.CartellaPredefinita;

    [RelayCommand]
    private void Salva()
    {
        if (!Numeri.ProvaLeggi(SogliaPercentuale, out double percentuale) || percentuale < 1 || percentuale > 99)
        {
            Mostra("Soglia di perdita non valida: inserire un valore tra 1 e 99 (%).", errore: true);
            return;
        }
        string? file = string.IsNullOrWhiteSpace(FileSimulatore) ? null : FileSimulatore.Trim();
        if (file is not null && !File.Exists(file))
        {
            Mostra($"Il file del simulatore non esiste: {file}", errore: true);
            return;
        }
        var prima = _servizi.Archivio.LeggiPreferenze();
        _servizi.Archivio.SalvaPreferenze(new Preferenze(Metrica.Valore, percentuale / 100, SegnaleAcustico, file));
        Mostra(prima.SimulatoreFile == file
            ? "Impostazioni salvate: valgono dalla prossima serie."
            : "Impostazioni salvate. Il cambio di sensore vale dal prossimo avvio del programma.", errore: false);
    }

    [RelayCommand]
    private void SfogliaSimulatore()
    {
        var dialogo = new OpenFileDialog
        {
            Title = "Registrazione da usare come simulatore",
            Filter = "Registrazioni ErgoSpeed (*.csv)|*.csv|Tutti i file (*.*)|*.*",
        };
        if (dialogo.ShowDialog() == true) FileSimulatore = dialogo.FileName;
    }

    [RelayCommand]
    private void ApriCartellaDati()
    {
        Directory.CreateDirectory(CartellaDati);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{CartellaDati}\"") { UseShellExecute = true });
    }

    private void Mostra(string testo, bool errore)
    {
        Messaggio = testo;
        ColoreMessaggio = errore ? Colori.Rosso : Colori.TestoSecondario;
    }
}
