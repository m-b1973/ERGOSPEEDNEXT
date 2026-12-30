using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.App.Video;
using ErgoSpeed.App.ViewModels;
using ScottPlot.WPF;

namespace ErgoSpeed.App.Views;

/// <summary>Il lettore del video e i due grafici, con una linea che segue il fotogramma mostrato.</summary>
public partial class AnalisiVideoView : UserControl
{
    private static readonly ScottPlot.Color Chiaro = ScottPlot.Color.FromHex("#E8EAED");
    private static readonly ScottPlot.Color Tenue = ScottPlot.Color.FromHex("#9AA0A6");

    private AnalisiVideoViewModel? _vm;
    private LettoreVideo? _lettore;
    private bool _aperto, _barraMossaDaNoi, _tuttaLaSerie = true;
    private double _durataS;
    private PuntoChiave? _puntoDisegnato;
    private ScottPlot.Plottables.Marker? _puntoV, _puntoP;

    public AnalisiVideoView()
    {
        InitializeComponent();
        foreach (var grafico in new[] { GraficoVelocita, GraficoPosizione })
        {
            Stile(grafico.Plot);
            InterazioneGrafici.Prepara(grafico, spostabile: false);
            // cambiando limiti o dimensioni, il cursore va rimesso al suo posto
            grafico.Plot.RenderManager.RenderFinished += (_, _) => Dispatcher.BeginInvoke(MuoviCursori, DispatcherPriority.Render);
            grafico.MouseLeftButtonDown += Grafico_Premuto;
            grafico.MouseMove += Grafico_Trascinato;
            grafico.MouseLeftButtonUp += (s, _) => ((UIElement)s).ReleaseMouseCapture();
        }
        GraficoVelocita.Plot.Axes.Left.Label.Text = "velocità (m/s)";
        GraficoPosizione.Plot.Axes.Left.Label.Text = "posizione (mm)";
        GraficoPosizione.Plot.Axes.Bottom.Label.Text = "tempo della serie (s)";
        PreviewKeyDown += AlTasto;
        Loaded += AlCaricamento;
        Unloaded += AlloScarico;
    }

    private static void Stile(ScottPlot.Plot plot)
    {
        plot.FigureBackground.Color = ScottPlot.Color.FromHex("#1F2227");
        plot.DataBackground.Color = ScottPlot.Color.FromHex("#15171A");
        plot.Axes.Color(Tenue);
        plot.Grid.MajorLineColor = ScottPlot.Color.FromHex("#2C3036");
        // stessi margini: un istante sta alla stessa altezza dello schermo nei due grafici
        plot.Axes.Left.MinimumSize = plot.Axes.Left.MaximumSize = 72;
        plot.Axes.Right.MinimumSize = plot.Axes.Right.MaximumSize = 16;
        plot.Axes.Bottom.TickLabelStyle.FontSize = plot.Axes.Left.TickLabelStyle.FontSize = 14;
    }

    // ---- collegamento con il ViewModel: la vista si ricrea a ogni apertura della sezione, il ViewModel resta

    private void AlCaricamento(object sender, RoutedEventArgs e)
    {
        if (_vm is not null || DataContext is not AnalisiVideoViewModel vm) return;
        _vm = vm;
        vm.SerieCambiata += AllaSerie;
        vm.VideoCambiato += AlVideo;
        vm.CursoreMosso += AlCursore;
        vm.SaltoRichiesto += AlSalto;
        CompositionTarget.Rendering += AdOgniQuadro;
        AllaSerie(null, EventArgs.Empty);
        ApriVideo();
        Focus();
    }

    /// <summary>Chiude anche il file, che altrimenti resterebbe bloccato.</summary>
    private void AlloScarico(object sender, RoutedEventArgs e)
    {
        if (_vm is not { } vm) return;
        vm.SerieCambiata -= AllaSerie;
        vm.VideoCambiato -= AlVideo;
        vm.CursoreMosso -= AlCursore;
        vm.SaltoRichiesto -= AlSalto;
        CompositionTarget.Rendering -= AdOgniQuadro;
        _vm = null;
        ChiudiVideo();
    }

    private void AllaSerie(object? sender, EventArgs e)
    {
        _tuttaLaSerie = true;
        Disegna();
        Inquadra();
    }

    private void AlVideo(object? sender, EventArgs e) => ApriVideo();

