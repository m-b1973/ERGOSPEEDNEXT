using System.Windows;
using System.Windows.Controls;
using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.App.ViewModels;
using ErgoSpeed.Reports;

namespace ErgoSpeed.App.Views;

public partial class LiveView : UserControl
{
    private static readonly ScottPlot.Color Verde = ScottPlot.Color.FromHex("#2EB872");
    private static readonly ScottPlot.Color Giallo = ScottPlot.Color.FromHex("#F2C94C");
    private static readonly ScottPlot.Color Rosso = ScottPlot.Color.FromHex("#EB5757");
    private static readonly ScottPlot.Color Grigio = ScottPlot.Color.FromHex("#5F6368");
    private static readonly ScottPlot.Color Accento = ScottPlot.Color.FromHex("#2D9CDB");

    private static readonly ScottPlot.Color Arancione = ScottPlot.Color.FromHex("#F2994A");
    private static readonly ScottPlot.Color Testo = ScottPlot.Color.FromHex("#E8EAED");
    private const string TitoloTraccia = "Posizione (blu) e velocità (giallo)";

    /// <summary>Spazio minimo per display, grafici, tabella e barre dei pulsanti, margini compresi.</summary>
    private const double AltezzaMinima = 665;

    private readonly List<(DataGridColumn Colonna, DefinizioneMetrica Metrica)> _colonne = [];
    private LiveViewModel? _vm;

    public LiveView()
    {
        InitializeComponent();
        // nell'ordine della scelta: prima le fondamentali; V media accanto all'MPV, se ne vede una sola
        foreach (var m in ColonneAllenamento.Scelte.SelectMany(m => m.Id == "mpv"
                     ? new[] { m, CatalogoMetriche.DiRipetizione.Single(x => x.Id == "v_media") } : [m]))
        {
            var colonna = new DataGridTextColumn
            {
                Header = m.Intestazione,
                HeaderTemplate = (DataTemplate)FindResource("IntestazioneACapo"),
                Binding = new System.Windows.Data.Binding($"Testi[{m.Id}]"),
            };
            TabellaRipetizioni.Columns.Add(colonna);
            _colonne.Add((colonna, m));
        }
        Pagina.SizeChanged += (_, _) => AdattaAltezza();
        Configurazione.SizeChanged += (_, _) => AdattaAltezza();
        Configurazione.IsVisibleChanged += (_, _) =>
            Dispatcher.InvokeAsync(AdattaAltezza, System.Windows.Threading.DispatcherPriority.Loaded);
        // scorrere la tabella fino all'ultima ripetizione non deve far scorrere anche la pagina
        TabellaRipetizioni.RequestBringIntoView += (_, e) => e.Handled = true;
        SceltaBarre.DropDownClosed += RiportaFuoco;
        Stile(GraficoBarre.Plot, "Ripetizioni", "m/s");
        Stile(GraficoTraccia.Plot, TitoloTraccia, "posizione (mm)");
        InterazioneGrafici.Prepara(GraficoBarre, spostabile: false);
        InterazioneGrafici.Prepara(GraficoTraccia, spostabile: true);
        GraficoBarre.MouseLeftButtonUp += (_, e) =>
            _vm?.SelezionaRipetizione((int)Math.Round(InterazioneGrafici.XCliccato(GraficoBarre, e)) - 1);
        GraficoTraccia.MouseLeftButtonUp += (_, e) => _vm?.SelezionaAlTempo(InterazioneGrafici.XCliccato(GraficoTraccia, e));
        Loaded += (_, _) => Attacca(DataContext as LiveViewModel);
        Unloaded += (_, _) => Attacca(null);
        DataContextChanged += (_, e) => { if (IsLoaded) Attacca(e.NewValue as LiveViewModel); };
    }

    private void Attacca(LiveViewModel? vm)
    {
        if (_vm is not null)
        {
            _vm.BarreAggiornate -= DisegnaBarre;
            _vm.TracciaAggiornata -= DisegnaTraccia;
            _vm.SelezioneCambiata -= AllaSelezione;
            _vm.ColonneCambiate -= AggiornaColonne;
        }
        _vm = vm;
        if (_vm is not null)
        {
            _vm.BarreAggiornate += DisegnaBarre;
            _vm.TracciaAggiornata += DisegnaTraccia;
            _vm.SelezioneCambiata += AllaSelezione;
            _vm.ColonneCambiate += AggiornaColonne;
            AggiornaColonne(this, EventArgs.Empty);
            if (_vm.UltimeBarre is { } barre) DisegnaBarre(_vm, barre);
            if (_vm.UltimaTraccia is { } traccia) DisegnaTraccia(_vm, traccia);
        }
    }

