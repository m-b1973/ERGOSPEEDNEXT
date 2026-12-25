using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ErgoSpeed.Reports;
using Microsoft.Data.Sqlite;

namespace ErgoSpeed.App.ViewModels;

/// <summary>Una colonna della tabella che si può mostrare, nascondere o spostare.</summary>
public sealed partial class ColonnaVisibile(string id, string nome, bool visibile) : ObservableObject
{
    public string Id => id;
    public string Nome => nome;
    [ObservableProperty] private bool _visibile = visibile;

    /// <summary>Vero mentre la riga del menu viene trascinata.</summary>
    [ObservableProperty] private bool _trascinata;
}

/// <summary>
/// Quali colonne mostrare nella tabella delle ripetizioni e in che ordine. Allenamento e Storico ne hanno una ciascuno,
/// ricordata a parte.
/// </summary>
public sealed partial class SceltaColonne : ObservableObject
{
    private readonly string _chiave;
    private readonly Action<string, string> _salva;
    private readonly IReadOnlySet<string> _visibiliIniziali;
    private readonly IReadOnlyList<string> _ordineIniziale;
    private bool _ripristino;

    /// <param name="predefinite">Voci di partenza, nel loro ordine; null = quelle di Allenamento.</param>
    public SceltaColonne(string chiave, Func<string, string?> leggi, Action<string, string> salva, IReadOnlyList<string>? predefinite = null)
    {
        _visibiliIniziali = predefinite?.ToHashSet() ?? ColonneAllenamento.Predefinite;
        _ordineIniziale = (predefinite ?? []).Union(ColonneAllenamento.Scelte.Select(m => m.Id)).ToList();
        _chiave = chiave;
        _salva = salva;
        string? scelte = null, ordine = null;
        try
        {
            scelte = leggi(chiave);
            ordine = leggi(ChiaveOrdine);
        }
        catch (SqliteException)
        {
            // restano le colonne di partenza
        }
        var visibili = ColonneAllenamento.Leggi(scelte ?? ColonneAllenamento.Scrivi(_visibiliIniziali));
        foreach (var m in ColonneAllenamento.LeggiOrdine(ordine ?? ColonneAllenamento.ScriviOrdine(_ordineIniziale)))
        {
            var voce = new ColonnaVisibile(m.Id, m.Intestazione, visibili.Contains(m.Id));
            voce.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ColonnaVisibile.Visibile) && !_ripristino) SalvaVisibili();
            };
            Voci.Add(voce);
        }
    }

    private string ChiaveOrdine => _chiave + ".Ordine";

    /// <summary>Tutte le colonne, anche quelle nascoste, nell'ordine della tabella.</summary>
    public ObservableCollection<ColonnaVisibile> Voci { get; } = [];

    public IReadOnlySet<string> Visibili => Voci.Where(c => c.Visibile).Select(c => c.Id).ToHashSet();

    public IReadOnlyList<string> Ordine => Voci.Select(c => c.Id).ToList();

    public event EventHandler? Cambiate;

    /// <summary>Fine di un trascinamento nel menu, che ha già spostato le voci: la tabella si aggiorna e l'ordine si salva.</summary>
    public void ConfermaOrdine()
    {
        Cambiate?.Invoke(this, EventArgs.Empty);
        _salva(ChiaveOrdine, ColonneAllenamento.ScriviOrdine(Ordine));
    }

    /// <summary>Nuovo ordine deciso trascinando le intestazioni della tabella.</summary>
    public void Riordina(IReadOnlyList<string> ordine)
    {
        Disponi(ordine);
        ConfermaOrdine();
    }

    [RelayCommand]
    private void Ripristina()
    {
        _ripristino = true;
        foreach (var c in Voci) c.Visibile = _visibiliIniziali.Contains(c.Id);
        _ripristino = false;
        Disponi(_ordineIniziale);
        SalvaVisibili();
        ConfermaOrdine();
    }

    private void Disponi(IReadOnlyList<string> ordine)
    {
        for (int i = 0; i < ordine.Count; i++)
        {
            int da = Voci.IndexOf(Voci.First(c => c.Id == ordine[i]));
            if (da != i) Voci.Move(da, i);
        }
    }

    private void SalvaVisibili()
    {
        Cambiate?.Invoke(this, EventArgs.Empty);
        _salva(_chiave, ColonneAllenamento.Scrivi(Visibili));
    }
}
