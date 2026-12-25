using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.App.ViewModels;
using ScottPlot.WPF;

namespace ErgoSpeed.App.Views;

/// <summary>Velocità e posizione di una ripetizione, grandi e allineate nel tempo, con punti chiave e misure accanto.</summary>
public partial class AnalisiRipetizioneWindow : Window
{
    private const string Invito = "Passa il mouse sui grafici per leggere i valori";
    private static readonly ScottPlot.Color Chiaro = ScottPlot.Color.FromHex("#E8EAED");
    private static readonly ScottPlot.Color Tenue = ScottPlot.Color.FromHex("#9AA0A6");
    private static readonly ScottPlot.Color ColorePosizione = ScottPlot.Color.FromHex("#2EB872");

    private readonly AnalisiRipetizioneViewModel _vm;
    private readonly List<ScottPlot.Plottables.Text> _numeri = [];
    private ScottPlot.Plottables.VerticalLine? _cursoreV, _cursoreP;

    public AnalisiRipetizioneWindow(AnalisiRipetizioneViewModel vm)
    {
        InitializeComponent();
        DataContext = _vm = vm;
        foreach (var grafico in new[] { GraficoVelocita, GraficoPosizione })
        {
            Stile(grafico.Plot);
            InterazioneGrafici.Prepara(grafico, spostabile: true);
            grafico.MouseMove += Leggi;
            grafico.MouseLeave += (_, _) => NascondiCursore();
        }
        GraficoPosizione.Plot.Axes.Bottom.Label.Text = "tempo (s)";
        // stesso tempo sui due grafici, anche ingrandendo o spostando
        GraficoVelocita.Plot.Axes.Link(GraficoPosizione, x: true, y: false);
        GraficoPosizione.Plot.Axes.Link(GraficoVelocita, x: true, y: false);
        // i numeri dei punti restano in cima anche ingrandendo
        GraficoVelocita.Plot.RenderManager.RenderStarting += (_, _) => DisponiNumeri();
        vm.RipetizioneCambiata += (_, _) => { Disegna(); Tutta(); };
        vm.Cambiato += (_, _) => { Disegna(); Aggiorna(); };
        Lettura.Text = Invito;
        Disegna();
        Tutta();
        // l'altezza vera dei grafici, e quindi lo spazio per i numeri, si sa solo dopo il primo disegno
        ContentRendered += (_, _) => Tutta();
    }

    private static void Stile(ScottPlot.Plot plot)
    {
        plot.FigureBackground.Color = ScottPlot.Color.FromHex("#1F2227");
        plot.DataBackground.Color = ScottPlot.Color.FromHex("#15171A");
        plot.Axes.Color(Tenue);
        plot.Grid.MajorLineColor = ScottPlot.Color.FromHex("#2C3036");
        // stessi margini: un istante sta alla stessa altezza dello schermo nei due grafici
        plot.Axes.Left.MinimumSize = plot.Axes.Left.MaximumSize = 64;
        plot.Axes.Right.MinimumSize = plot.Axes.Right.MaximumSize = 16;
        plot.Axes.Bottom.TickLabelStyle.FontSize = plot.Axes.Left.TickLabelStyle.FontSize = 14;
    }

    private void Aggiorna()
    {
        GraficoVelocita.Refresh();
        GraficoPosizione.Refresh();
    }