    /// <summary>Il contenuto riempie la pagina; sotto il minimo la pagina scorre.</summary>
    private void AdattaAltezza()
    {
        double configurazione = Configurazione.IsVisible ? Configurazione.ActualHeight + 8 : 0;
        Contenuto.Height = Math.Max(Pagina.ActualHeight, AltezzaMinima + configurazione);
    }

    private void MostraColonne(object sender, RoutedEventArgs e) => RiquadroColonne.IsOpen = true;

    /// <summary>Con il fuoco su una tendina la barra spaziatrice non fermerebbe la serie: torna al pulsante Avvia/Ferma.</summary>
    private void RiportaFuoco(object? sender, EventArgs e) => PulsanteAvvia.Focus();

    private void AggiornaColonne(object? sender, EventArgs e)
    {
        if (_vm is null) return;
        var scelte = _vm.ColonneScelte;
        foreach (var (colonna, metrica) in _colonne)
            colonna.Visibility = ColonneAllenamento.Visibile(metrica, scelte) && CatalogoMetriche.Mostrata(metrica, _vm.MetricaSerie)
                ? Visibility.Visible : Visibility.Collapsed;
    }

    private static void Stile(ScottPlot.Plot plot, string titolo, string asseY)
    {
        plot.FigureBackground.Color = ScottPlot.Color.FromHex("#1F2227");
        plot.DataBackground.Color = ScottPlot.Color.FromHex("#15171A");
        plot.Axes.Color(ScottPlot.Color.FromHex("#9AA0A6"));
        plot.Grid.MajorLineColor = ScottPlot.Color.FromHex("#2C3036");
        plot.Title(titolo);
        plot.YLabel(asseY);
    }

    /// <summary>A serie finita la traccia mostra tutta la serie, così si vede anche una ripetizione vecchia.</summary>
    private void AllaSelezione(object? sender, EventArgs e)
    {
        if (_vm is null) return;
        if (_vm.UltimeBarre is { } barre) DisegnaBarre(_vm, barre);
        var traccia = _vm.SerieInCorso ? _vm.UltimaTraccia : _vm.TracciaSerie();
        if (traccia is not null) DisegnaTraccia(_vm, traccia);
    }

    private void DisegnaBarre(object? sender, DatiBarre dati)
    {
        AggiornaColonne(this, EventArgs.Empty);
        // l'ultima ripetizione è in fondo: resta sempre in vista
        if (_vm is { IndiceSelezionato: < 0, Righe.Count: > 0 }) TabellaRipetizioni.ScrollIntoView(_vm.Righe[^1]);
        var plot = GraficoBarre.Plot;
        plot.Clear();
        // le altre misure hanno già il nome nella tendina: un titolo lungo ci finirebbe sotto nelle finestre strette
        plot.Title(dati.Misura.Tipo != TipoMisura.Velocita ? "Ripetizioni"
            : _vm?.MetricaSerie == MetricaPrincipale.VelocitaMedia ? "Ripetizioni: V media" : "Ripetizioni: MPV");
        plot.YLabel(dati.Misura.Unita);
        if (dati.Valori.Count > 0)
        {
            int scelta = _vm?.IndiceSelezionato ?? -1;
            if (scelta >= 0 && scelta < dati.Valori.Count) InterazioneGrafici.Evidenzia(plot, scelta + 0.5, scelta + 1.5);
            var barre = plot.Add.Bars(dati.Valori.Select(v => double.IsFinite(v) ? v : 0).ToArray());
            for (int i = 0; i < barre.Bars.Count; i++)
            {
                barre.Bars[i].Position = i + 1;
                barre.Bars[i].ValueLabel = double.IsFinite(dati.Valori[i]) ? Formato.Num(dati.Valori[i], dati.Misura.Formato) : "";
                barre.Bars[i].FillColor = dati.Colori[i] switch
                {
                    null => Grigio,
                    _ when dati.Misura.Tipo == TipoMisura.Concentrica => Accento,
                    _ when dati.Misura.Tipo == TipoMisura.Eccentrica => Arancione,
                    ColoreZona.Rosso => Rosso,
                    ColoreZona.Giallo => Giallo,
                    _ => Verde,
                };
            }
            barre.ValueLabelStyle.ForeColor = Testo;
            barre.ValueLabelStyle.FontSize = 16;
            barre.ValueLabelStyle.Bold = true;
            if (dati.Linea is { } soglia)
            {
                var linea = plot.Add.HorizontalLine(soglia);
                linea.Color = dati.Misura.Tipo == TipoMisura.Velocita ? Rosso : Testo;
                linea.LineWidth = 2;
                linea.LinePattern = ScottPlot.LinePattern.Dashed;
            }
            double massimo = Math.Max(dati.Valori.Where(double.IsFinite).DefaultIfEmpty(0).Max(), dati.Linea ?? 0);
            plot.Axes.SetLimits(0.4, dati.Valori.Count + 0.6, 0, massimo > 0 ? massimo * 1.45 : 1);
            plot.Axes.Bottom.TickGenerator = TacchePerRipetizione(dati.Valori.Count);
        }
        GraficoBarre.Refresh();
    }