    // ---- lettore

    private void ChiudiVideo()
    {
        Ferma();
        _aperto = false;
        _lettore?.Dispose();
        _lettore = null;
        Schermo.Source = null;
    }

    private void ApriVideo()
    {
        ChiudiVideo();
        TempoVideo.Text = "";
        SenzaVideo.Visibility = _vm?.Percorso is null ? Visibility.Visible : Visibility.Collapsed;
        if (_vm?.Percorso is not { } percorso) return;
        var lettore = _lettore = new LettoreVideo(percorso, _vm.Fotogrammi.AlSecondo);
        lettore.Aperto += Lettore_Aperto;
        lettore.Fallito += Lettore_Fallito;
        lettore.ImmagineCambiata += (_, _) => Schermo.Source = lettore.Bitmap;
    }

    private void Lettore_Aperto(object? sender, EventArgs e)
    {
        if (_vm is null || _lettore is null) return;
        _aperto = true;
        _durataS = _lettore.DurataS;
        _barraMossaDaNoi = true;
        Barra.Maximum = _durataS;
        _barraMossaDaNoi = false;
        ImpostaVelocita();
        VaiA(_vm.TempoVideoS);
    }

    private void Lettore_Fallito(object? sender, EventArgs e)
    {
        Ferma();
        _aperto = false;
        _vm?.VideoNonLeggibile();
    }

    private void Avvia()
    {
        if (!_aperto || _vm is null || _lettore is null) return;
        // in fondo si riparte da capo; l'audio può durare un po' più delle immagini
        if (_lettore.Finito || _vm.TempoVideoS >= _durataS - 0.1) VaiA(0);
        PulsanteCorsa.Content = "⏸ Pausa";
        _lettore.Avvia();
    }

    private void Ferma()
    {
        if (_lettore is not { InCorsa: true }) return;
        PulsanteCorsa.Content = "▶ Riproduci";
        _lettore.Pausa();
    }

    /// <summary>Mostra il fotogramma di quell'istante; il cursore si sposta quando il fotogramma compare.</summary>
    private void VaiA(double tempoS)
    {
        if (_aperto) _lettore?.Vai(Math.Clamp(tempoS, 0, _durataS));
    }

    private void AlSalto(object? sender, double videoS)
    {
        if (!_aperto || _vm is null) return;
        if (videoS < -0.5 / _vm.Fotogrammi.AlSecondo || videoS > _durataS)
        {
            _vm.FuoriDalVideo();
            return;
        }
        VaiA(videoS);
    }

    /// <summary>A ogni aggiornamento dello schermo: il cursore prende l'istante del fotogramma appena mostrato, mai un altro.</summary>
    private void AdOgniQuadro(object? sender, EventArgs e)
    {
        if (!_aperto || _vm is null || _lettore is null) return;
        if (_lettore.Aggiorna(((RenderingEventArgs)e).RenderingTime.TotalSeconds)) _vm.Muovi(_lettore.MostratoS);
        if (_lettore.Finito) Ferma();
    }

    private void Passo(int fotogrammi)
    {
        if (!_aperto) return;
        Ferma();
        _lettore?.Passo(fotogrammi);
    }

    private void Corsa()
    {
        if (_lettore is { InCorsa: true }) Ferma();
        else Avvia();
    }

    private void Corsa_Click(object sender, RoutedEventArgs e) => Corsa();
    private void Indietro_Click(object sender, RoutedEventArgs e) => Passo(-1);
    private void Avanti_Click(object sender, RoutedEventArgs e) => Passo(+1);
    private void Velocita_Cambiata(object sender, SelectionChangedEventArgs e) => ImpostaVelocita();

    private void ImpostaVelocita()
    {
        if (_aperto && SceltaVelocita.SelectedItem is ComboBoxItem { Tag: string v })
            _lettore!.Velocita = double.Parse(v, CultureInfo.InvariantCulture);
    }

