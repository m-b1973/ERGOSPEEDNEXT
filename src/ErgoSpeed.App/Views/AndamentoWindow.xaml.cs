using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using ErgoSpeed.App.ViewModels;
using ErgoSpeed.Live;

namespace ErgoSpeed.App.Views;

/// <summary>Andamento di una misura tra più sessioni: una linea per carico, dalla sessione più vecchia alla più recente.</summary>
public partial class AndamentoWindow : Window
{
    /// <summary>Colori dei carichi, verificati sullo sfondo scuro anche per chi non distingue bene i colori.</summary>
    private static readonly ScottPlot.Color[] Colori =
        new[] { "#338CED", "#E76624", "#00A888", "#D28E05", "#E24D8B", "#0AAC23", "#9887EF", "#EB6263" }
            .Select(c => ScottPlot.Color.FromHex(c)).ToArray();

    private static readonly ScottPlot.Color Testo = ScottPlot.Color.FromHex("#E8EAED");

    private readonly AndamentoViewModel _vm;
    private readonly Dictionary<double, ScottPlot.Color> _coloreDelCarico = [];
    private readonly List<(double X, double Y, string Testo)> _punti = [];
    private readonly ToolTip _valore = new() { FontSize = 15 };
    private string? _mostrato;
    private long? _esercizio;

    public AndamentoWindow(AndamentoViewModel vm)
    {
        InitializeComponent();
        DataContext = _vm = vm;
        var plot = Grafico.Plot;
        plot.FigureBackground.Color = ScottPlot.Color.FromHex("#1F2227");
        plot.DataBackground.Color = ScottPlot.Color.FromHex("#15171A");
        plot.Axes.Color(ScottPlot.Color.FromHex("#9AA0A6"));
        plot.Grid.MajorLineColor = ScottPlot.Color.FromHex("#2C3036");
        plot.Legend.BackgroundColor = ScottPlot.Color.FromHex("#1F2227");
        plot.Legend.FontColor = Testo;
        plot.Legend.FontSize = 14;
        plot.Legend.OutlineColor = ScottPlot.Colors.Transparent;
        plot.Legend.ShadowColor = ScottPlot.Colors.Transparent;
        plot.ShowLegend(ScottPlot.Edge.Right);
        InterazioneGrafici.Prepara(Grafico, spostabile: false);
        Grafico.MouseMove += MostraValore;
        Grafico.MouseLeave += (_, _) => Nascondi();
        Closed += (_, _) => Nascondi();
        vm.Aggiornato += (_, _) => Disegna();
        Disegna();
    }

    private void Disegna()
    {
        var plot = Grafico.Plot;
        plot.Clear();
        _punti.Clear();
        Nascondi();
        Tabella.Columns.Clear();
        Tabella.ItemsSource = _vm.Righe;
        Grafico.Visibility = Tabella.Visibility = _vm.Esito is { Carichi.Count: > 0 } ? Visibility.Visible : Visibility.Hidden;
        if (_vm.Esito is { Carichi.Count: > 0 } esito)
        {
            CreaColonne(esito);
            DisegnaLinee(plot, esito);
        }
        Grafico.Refresh();
    }

    private void CreaColonne(Andamento esito)
    {
        Tabella.Columns.Add(new DataGridTextColumn { Header = "Sessione", Binding = new Binding("Sessione") });
        for (int i = 0; i < esito.Carichi.Count; i++)
            Tabella.Columns.Add(new DataGridTextColumn { Header = Formato.Kg(esito.Carichi[i]), Binding = new Binding($"Valori[{i}]"), MinWidth = 70 });
    }

