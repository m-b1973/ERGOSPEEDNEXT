using System.Windows.Input;
using ScottPlot.WPF;

namespace ErgoSpeed.App.Views;

/// <summary>Collegamento tra tabella delle ripetizioni e grafici: evidenza della ripetizione scelta e clic sui grafici.</summary>
internal static class InterazioneGrafici
{
    private static readonly ScottPlot.Color Evidenza = ScottPlot.Color.FromHex("#FFFFFF").WithAlpha(45);

    /// <summary>Toglie la misura dei tempi di disegno che ScottPlot mostra con il doppio clic.</summary>
    public static void Prepara(WpfPlot grafico, bool spostabile)
    {
        grafico.UserInputProcessor.DoubleLeftClickBenchmark(false);
        if (!spostabile) grafico.UserInputProcessor.Disable();
    }

    /// <summary>Fascia chiara verticale da "da" ad "a" (sull'asse orizzontale), sotto i dati se aggiunta per prima.</summary>
    public static void Evidenzia(ScottPlot.Plot plot, double da, double a)
    {
        var fascia = plot.Add.HorizontalSpan(da, a);
        fascia.FillColor = Evidenza;
        fascia.LineColor = ScottPlot.Colors.Transparent;
    }

    /// <summary>Coordinata orizzontale del punto cliccato.</summary>
    public static double XCliccato(WpfPlot grafico, MouseEventArgs e) =>
        grafico.Plot.GetCoordinates(grafico.GetPlotPixelPosition(e)).X;
}
