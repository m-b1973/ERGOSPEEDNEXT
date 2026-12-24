using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Reports;

namespace ErgoSpeed.App.Views;

/// <summary>Colonne delle metriche di una tabella delle ripetizioni, uguali in Allenamento e nello Storico.</summary>
internal sealed class ColonneTabella
{
    private readonly List<(DataGridColumn Colonna, DefinizioneMetrica Metrica)> _colonne = [];

    private readonly DataGrid _tabella;

    /// <param name="riordinate">Riceve gli Id nel nuovo ordine quando si trascina un'intestazione.</param>
    public ColonneTabella(DataGrid tabella, Action<IReadOnlyList<string>> riordinate)
    {
        _tabella = tabella;
        tabella.Columns[0].CanUserReorder = false; // il numero della ripetizione resta il primo
        foreach (var m in ColonneAllenamento.Scelte)
        {
            var colonna = new DataGridTextColumn
            {
                Header = m.Intestazione,
                HeaderTemplate = (DataTemplate)tabella.FindResource("IntestazioneACapo"),
                Binding = new Binding($"Testi[{m.Id}]"),
            };
            tabella.Columns.Add(colonna);
            _colonne.Add((colonna, m));
        }
        tabella.ColumnReordered += (_, _) =>
            riordinate(_colonne.OrderBy(c => c.Colonna.DisplayIndex).Select(c => c.Metrica.Id).ToList());
    }

    public void Aggiorna(IReadOnlySet<string> scelte, IReadOnlyList<string> ordine, MetricaPrincipale principale)
    {
        _tabella.Columns[0].DisplayIndex = 0;
        for (int i = 0; i < ordine.Count; i++)
            _colonne.First(c => c.Metrica.Id == ordine[i]).Colonna.DisplayIndex = i + 1;
        foreach (var (colonna, metrica) in _colonne)
            colonna.Visibility = ColonneAllenamento.Visibile(metrica, scelte) && CatalogoMetriche.Mostrata(metrica, principale)
                ? Visibility.Visible : Visibility.Collapsed;
    }
}
