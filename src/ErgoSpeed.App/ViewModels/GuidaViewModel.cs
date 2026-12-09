using System.Collections.ObjectModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Reports;

namespace ErgoSpeed.App.ViewModels;

public sealed record GruppoGuida(string Nome, IReadOnlyList<DefinizioneMetrica> Metriche);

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
        Gruppi.Clear();
        foreach (var g in Trovate.GroupBy(m => m.Gruppo).OrderBy(g => g.Key))
            Gruppi.Add(new GruppoGuida(CatalogoMetriche.NomeGruppo(g.Key), g.ToList()));
        Messaggio = Gruppi.Count == 0 ? "Nessuna metrica corrisponde alla ricerca." : "";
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
