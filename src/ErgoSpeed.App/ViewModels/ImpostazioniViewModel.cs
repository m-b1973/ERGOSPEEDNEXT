using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Data;
using ErgoSpeed.Live;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace ErgoSpeed.App.ViewModels;

public sealed record OpzioneMetrica(MetricaPrincipale Valore, string Nome);

public sealed partial class ImpostazioniViewModel : ObservableObject, ISezioneAttivabile
{
    private readonly Servizi _servizi;

    [ObservableProperty] private OpzioneMetrica _metrica;
    [ObservableProperty] private string _sogliaPercentuale = "";
    [ObservableProperty] private string _r2MinimoTesto = "";
    [ObservableProperty] private string _tolleranzaProfonditaTesto = "";
    [ObservableProperty] private bool _segnaleAcustico;
    [ObservableProperty] private string _fileSimulatore = "";
    [ObservableProperty] private string _durataMinimaTesto = "";
    [ObservableProperty] private string _sogliaVelocitaTesto = "";
    [ObservableProperty] private string _fermoTesto = "";

    [ObservableProperty] private Esercizio? _esercizioSelezionato;
    [ObservableProperty] private string _nomeEsercizio = "";
    [ObservableProperty] private bool _concentricaVersoAlto = true;
    [ObservableProperty] private bool _iniziaConEccentrica = true;
    [ObservableProperty] private string _quotaTesto = "";
    [ObservableProperty] private string _mvtTesto = "";
    [ObservableProperty] private string _ampiezzaTesto = "";
    [ObservableProperty] private string _sogliaEsercizioTesto = "";

    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio;

    public ImpostazioniViewModel(Servizi servizi)
    {
        _servizi = servizi;
        _coloreMessaggio = Colori.TestoSecondario;
        _metrica = Metriche[0];
        Attivata();
    }

    public IReadOnlyList<OpzioneMetrica> Metriche { get; } =
    [
        new(MetricaPrincipale.Mpv, "MPV – velocità media propulsiva"),
        new(MetricaPrincipale.VelocitaMedia, "Velocità media concentrica"),
    ];

    public ObservableCollection<Esercizio> Esercizi { get; } = [];
    public string SensoreInUso => _servizi.FileSimulatore is { } f ? $"Simulatore: {f}" : "Sensore USB ErgoSpeed";
    public string CartellaDati => Archivio.CartellaPredefinita;

    public void Attivata()
    {
        try
        {
            var p = _servizi.Archivio.LeggiPreferenze();
            Metrica = Metriche.Single(m => m.Valore == p.Metrica);
            SogliaPercentuale = Formato.Num(p.SogliaPerdita * 100, "0.#");
            R2MinimoTesto = Formato.Num(p.R2Minimo, "0.00");
            TolleranzaProfonditaTesto = Formato.Num(p.ToleranzaProfonditaMm, "0");
            SegnaleAcustico = p.SegnaleAcustico;
            FileSimulatore = p.SimulatoreFile ?? "";
            CartellaDeiVideo = _servizi.Archivio.LeggiCartellaVideo();
            var r = _servizi.Archivio.LeggiRilevamento();
            DurataMinimaTesto = Formato.Num(r.DurataMinimaS, "0.###");
            SogliaVelocitaTesto = Formato.Num(r.SogliaVelocitaMs, "0.###");
            FermoTesto = Formato.Num(r.FermoFineFaseS, "0.###");
            CaricaEsercizi(EsercizioSelezionato?.Id);
        }
        catch (SqliteException e)
        {
            Mostra($"Archivio non disponibile: {e.Message}", errore: true);
        }
    }

    partial void OnEsercizioSelezionatoChanged(Esercizio? value)
    {
        if (value is null) return;
        NomeEsercizio = value.Nome;
        ConcentricaVersoAlto = value.ConcentricaVersoAlto;
        IniziaConEccentrica = value.IniziaConEccentrica;
        QuotaTesto = Formato.Num(value.QuotaMassaCorporea * 100, "0.#");
        MvtTesto = Formato.Num(value.MvtMs, "0.00");
        AmpiezzaTesto = Formato.Num(value.AmpiezzaMinimaMm, "0");
        SogliaEsercizioTesto = value.SogliaPerdita is { } s ? Formato.Num(s * 100, "0.#") : "";
    }

    [RelayCommand]
    private void Salva()
    {
        if (!Numeri.ProvaLeggi(SogliaPercentuale, out double percentuale) || percentuale < 1 || percentuale > 99)
        {
            Mostra("Soglia di perdita non valida: inserire un valore tra 1 e 99 (%).", errore: true);
            return;
        }
        if (!Numeri.ProvaLeggi(R2MinimoTesto, out double r2Minimo))
        {
            Mostra("R² minimo dei profili: scrivi un numero tra 0,50 e 0,99, ad esempio 0,90.", errore: true);
            return;
        }
        if (!Numeri.ProvaLeggi(TolleranzaProfonditaTesto, out double tolleranza))
        {
            Mostra("Tolleranza di profondità: scrivi i millimetri, ad esempio 30.", errore: true);
            return;
        }
        if (!Numeri.ProvaLeggi(DurataMinimaTesto, out double durata) || !Numeri.ProvaLeggi(SogliaVelocitaTesto, out double velocita)
            || !Numeri.ProvaLeggi(FermoTesto, out double fermo))
        {
            Mostra("Soglie di rilevamento: scrivi dei numeri, ad esempio 0,15.", errore: true);
            return;
        }
        string? file = string.IsNullOrWhiteSpace(FileSimulatore) ? null : FileSimulatore.Trim();
        if (file is not null && !File.Exists(file))
        {
            Mostra($"Il file del simulatore non esiste: {file}", errore: true);
            return;
        }
        try
        {
            var rilevamento = new ImpostazioniRilevamento(durata, velocita, fermo);
            var prima = _servizi.Archivio.LeggiPreferenze();
            // prima il rilevamento, che controlla i suoi valori: se sono sbagliati non si scrive niente
            _servizi.Archivio.SalvaRilevamento(rilevamento);
            _servizi.Archivio.SalvaPreferenze(new Preferenze(Metrica.Valore, percentuale / 100, SegnaleAcustico, file, r2Minimo, tolleranza));
            Mostra(prima.SimulatoreFile == file
                ? "Impostazioni salvate: valgono dalla prossima serie."
                : "Impostazioni salvate. Il cambio di sensore vale dal prossimo avvio del programma.", errore: false);
        }
        catch (Exception e) when (e is ArgumentException or SqliteException)
        {
            Mostra(e.Message, errore: true);
        }
    }

