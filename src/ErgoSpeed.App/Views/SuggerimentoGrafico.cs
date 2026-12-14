using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ScottPlot;
using ScottPlot.WPF;

namespace ErgoSpeed.App.Views;

/// <summary>
/// Riquadro con il riassunto dei dati sotto il mouse in un grafico fermo (senza zoom). Vicino a un punto misurato mostra
/// i suoi dati; altrove, lungo l'asse orizzontale, una linea verticale e i valori della curva a quella X. Va preparato
/// di nuovo dopo ogni Plot.Clear(), con Ricomincia.
/// </summary>
public sealed class SuggerimentoGrafico
{
    private const double DistanzaPunto = 14;

    private readonly WpfPlot _grafico;
    private readonly Popup _riquadro;
    private readonly Border _bordo;
    private readonly TextBlock _testo;
    private readonly List<(double X, double Y, IYAxis? Asse, string Testo)> _punti = [];
    private Func<double, string?>? _curva;
    private ScottPlot.Plottables.VerticalLine? _linea;
    private ScottPlot.Plottables.Marker? _evidenza;

    public SuggerimentoGrafico(WpfPlot grafico)
    {
        _grafico = grafico;
        _testo = new TextBlock { FontSize = 15, Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xE8, 0xEA, 0xED)) };
        _bordo = new Border
        {
            Child = _testo,
            Padding = new Thickness(10, 6, 10, 6),
            CornerRadius = new CornerRadius(4),
            Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x2A, 0x2E, 0x34)),
            BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x5F, 0x63, 0x68)),
            BorderThickness = new Thickness(1),
        };
        _riquadro = new Popup
        {
            Child = _bordo,
            AllowsTransparency = true,
            Placement = PlacementMode.Relative,
            PlacementTarget = grafico,
            IsHitTestVisible = false,
        };
        grafico.MouseMove += Muovi;
        grafico.MouseLeave += (_, _) => Nascondi();
    }

    /// <summary>Da chiamare dopo aver disegnato il grafico: toglie i punti vecchi e imposta la funzione della curva.</summary>
    public void Ricomincia(Func<double, string?>? curva)
    {
        _punti.Clear();
        _curva = curva;
        var plot = _grafico.Plot;
        _linea = plot.Add.VerticalLine(0);
        _linea.Color = ScottPlot.Color.FromHex("#9AA0A6");
        _linea.LinePattern = LinePattern.Dotted;
        _linea.LineWidth = 1;
        _linea.IsVisible = false;
        _evidenza = plot.Add.Marker(0, 0);
        _evidenza.MarkerShape = MarkerShape.OpenCircle;
        _evidenza.MarkerSize = 22;
        _evidenza.MarkerLineWidth = 2;
        _evidenza.Color = ScottPlot.Color.FromHex("#E8EAED");
        _evidenza.IsVisible = false;
        Nascondi();
    }

    /// <summary>Punto con il suo testo; asse è l'asse verticale su cui è disegnato (null = sinistro).</summary>
    public void Punto(double x, double y, string testo, IYAxis? asse = null)
    {
        if (double.IsFinite(x) && double.IsFinite(y)) _punti.Add((x, y, asse, testo));
    }

    private void Muovi(object sender, MouseEventArgs e)
    {
        var plot = _grafico.Plot;
        var mouse = e.GetPosition(_grafico);
        double scala = _grafico.DisplayScale;
        var pixel = new Pixel((float)(mouse.X * scala), (float)(mouse.Y * scala));
        var area = plot.RenderManager.LastRender.DataRect;
        if (_linea is null || _evidenza is null || !area.Contains(pixel))
        {
            Nascondi();
            return;
        }

        string? testo = null;
        double migliore = DistanzaPunto * scala;
        foreach (var p in _punti)
        {
            var asse = p.Asse ?? plot.Axes.Left;
            var pp = plot.GetPixel(new Coordinates(p.X, p.Y), plot.Axes.Bottom, asse);
            double d = Math.Sqrt((pp.X - pixel.X) * (pp.X - pixel.X) + (pp.Y - pixel.Y) * (pp.Y - pixel.Y));
            if (d < migliore)
            {
                migliore = d;
                testo = p.Testo;
                _evidenza.Location = new Coordinates(p.X, p.Y);
                _evidenza.Axes.YAxis = asse;
            }
        }

        if (testo is not null)
        {
            _evidenza.IsVisible = true;
            _linea.IsVisible = false;
        }
        else
        {
            _evidenza.IsVisible = false;
            double x = plot.GetCoordinates(pixel).X;
            testo = _curva?.Invoke(x);
            _linea.IsVisible = testo is not null;
            _linea.X = x;
        }
        _grafico.Refresh();

        if (testo is null)
        {
            _riquadro.IsOpen = false;
            return;
        }
        _testo.Text = testo;
        _bordo.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        // a destra del mouse, o a sinistra se non ci sta
        double dx = mouse.X + 18 + _bordo.DesiredSize.Width > _grafico.ActualWidth ? mouse.X - 18 - _bordo.DesiredSize.Width : mouse.X + 18;
        double dy = Math.Min(mouse.Y + 18, Math.Max(0, _grafico.ActualHeight - _bordo.DesiredSize.Height));
        _riquadro.HorizontalOffset = dx;
        _riquadro.VerticalOffset = dy;
        _riquadro.IsOpen = true;
    }

    private void Nascondi()
    {
        _riquadro.IsOpen = false;
        bool cambiato = _linea is { IsVisible: true } || _evidenza is { IsVisible: true };
        if (_linea is not null) _linea.IsVisible = false;
        if (_evidenza is not null) _evidenza.IsVisible = false;
        if (cambiato) _grafico.Refresh();
    }
}