    private void DisegnaTraccia(object? sender, IReadOnlyList<PuntoTraccia> traccia)
    {
        var plot = GraficoTraccia.Plot;
        plot.Clear();
        plot.Title(_vm is { SerieInCorso: true, TracciaFerma: true } ? TitoloTraccia + " · in pausa: tutta la serie" : TitoloTraccia);
        if (traccia.Count > 1)
        {
            if (_vm?.RipetizioneSelezionata is { } scelta)
            {
                var (da, a) = IntervalloRipetizione.Di(scelta.Misure);
                if (a >= traccia[0].TempoS && da <= traccia[^1].TempoS) InterazioneGrafici.Evidenzia(plot, da, a);
            }
            foreach (var (da, a) in _vm?.SaliteIniziali ?? [])
                if (a > traccia[0].TempoS && da < traccia[^1].TempoS)
                    InterazioneGrafici.Evidenzia(plot, Math.Max(da, traccia[0].TempoS), Math.Min(a, traccia[^1].TempoS));
            double offset = _vm?.OffsetPosizioneMm ?? 0;
            double[] tempi = traccia.Select(p => p.TempoS).ToArray();
            var posizione = plot.Add.Scatter(tempi, traccia.Select(p => p.PosizioneMm - offset).ToArray());
            posizione.MarkerSize = 0;
            posizione.LineWidth = 2;
            posizione.Color = Accento;
            var velocita = plot.Add.Scatter(tempi, traccia.Select(p => p.VelocitaMs).ToArray());
            velocita.MarkerSize = 0;
            velocita.LineWidth = 2;
            velocita.Color = Giallo;
            velocita.Axes.YAxis = plot.Axes.Right;
            plot.Axes.Right.Label.Text = "velocità (m/s)";
            plot.Axes.AutoScale();
            NumeraRipetizioni(plot, traccia, offset);
        }
        GraficoTraccia.Refresh();
    }

    /// <summary>Il numero di ogni ripetizione sopra la sua salita, lo stesso delle barre.</summary>
    private void NumeraRipetizioni(ScottPlot.Plot plot, IReadOnlyList<PuntoTraccia> traccia, double offset)
    {
        if (_vm is null) return;
        double alto = traccia.Max(p => p.PosizioneMm) - offset, basso = traccia.Min(p => p.PosizioneMm) - offset;
        if (alto - basso < 1) return;
        void Scrivi(string testo, double centro, ScottPlot.Color colore)
        {
            if (centro < traccia[0].TempoS || centro > traccia[^1].TempoS) return;
            var scritta = plot.Add.Text(testo, centro, alto + (alto - basso) * 0.1);
            scritta.LabelFontColor = colore;
            scritta.LabelFontSize = 15;
            scritta.LabelBold = true;
            scritta.LabelAlignment = ScottPlot.Alignment.LowerCenter;
        }
        foreach (var (da, a) in _vm.SaliteIniziali) Scrivi("non conta", (da + a) / 2, Arancione);
        foreach (var riga in _vm.Righe)
            Scrivi(riga.Numero.ToString(System.Globalization.CultureInfo.CurrentCulture),
                riga.Misure.Concentrica.InizioS + riga.Misure.Concentrica.DurataS / 2, Testo);
        // stesso spazio in alto per le due curve, così i numeri restano liberi
        plot.Axes.SetLimitsY(basso - (alto - basso) * 0.08, alto + (alto - basso) * 0.42);
        double veloce = traccia.Max(p => p.VelocitaMs), lenta = traccia.Min(p => p.VelocitaMs);
        if (veloce > lenta)
            plot.Axes.SetLimitsY(lenta - (veloce - lenta) * 0.08, veloce + (veloce - lenta) * 0.42, plot.Axes.Right);
    }

    /// <summary>Una tacca per ripetizione (1, 2, 3…), senza valori intermedi come 0,4 o 1,2.</summary>
    internal static ScottPlot.TickGenerators.NumericManual TacchePerRipetizione(int quante)
    {
        var tacche = new ScottPlot.TickGenerators.NumericManual();
        for (int i = 1; i <= quante; i++) tacche.AddMajor(i, i.ToString(System.Globalization.CultureInfo.CurrentCulture));
        return tacche;
    }
}
