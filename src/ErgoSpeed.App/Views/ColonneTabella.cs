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

    /// <summary>Nell'ordine della scelta: prima le fondamentali; V media accanto all'MPV, se ne vede una sola.</summary>
    public ColonneTabella(DataGrid tabella)
    {
        foreach (var m in ColonneAllenamento.Scelte.SelectMany(m => m.Id == "mpv"
                     ? new[] { m, CatalogoMetriche.DiRipetizione.Single(x => x.Id == "v_media") } : [m]))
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
    }

    public void Aggiorna(IReadOnlySet<string> scelte, MetricaPrincipale principale)
    {
        foreach (var (colonna, metrica) in _colonne)
            colonna.Visibility = ColonneAllenamento.Visibile(metrica, scelte) && CatalogoMetriche.Mostrata(metrica, principale)
                ? Visibility.Visible : Visibility.Collapsed;
    }
}
