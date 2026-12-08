using System.Globalization;
using System.Windows;
using ErgoSpeed.App.ViewModels;
using ErgoSpeed.Live;

namespace ErgoSpeed.App.Views;

public partial class ConfrontoWindow : Window
{
    private static readonly ScottPlot.Color Accento = ScottPlot.Color.FromHex("#2D9CDB");
    private static readonly ScottPlot.Color Arancione = ScottPlot.Color.FromHex("#F2994A");

    public ConfrontoWindow(ConfrontoViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        var plot = Grafico.Plot;
        plot.FigureBackground.Color = ScottPlot.Color.FromHex("#1F2227");
        plot.DataBackground.Color = ScottPlot.Color.FromHex("#15171A");
        plot.Axes.Color(ScottPlot.Color.FromHex("#9AA0A6"));
        plot.Grid.MajorLineColor = ScottPlot.Color.FromHex("#2C3036");
        plot.Legend.BackgroundColor = ScottPlot.Color.FromHex("#1F2227");
        plot.Legend.FontColor = ScottPlot.Color.FromHex("#E8EAED");
        plot.Legend.OutlineColor = ScottPlot.Color.FromHex("#5F6368");
        plot.Title("Velocità migliore per carico");
        plot.XLabel("Carico (kg)");
        plot.YLabel("m/s");
        vm.ConfrontoAggiornato += (_, esito) => Disegna(esito);
        Disegna(vm.Esito);
    }

    private void Disegna(EsitoConfronto? esito)
    {
        var plot = Grafico.Plot;
        plot.Clear();
        if (esito is { Righe.Count: > 0 })
        {
            Serie(plot, esito.Righe.Where(r => double.IsFinite(r.MiglioreA)).Select(r => (r.CaricoKg, r.MiglioreA)).ToList(),
                Accento, $"A {esito.A.DataOra.ToString("dd/MM/yyyy", CultureInfo.CurrentCulture)}");
            Serie(plot, esito.Righe.Where(r => double.IsFinite(r.MiglioreB)).Select(r => (r.CaricoKg, r.MiglioreB)).ToList(),
                Arancione, $"B {esito.B.DataOra.ToString("dd/MM/yyyy", CultureInfo.CurrentCulture)}");
            plot.Axes.AutoScale();
            plot.ShowLegend();
        }
        Grafico.Refresh();
    }

    private static void Serie(ScottPlot.Plot plot, List<(double Carico, double Velocita)> punti, ScottPlot.Color colore,
        string etichetta)
    {
        if (punti.Count == 0) return;
        var linea = plot.Add.Scatter(punti.Select(p => p.Carico).ToArray(), punti.Select(p => p.Velocita).ToArray());
        linea.Color = colore;
        linea.LineWidth = 2;
        linea.MarkerSize = 10;
        linea.LegendText = etichetta;
    }

    private void Chiudi_Click(object sender, RoutedEventArgs e) => Close();
}