    [RelayCommand]
    private void NuovoEsercizio()
    {
        EsercizioSelezionato = null;
        NomeEsercizio = "";
        ConcentricaVersoAlto = true;
        IniziaConEccentrica = true;
        QuotaTesto = "100";
        MvtTesto = "0,30";
        AmpiezzaTesto = "100";
        SogliaEsercizioTesto = "";
        Mostra("Compila i dati del nuovo esercizio e premi Salva esercizio.", errore: false);
    }

    [RelayCommand]
    private void SalvaEsercizio()
    {
        if (!Numeri.ProvaLeggi(QuotaTesto, out double quota) || !Numeri.ProvaLeggi(MvtTesto, out double mvt)
            || !Numeri.ProvaLeggi(AmpiezzaTesto, out double ampiezza))
        {
            Mostra("Quota, MVT e spostamento minimo devono essere numeri.", errore: true);
            return;
        }
        double? soglia = null;
        if (!string.IsNullOrWhiteSpace(SogliaEsercizioTesto))
        {
            if (!Numeri.ProvaLeggi(SogliaEsercizioTesto, out double s))
            {
                Mostra("Soglia dell'esercizio non valida: scrivi un numero in % oppure lasciala vuota.", errore: true);
                return;
            }
            soglia = s / 100;
        }
        try
        {
            var esercizio = new Esercizio(EsercizioSelezionato?.Id ?? 0, NomeEsercizio, ConcentricaVersoAlto, IniziaConEccentrica,
                quota / 100, mvt, ampiezza, soglia);
            long id = esercizio.Id;
            if (EsercizioSelezionato is null) id = _servizi.Archivio.CreaEsercizio(esercizio);
            else _servizi.Archivio.AggiornaEsercizio(esercizio);
            CaricaEsercizi(id);
            Mostra($"Esercizio {esercizio.Nome.Trim()} salvato: vale dalla prossima serie.", errore: false);
        }
        catch (Exception e) when (e is ArgumentException or SqliteException)
        {
            Mostra(e.Message, errore: true);
        }
    }

    [RelayCommand]
    private void CreaBackup()
    {
        try
        {
            string file = Backup.Crea(_servizi.Archivio, DateTime.Now);
            _servizi.Log.Scrivi($"Backup manuale: {file}");
            Mostra($"Backup creato: {file}", errore: false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SqliteException)
        {
            Mostra($"Backup non riuscito: {e.Message}", errore: true);
        }
    }

    [RelayCommand]
    private void ApriCartellaBackup() => ApriCartella(Backup.Cartella(_servizi.Archivio));

    [RelayCommand]
    private void ApriCartellaDati() => ApriCartella(CartellaDati);

    [ObservableProperty] private string _cartellaDeiVideo = "";

    [RelayCommand]
    private void CambiaCartellaVideo()
    {
        var dialogo = new OpenFolderDialog { Title = "Cartella dove tenere i video delle serie" };
        if (Directory.Exists(CartellaDeiVideo)) dialogo.InitialDirectory = CartellaDeiVideo;
        if (dialogo.ShowDialog() != true) return;
        try
        {
            _servizi.Archivio.ScriviCartellaVideo(dialogo.FolderName);
            CartellaDeiVideo = dialogo.FolderName;
            Mostra("Cartella dei video cambiata.", errore: false);
        }
        catch (Exception e) when (e is ArgumentException or SqliteException)
        {
            Mostra($"Cartella dei video non cambiata: {e.Message}", errore: true);
        }
    }

    [RelayCommand]
    private void ApriCartellaVideo()
    {
        try
        {
            ApriCartella(CartellaDeiVideo);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Mostra($"Cartella dei video non disponibile: {e.Message}", errore: true);
        }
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

    private void CaricaEsercizi(long? selezionato)
    {
        Esercizi.Clear();
        foreach (var e in _servizi.Archivio.Esercizi()) Esercizi.Add(e);
        EsercizioSelezionato = Esercizi.FirstOrDefault(e => e.Id == selezionato) ?? Esercizi.FirstOrDefault();
    }

    private static void ApriCartella(string cartella) => Esportazione.ApriCartella(cartella);

    private void Mostra(string testo, bool errore)
    {
        Messaggio = testo;
        ColoreMessaggio = errore ? Colori.Rosso : Colori.TestoSecondario;
    }
}