    private void Barra_Cambiata(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_barraMossaDaNoi) return;
        Ferma();
        VaiA(e.NewValue);
    }

    /// <summary>Barra spaziatrice: riproduce o ferma; frecce: un fotogramma. Non mentre si sceglie da un elenco.</summary>
    private void AlTasto(object sender, KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is ComboBox or ComboBoxItem || Keyboard.Modifiers != ModifierKeys.None) return;
        switch (e.Key)
        {
            case Key.Space when !e.IsRepeat: Corsa(); break;
            case Key.Space: break;
            case Key.Left: Passo(-1); break;
            case Key.Right: Passo(+1); break;
            default: return;
        }
        e.Handled = true;
    }

    // ---- grafici

    private void Disegna()
    {
        var velocita = GraficoVelocita.Plot;
        var posizione = GraficoPosizione.Plot;
        velocita.Clear();
        posizione.Clear();
        _puntoV = _puntoP = null;
        _puntoDisegnato = null;
        if (_vm is not { Segnale: { Lunghezza: > 1 } s }) return;
        // fasce alternate: si vede dove comincia e finisce ogni ripetizione
        foreach (var r in _vm.Ripetizioni)
            foreach (var plot in new[] { velocita, posizione })
            {
                var fascia = plot.Add.HorizontalSpan(r.InizioS, r.FineS);
                fascia.FillColor = Chiaro.WithAlpha(18);
                fascia.LineColor = ScottPlot.Colors.Transparent;
            }
        var zero = velocita.Add.HorizontalLine(0);
        zero.Color = Tenue.WithAlpha(120);
        zero.LineWidth = 1;
        if (_vm.Ripetizioni.Count > 0)
        {
            var partenza = posizione.Add.HorizontalLine(0);
            partenza.Color = Chiaro.WithAlpha(170);
            partenza.LineWidth = 1.5f;
            partenza.LinePattern = ScottPlot.LinePattern.Dashed;
        }
        double[] tempi = Enumerable.Range(0, s.Lunghezza).Select(s.Tempo).ToArray();
        Linea(velocita, tempi, s.VelocitaMs, "#2EB872");
        Linea(posizione, tempi, _vm.QuoteMm, "#2D9CDB");
        double alto = s.VelocitaMs.Max();
        foreach (var r in _vm.Ripetizioni)
        {
            var numero = velocita.Add.Text(r.Misure.Numero.ToString(), (r.InizioS + r.FineS) / 2, alto * 1.12);
            numero.LabelFontSize = 15;
            numero.LabelBold = true;
            numero.LabelFontColor = Tenue;
            numero.LabelAlignment = ScottPlot.Alignment.MiddleCenter;
        }
        (_puntoV, _puntoP) = (Punto(velocita), Punto(posizione));
    }

    private static void Linea(ScottPlot.Plot plot, double[] tempi, double[] valori, string colore)
    {
        var linea = plot.Add.SignalXY(tempi, valori);
        linea.MarkerSize = 0;
        linea.LineWidth = 2.5f;
        linea.Color = ScottPlot.Color.FromHex(colore);
    }

    private static ScottPlot.Plottables.Marker Punto(ScottPlot.Plot plot)
    {
        var punto = plot.Add.Marker(0, 0);
        punto.MarkerSize = 10;
        punto.Color = Chiaro;
        punto.IsVisible = false;
        return punto;
    }

    private void AlCursore(object? sender, EventArgs e)
    {
        if (_vm is null) return;
        _barraMossaDaNoi = true;
        Barra.Value = _vm.TempoVideoS;
        _barraMossaDaNoi = false;
        TempoVideo.Text = _aperto ? $"{Formato.Num(_vm.TempoVideoS, "0.00")} / {Formato.Num(_durataS, "0.00")} s" : "";
        // ingranditi su una ripetizione, i grafici seguono il video
        var limiti = GraficoVelocita.Plot.Axes.GetLimits();
        bool fuori = !_tuttaLaSerie && CursoreS is { } x && (x < limiti.Left || x > limiti.Right);
        // ridisegnare i grafici a ogni fotogramma rallenterebbe il video: si fa solo se cambia qualcosa oltre al cursore
        bool punto = SegnaPunto();
        if (fuori) Inquadra();
        else if (punto) Aggiorna();
        MuoviCursori();
    }

    /// <summary>Dove sta il cursore, sul tempo della serie; null senza video o senza sincronizzazione.</summary>
    private double? CursoreS => _vm is { HaVideo: true, Segnale.Lunghezza: > 1 } vm ? vm.TempoSerieS : null;

    /// <summary>Evidenzia il punto scelto; false se era già quello.</summary>
    private bool SegnaPunto()
    {
        if (_puntoV is null || _puntoP is null || Equals(_vm?.PuntoAttuale, _puntoDisegnato)) return false;
        _puntoDisegnato = _vm?.PuntoAttuale;
        _puntoV.IsVisible = _puntoP.IsVisible = _puntoDisegnato is not null;
        if (_puntoDisegnato is { } p)
        {
            _puntoV.Location = new ScottPlot.Coordinates(p.TempoS, p.VelocitaMs);
            _puntoP.Location = new ScottPlot.Coordinates(p.TempoS, p.PosizioneMm);
        }
        return true;
    }

    private void MuoviCursori()
    {
        Muovi(CursoreVelocita, GraficoVelocita, CursoreS);
        Muovi(CursorePosizione, GraficoPosizione, CursoreS);
    }

    private static void Muovi(Rectangle cursore, WpfPlot grafico, double? tempoS)
    {
        var area = grafico.Plot.LastRender.DataRect;
        float scala = grafico.DisplayScale;
        double x = tempoS is { } t && area.Width > 0 ? grafico.Plot.GetPixel(new ScottPlot.Coordinates(t, 0)).X : double.NaN;
        bool visibile = x >= area.Left && x <= area.Right;
        cursore.Visibility = visibile ? Visibility.Visible : Visibility.Collapsed;
        if (!visibile) return;
        Canvas.SetLeft(cursore, x / scala - cursore.Width / 2);
        Canvas.SetTop(cursore, area.Top / scala);
        cursore.Height = area.Height / scala;
    }

    private void Aggiorna()
    {
        GraficoVelocita.Refresh();
        GraficoPosizione.Refresh();
    }

    private void Vista_Click(object sender, RoutedEventArgs e)
    {
        _tuttaLaSerie = !_tuttaLaSerie;
        Inquadra();
    }

    /// <summary>Tutta la serie, oppure la ripetizione che si sta guardando (senza sincronizzazione, quella scelta).</summary>
    private void Inquadra()
    {
        PulsanteVista.Content = _tuttaLaSerie ? "Ingrandisci la ripetizione" : "Tutta la serie";
        if (_vm is not { Segnale: { Lunghezza: > 1 } s })
        {
            Aggiorna();
            return;
        }
        var misure = _vm.Ripetizioni.Select(r => r.Misure).ToList();
        var (da, a) = IntervalloRipetizione.DellaSerie(misure, _vm.Ripetizioni.LastOrDefault()?.FineS) ?? (s.T0, s.Tempo(s.Lunghezza - 1));
        if (!_tuttaLaSerie && _vm.Ripetizioni.Count > 0)
        {
            var r = _vm.TempoSerieS is { } t && IntervalloRipetizione.AlTempo(misure, t) is { } i ? _vm.Ripetizioni[i]
                : _vm.RipetizioneScelta ?? _vm.Ripetizioni[0];
            (da, a) = (r.InizioS - 0.4, r.FineS + 0.4);
            // tra due ripetizioni il cursore resta comunque in vista
            if (_vm.TempoSerieS is { } ora && ora >= s.T0 && ora <= s.Tempo(s.Lunghezza - 1)) (da, a) = (Math.Min(da, ora - 0.2), Math.Max(a, ora + 0.2));
        }
        double vMin = s.VelocitaMs.Min(), vMax = s.VelocitaMs.Max(), pMin = _vm.QuoteMm.Min(), pMax = _vm.QuoteMm.Max();
        double v = Math.Max(vMax - vMin, 0.05), p = Math.Max(pMax - pMin, 5);
        GraficoVelocita.Plot.Axes.SetLimits(da, a, vMin - v * 0.06, vMax + v * 0.16);
        GraficoPosizione.Plot.Axes.SetLimits(da, a, pMin - p * 0.08, pMax + p * 0.08);
        Aggiorna();
    }

    private void Grafico_Premuto(object sender, MouseButtonEventArgs e)
    {
        Focus();
        ((UIElement)sender).CaptureMouse();
        PortaIlVideo((WpfPlot)sender, e);
    }

    private void Grafico_Trascinato(object sender, MouseEventArgs e)
    {
        if (((UIElement)sender).IsMouseCaptured) PortaIlVideo((WpfPlot)sender, e);
    }

    private void PortaIlVideo(WpfPlot grafico, MouseEventArgs e)
    {
        Ferma();
        _vm?.VaiAllaSerie(InterazioneGrafici.XCliccato(grafico, e));
    }
}