    private void DisegnaLinee(ScottPlot.Plot plot, Andamento esito)
    {
        AssegnaColori(esito);
        plot.Title(esito.Misura.Nome + (esito.Carichi.All(_coloreDelCarico.ContainsKey) ? "" : " · i carichi meno usati sono solo in tabella"));
        var sessioni = Enumerable.Range(0, esito.Sessioni.Count).ToList();
        double massimo = double.NegativeInfinity, minimo = double.PositiveInfinity;
        foreach (double carico in esito.Carichi.Where(_coloreDelCarico.ContainsKey))
        {
            var validi = sessioni.Where(i => double.IsFinite(esito.Valore(i, carico))).ToList();
            if (validi.Count == 0) continue;
            double[] valori = validi.Select(i => esito.Valore(i, carico)).ToArray();
            var linea = plot.Add.Scatter(validi.Select(i => i + 1.0).ToArray(), valori);
            linea.Color = _coloreDelCarico[carico];
            linea.LineWidth = 2;
            linea.MarkerSize = 9;
            linea.LegendText = Formato.Kg(carico);
            massimo = Math.Max(massimo, valori.Max());
            minimo = Math.Min(minimo, valori.Min());
            foreach (int i in validi)
                _punti.Add((i + 1, esito.Valore(i, carico),
                    $"{Formato.Data(esito.Sessioni[i].Sessione.DataOra)}\n{Formato.Kg(carico)}: {Formato.Num(esito.Valore(i, carico), esito.Misura.Formato)}"));
        }
        if (_punti.Count == 0) return;
        double spazio = Math.Max((massimo - minimo) * 0.15, Math.Max(Math.Abs(massimo) * 0.05, 0.01));
        plot.Axes.SetLimits(0.6, esito.Sessioni.Count + 0.4, minimo - spazio, massimo + spazio);
        plot.Axes.Bottom.TickGenerator = Date(esito);
    }

    /// <summary>Un carico tiene il suo colore anche togliendo o aggiungendo sessioni; oltre otto carichi i meno usati sono solo in tabella.</summary>
    private void AssegnaColori(Andamento esito)
    {
        if (_esercizio != _vm.Esercizio?.Id) _coloreDelCarico.Clear();
        _esercizio = _vm.Esercizio?.Id;
        int Usi(double carico) => esito.Sessioni.Count(s => s.PerCarico.ContainsKey(carico));
        foreach (double assente in _coloreDelCarico.Keys.Where(c => !esito.Carichi.Contains(c)).ToList())
            if (esito.Carichi.Count > _coloreDelCarico.Count) _coloreDelCarico.Remove(assente);
        foreach (double carico in esito.Carichi.Where(c => !_coloreDelCarico.ContainsKey(c)).OrderByDescending(Usi).ThenBy(c => c))
        {
            var libero = Colori.Where(c => !_coloreDelCarico.ContainsValue(c)).Take(1).ToList();
            if (libero.Count == 0) return;
            _coloreDelCarico[carico] = libero[0];
        }
    }

    /// <summary>Una tacca per sessione (al massimo una dozzina di scritte); l'ora solo se quel giorno ce n'è più d'una.</summary>
    private static ScottPlot.TickGenerators.NumericManual Date(Andamento esito)
    {
        var tacche = new ScottPlot.TickGenerators.NumericManual();
        int passo = (esito.Sessioni.Count + 11) / 12;
        for (int i = 0; i < esito.Sessioni.Count; i++)
        {
            if (i % passo != 0)
            {
                tacche.AddMinor(i + 1);
                continue;
            }
            var quando = esito.Sessioni[i].Sessione.DataOra;
            bool stessoGiorno = esito.Sessioni.Count(s => s.Sessione.DataOra.Date == quando.Date) > 1;
            tacche.AddMajor(i + 1, quando.ToString(stessoGiorno ? "dd/MM/yy\nHH:mm" : "dd/MM/yy", CultureInfo.CurrentCulture));
        }
        return tacche;
    }

    /// <summary>Data, carico e valore del punto più vicino al mouse.</summary>
    private void MostraValore(object sender, MouseEventArgs e)
    {
        var mouse = Grafico.GetPlotPixelPosition(e);
        string? vicino = null;
        double distanza = 25;
        foreach (var (x, y, testo) in _punti)
        {
            var pixel = Grafico.Plot.GetPixel(new ScottPlot.Coordinates(x, y));
            double d = Math.Sqrt(Math.Pow(pixel.X - mouse.X, 2) + Math.Pow(pixel.Y - mouse.Y, 2));
            if (d < distanza) (distanza, vicino) = (d, testo);
        }
        if (vicino == _mostrato) return;
        Nascondi();
        if (vicino is null) return;
        _mostrato = vicino;
        _valore.Content = vicino;
        _valore.PlacementTarget = Grafico;
        _valore.Placement = System.Windows.Controls.Primitives.PlacementMode.Mouse;
        _valore.IsOpen = true;
    }

    private void Nascondi()
    {
        _mostrato = null;
        _valore.IsOpen = false;
    }

    private void Chiudi_Click(object sender, RoutedEventArgs e) => Close();
}