    private void Disegna()
    {
        var velocita = GraficoVelocita.Plot;
        var posizione = GraficoPosizione.Plot;
        velocita.Clear();
        posizione.Clear();
        _numeri.Clear();
        ColonnaMedia5.Visibility = _vm.ConMedia5 ? Visibility.Visible : Visibility.Collapsed;
        ColonnaGrezzo.Visibility = _vm.ConGrezzo ? Visibility.Visible : Visibility.Collapsed;

        var zero = velocita.Add.HorizontalLine(0);
        zero.Color = Tenue.WithAlpha(120);
        zero.LineWidth = 1;
        // il grezzo sotto e il 10 Hz sopra: al contrario le sue creste coprirebbero gli altri
        foreach (var f in _vm.Filtri.Where(f => f.Visibile).Reverse())
            Linea(velocita, f.Curva.TempiS, f.Curva.VelocitaMs, ScottPlot.Color.FromHex(f.Colore), f.Tipo == TipoFiltro.Hz10 ? 2.5f : 1.5f);
        var s = _vm.Segnale;
        Linea(posizione, Enumerable.Range(0, s.Lunghezza).Select(s.Tempo).ToArray(), s.PosizioneM.Select(p => p * 1000).ToArray(), ColorePosizione, 2.5f);
        if (_vm.HaIniziale && _vm.MostraIniziale)
        {
            var linea = posizione.Add.HorizontalLine(_vm.PosizioneInizialeMm);
            linea.Color = Chiaro.WithAlpha(170);
            linea.LineWidth = 1.5f;
            linea.LinePattern = ScottPlot.LinePattern.Dashed;
        }

        foreach (var p in _vm.Punti.Where(p => p.Visibile))
        {
            Segna(velocita, p.X, p.Punto.VelocitaMs);
            Segna(posizione, p.X, p.Punto.PosizioneMm);
            var numero = velocita.Add.Text(p.Numero.ToString(), p.X, 0);
            numero.LabelFontSize = 15;
            numero.LabelBold = true;
            numero.LabelFontColor = ScottPlot.Color.FromHex("#15171A");
            numero.LabelBackgroundColor = Chiaro;
            numero.LabelPadding = 3;
            numero.LabelAlignment = ScottPlot.Alignment.UpperCenter;
            _numeri.Add(numero);
        }
        _cursoreV = Cursore(velocita);
        _cursoreP = Cursore(posizione);
    }

    private void Linea(ScottPlot.Plot plot, double[] tempi, double[] valori, ScottPlot.Color colore, float spessore)
    {
        if (tempi.Length < 2) return;
        var linea = plot.Add.SignalXY(tempi.Select(t => t - _vm.OrigineS).ToArray(), valori);
        linea.MarkerSize = 0;
        linea.LineWidth = spessore;
        linea.Color = colore;
    }

    private static void Segna(ScottPlot.Plot plot, double x, double y)
    {
        var linea = plot.Add.VerticalLine(x);
        linea.Color = Tenue.WithAlpha(150);
        linea.LineWidth = 1;
        linea.LinePattern = ScottPlot.LinePattern.Dotted;
        var punto = plot.Add.Marker(x, y);
        punto.MarkerSize = 9;
        punto.Color = Chiaro;
    }

    private static ScottPlot.Plottables.VerticalLine Cursore(ScottPlot.Plot plot)
    {
        var c = plot.Add.VerticalLine(0);
        c.Color = Chiaro;
        c.LineWidth = 1;
        c.IsVisible = false;
        return c;
    }

    /// <summary>Quanto è alta sul grafico una riga di numeri, in parte dell'altezza.</summary>
    private double Riga()
    {
        double altezza = GraficoVelocita.Plot.RenderManager.LastRender.DataRect.Height;
        return 24 * GraficoVelocita.DisplayScale / Math.Max(altezza, 200);
    }

    /// <summary>Su tre righe a rotazione: in fondo allo squat punto più basso, inversione e inizio salita distano pochi millesimi.</summary>
    private void DisponiNumeri()
    {
        var plot = GraficoVelocita.Plot;
        var limiti = plot.Axes.GetLimits();
        double riga = limiti.VerticalSpan * Riga();
        foreach (var n in _numeri)
            n.Location = new ScottPlot.Coordinates(n.Location.X, limiti.Top - riga * (0.15 + (int.Parse(n.LabelText) - 1) % 3));
    }

    private void Tutta()
    {
        double margine = Math.Max(0.15, _vm.DurataS * 0.05);
        Inquadra(-margine, _vm.DurataS + margine);
    }

    private double? XDi(params TipoPunto[] tipi) =>
        tipi.Select(t => _vm.Punti.FirstOrDefault(p => p.Punto.Tipo == t)).FirstOrDefault(p => p is not null)?.X;

    private void Tutta_Click(object sender, RoutedEventArgs e) => Tutta();

    private void Salita_Click(object sender, RoutedEventArgs e)
    {
        if (XDi(TipoPunto.Inversione, TipoPunto.InizioSalita) is { } da && XDi(TipoPunto.PuntoAlto) is { } a) Inquadra(da - 0.08, a + 0.08);
    }

    private void Picco_Click(object sender, RoutedEventArgs e)
    {
        if (XDi(TipoPunto.Picco) is { } x) Inquadra(x - 0.12, x + 0.12);
    }

