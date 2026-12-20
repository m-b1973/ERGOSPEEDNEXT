using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Reports;

namespace ErgoSpeed.App.ViewModels;

public sealed record GraficoGuida(string Titolo, ImageSource Immagine);

public sealed record GruppoGuida(string Nome, IReadOnlyList<GraficoGuida> Grafici, IReadOnlyList<DefinizioneMetrica> Metriche);

public sealed partial class GuidaViewModel : ObservableObject
{
    [ObservableProperty] private string _ricerca = "";
    [ObservableProperty] private string _messaggio = "";
    [ObservableProperty] private Brush _coloreMessaggio = Colori.TestoSecondario;

    public ObservableCollection<GruppoGuida> Gruppi { get; } = [];

    public GuidaViewModel() => Filtra();

    partial void OnRicercaChanged(string value) => Filtra();

    private IReadOnlyList<DefinizioneMetrica> Trovate => CatalogoMetriche.Cerca(Ricerca).ToList();

    private void Filtra()
    {
        var trovate = Trovate;
        var figure = FigureGuida.PerGruppo(trovate);
        Gruppi.Clear();
        foreach (var g in trovate.GroupBy(m => m.Gruppo).OrderBy(g => g.Key))
            Gruppi.Add(new GruppoGuida(CatalogoMetriche.NomeGruppo(g.Key), figure[g.Key].Select(Grafico).ToList(), g.ToList()));
        Messaggio = Gruppi.Count == 0 ? "Nessuna metrica corrisponde alla ricerca." : "";
    }

    /// <summary>Immagini già decodificate: la ricerca ricostruisce l'elenco a ogni lettera.</summary>
    private static readonly Dictionary<string, GraficoGuida> Decodificati = [];

    private static GraficoGuida Grafico(FiguraGuida f)
    {
        if (Decodificati.TryGetValue(f.Nome, out var grafico)) return grafico;
        var immagine = BitmapFrame.Create(new MemoryStream(f.Png), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        immagine.Freeze();
        return Decodificati[f.Nome] = new GraficoGuida(f.Titolo, immagine);
    }

    [RelayCommand]
    private void SalvaPdf()
    {
        var metriche = Trovate;
        var esito = Esportazione.Salva("Guida alle metriche", Esportazione.FiltroPdf, "Guida alle metriche.pdf",
            percorso => PdfGuida.Salva(metriche, percorso), apri: true);
        if (esito is { } e) { Messaggio = e.Testo; ColoreMessaggio = e.Errore ? Colori.Rosso : Colori.TestoSecondario; }
    }
}