    /// <summary>L'altezza si adatta a quello che si vede nell'intervallo; in alto resta spazio per i numeri.</summary>
    private void Inquadra(double da, double a)
    {
        static (double Min, double Max) Estremi(IEnumerable<(double[] T, double[] V)> curve, double da, double a)
        {
            double min = double.MaxValue, max = double.MinValue;
            foreach (var (t, v) in curve)
            {
                int i = Array.BinarySearch(t, da);
                for (i = i < 0 ? ~i : i; i < t.Length && t[i] <= a; i++)
                {
                    min = Math.Min(min, v[i]);
                    max = Math.Max(max, v[i]);
                }
            }
            return min <= max ? (min, max) : (0, 1);
        }
        double da0 = da + _vm.OrigineS, a0 = a + _vm.OrigineS;
        var visibili = _vm.Filtri.Where(f => f.Visibile).ToList();
        if (visibili.Count == 0) visibili = [_vm.Filtri[0]];
        var (vMin, vMax) = Estremi(visibili.Select(f => (f.Curva.TempiS, f.Curva.VelocitaMs)), da0, a0);
        var (pMin, pMax) = Estremi([(_vm.Filtri[0].Curva.TempiS, _vm.Segnale.PosizioneM)], da0, a0);
        double v = Math.Max(vMax - vMin, 0.05), p = Math.Max((pMax - pMin) * 1000, 5);
        double cima = Math.Min(0.5, Riga() * 3.5); // le tre righe di numeri, sopra la curva
        GraficoVelocita.Plot.Axes.SetLimits(da, a, vMin - v * 0.06, vMax + v * 1.06 * cima / (1 - cima));
        GraficoPosizione.Plot.Axes.SetLimits(da, a, pMin * 1000 - p * 0.08, pMax * 1000 + p * 0.08);
        Aggiorna();
    }

    /// <summary>Una linea sui due grafici e i valori di ogni curva in quell'istante.</summary>
    private void Leggi(object sender, MouseEventArgs e)
    {
        var grafico = (WpfPlot)sender;
        double x = InterazioneGrafici.XCliccato(grafico, e), t = x + _vm.OrigineS;
        var s = _vm.Segnale;
        int i = (int)Math.Round((t - s.T0) * s.Fs);
        if (_cursoreV is null || _cursoreP is null || i < 0 || i >= s.Lunghezza)
        {
            NascondiCursore();
            return;
        }
        _cursoreV.X = _cursoreP.X = x;
        _cursoreV.IsVisible = _cursoreP.IsVisible = true;
        Lettura.Text = string.Join("   ", new[] { $"{Formato.Num(x, "0.000")} s", $"{Formato.Num(s.PosizioneM[i] * 1000, "0")} mm" }
            .Concat(_vm.Filtri.Where(f => f.Visibile).Select(f => $"{f.Breve}: {Formato.Num(Valore(f.Curva, t), "0.00")} m/s")));
        Aggiorna();
    }

    /// <summary>Come la linea disegnata: tra un valore e il successivo.</summary>
    private static double Valore(CurvaVelocita c, double t)
    {
        int i = Array.BinarySearch(c.TempiS, t);
        if (i >= 0) return c.VelocitaMs[i];
        i = ~i;
        if (i == 0 || i == c.TempiS.Length) return double.NaN;
        double u = (t - c.TempiS[i - 1]) / (c.TempiS[i] - c.TempiS[i - 1]);
        return c.VelocitaMs[i - 1] + (c.VelocitaMs[i] - c.VelocitaMs[i - 1]) * u;
    }

    private void NascondiCursore()
    {
        if (_cursoreV is not { IsVisible: true } || _cursoreP is null) return;
        _cursoreV.IsVisible = _cursoreP.IsVisible = false;
        Lettura.Text = Invito;
        Aggiorna();
    }

    private void MostraMisure(object sender, RoutedEventArgs e)
    {
        MenuMisure.AdattaA(ActualHeight);
        RiquadroMisure.IsOpen = true;
    }

    /// <summary>Le tabelle si vedono intere: la rotellina deve far scorrere il pannello, non fermarsi su di loro.</summary>
    private void ScorriPannello(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;
        ((UIElement)((FrameworkElement)sender).Parent).RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent });
    }

    private void Chiudi_Click(object sender, RoutedEventArgs e) => Close();
}
