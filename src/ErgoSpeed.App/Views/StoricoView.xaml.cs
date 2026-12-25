using System.Windows.Controls;
using System.Windows;
using ErgoSpeed.Analysis.Metriche;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.App.ViewModels;
using ErgoSpeed.Data;

namespace ErgoSpeed.App.Views;

public partial class StoricoView : UserControl
{
    private static readonly ScottPlot.Color Accento = ScottPlot.Color.FromHex("#2D9CDB");
    private static readonly ScottPlot.Color Grigio = ScottPlot.Color.FromHex("#5F6368");
    private static readonly ScottPlot.Color Arancione = ScottPlot.Color.FromHex("#F2994A");

    /// <summary>Sotto questa altezza il dettaglio scorre invece di schiacciare grafici e tabella.</summary>
    private const double AltezzaMinima = 1150;

    /// <summary>In modifica servono anche i comandi e "Cosa cambierà": la pagina si allunga.</summary>
    private const double AltezzaModifica = 420;

    /// <summary>Con un filtro diverso da 10 Hz sotto la traccia c'è anche la tabella di confronto.</summary>
    private const double AltezzaConfronto = 250;

    private void AggiornaAltezza() =>
        Dettaglio.Height = Math.Max(Pagina.ActualHeight, AltezzaMinima + (_vm?.InModifica == true ? AltezzaModifica : 0)
                                                                       + (_vm?.ConfrontoVisibile == true ? AltezzaConfronto : 0));

    private StoricoViewModel? _vm;
    private SerieSalvata? _serie;
    private readonly ColonneTabella _colonne;

    public StoricoView()
    {
        InitializeComponent();
        _colonne = new ColonneTabella(TabellaRipetizioni, ordine => _vm?.Colonne.Riordina(ordine));
        Pagina.SizeChanged += (_, _) => AggiornaAltezza();
        // scorrere la tabella fino alla ripetizione scelta non deve far scorrere anche la pagina
        TabellaRipetizioni.RequestBringIntoView += (_, e) => e.Handled = true;
        // titoli e assi dipendono dalle metriche scelte: si scrivono a ogni disegno
        Stile(GraficoBarre.Plot, TitoloBarre, "", "");
        Stile(GraficoTraccia.Plot, TitoloTraccia, "", "");
        InterazioneGrafici.Prepara(GraficoBarre, spostabile: false);
        InterazioneGrafici.Prepara(GraficoTraccia, spostabile: true);
        // la pagina scorre: la rotellina sopra i grafici la fa scorrere, con Ctrl ingrandisce la traccia
        foreach (var grafico in new[] { GraficoBarre, GraficoTraccia })
            grafico.PreviewMouseWheel += (_, e) =>
            {
                if (grafico == GraficoTraccia && System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Control))
                    return;
                e.Handled = true;
                Pagina.ScrollToVerticalOffset(Pagina.VerticalOffset - e.Delta);
            };
        GraficoBarre.MouseLeftButtonUp += (_, e) =>
        {
            int indice = (int)Math.Round(InterazioneGrafici.XCliccato(GraficoBarre, e)) - 1;
            if (_vm?.Modifica is { } modifica) SelezionaInModifica(modifica, indice);
            else _vm?.SelezionaRipetizione(indice);
        };
        TabellaModifica.SelectionChanged += (_, _) =>
            _vm?.Modifica?.CambiaSelezione(TabellaModifica.SelectedItems.OfType<RigaModifica>().ToList());
        GraficoTraccia.MouseLeftButtonUp += (_, e) => _vm?.SelezionaAlTempo(InterazioneGrafici.XCliccato(GraficoTraccia, e));
        Loaded += (_, _) => Attacca(DataContext as StoricoViewModel);
        Unloaded += (_, _) => Attacca(null);
        DataContextChanged += (_, e) => { if (IsLoaded) Attacca(e.NewValue as StoricoViewModel); };
    }

    private void Attacca(StoricoViewModel? vm)
    {
        if (_vm is not null)
        {
            _vm.SerieCaricata -= Disegna;
            _vm.SelezioneCambiata -= AllaSelezione;
            _vm.Colonne.Cambiate -= AlCambioColonne;
            _vm.PropertyChanged -= AlCambioFiltro;
            _vm.GraficiCambiati -= AlCambioGrafici;
        }
        _vm = vm;
        if (_vm is null) return;
        _vm.SerieCaricata += Disegna;
        _vm.SelezioneCambiata += AllaSelezione;
        _vm.Colonne.Cambiate += AlCambioColonne;
        _vm.PropertyChanged += AlCambioFiltro;
        _vm.GraficiCambiati += AlCambioGrafici;
        MostraAtleta();
        MostraElenco();
        AggiornaAltezza();
        Disegna(this, _vm.SerieMostrata);
    }

    private void MostraColonne(object sender, RoutedEventArgs e)
    {
        MenuDelleColonne.AdattaSopra(PulsanteColonne);
        RiquadroColonne.IsOpen = true;
    }

    /// <summary>In modifica un clic su una barra sceglie quella ripetizione; con Ctrl la aggiunge alla selezione.</summary>
    private void SelezionaInModifica(ModificaRipetizioniViewModel modifica, int indice)
    {
        if (_serie is null) return;
        var riga = modifica.Righe.FirstOrDefault(r => r.SerieId == _serie.Id && r.Numero == indice + 1);
        if (riga is null) return;
        if (System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Control))
        {
            if (!TabellaModifica.SelectedItems.Contains(riga)) TabellaModifica.SelectedItems.Add(riga);
        }
        else TabellaModifica.SelectedItem = riga;
        TabellaModifica.ScrollIntoView(riga);
    }

    private void MostraEsporta(object sender, RoutedEventArgs e)
    {
        var menu = ((Button)sender).ContextMenu!;
        menu.PlacementTarget = (Button)sender;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void AlCambioColonne(object? sender, EventArgs e) => AggiornaColonne();

    private void AlCambioGrafici(object? sender, EventArgs e) => Disegna(sender, _serie);

    private void AlCambioFiltro(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(StoricoViewModel.AtletaFiltro)) MostraAtleta();
        if (e.PropertyName == nameof(StoricoViewModel.ConfrontoVisibile)) AggiornaAltezza();
        if (e.PropertyName == nameof(StoricoViewModel.Modifica))
        {
            AggiornaAltezza();
            // la modifica si apre in fondo alla pagina: la si porta in vista
            if (_vm?.InModifica == true)
                Dispatcher.BeginInvoke(() => Pagina.ScrollToVerticalOffset(
                        IntestazioneRipetizioni.TranslatePoint(new Point(0, 0), Dettaglio).Y - 8),
                    System.Windows.Threading.DispatcherPriority.Loaded);
        }
    }

    /// <summary>Con un solo atleta nel filtro il nome su ogni riga sarebbe di troppo.</summary>
    private void MostraAtleta() =>
        ColonnaAtleta.Visibility = _vm?.AtletaFiltro?.Id is null ? Visibility.Visible : Visibility.Collapsed;

    private void AggiornaColonne()
    {
        if (_vm is not null) _colonne.Aggiorna(_vm.Colonne.Visibili, _vm.Colonne.Ordine,
            _vm.SerieMostrata?.Metrica ?? MetricaPrincipale.Mpv);
    }

    /// <summary>Il titolo sta sopra il grafico, accanto ai menu delle metriche: dentro il grafico ruberebbe altezza.</summary>
    private static void Stile(ScottPlot.Plot plot, TextBlock casella, string titolo, string asseY)
    {
        plot.FigureBackground.Color = ScottPlot.Color.FromHex("#1F2227");
        plot.DataBackground.Color = ScottPlot.Color.FromHex("#15171A");
        plot.Axes.Color(ScottPlot.Color.FromHex("#9AA0A6"));
        plot.Grid.MajorLineColor = ScottPlot.Color.FromHex("#2C3036");
        plot.YLabel(asseY);
        casella.Text = titolo;
        casella.ToolTip = titolo.Length > 0 ? titolo : null;
    }

    private void CambiaElenco(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        _vm.ElencoNascosto = !_vm.ElencoNascosto;
        MostraElenco();
    }

    /// <summary>Elenco nascosto: la sua colonna va a zero e il dettaglio prende tutta la larghezza.</summary>
    private void MostraElenco()
    {
        bool nascosto = _vm?.ElencoNascosto == true;
        PannelloElenco.Visibility = nascosto ? Visibility.Collapsed : Visibility.Visible;
        // con MaxWidth 0 la colonna a stella terrebbe la sua quota di spazio: serve larghezza 0
        ColonnaElenco.Width = nascosto ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        ColonnaElenco.MinWidth = nascosto ? 0 : 310;
        PulsanteElenco.Content = nascosto ? "▶ Sessioni" : "◀";
        PulsanteElenco.ToolTip = nascosto ? "Mostra l'elenco delle sessioni"
            : "Nasconde l'elenco delle sessioni: i grafici diventano più larghi";
    }

    private void AllaSelezione(object? sender, EventArgs e) => Disegna(sender, _serie);

    private void Disegna(object? sender, SerieSalvata? serie)
    {
        _serie = serie;
        AggiornaColonne();
        int scelta = _vm?.IndiceSelezionato ?? -1;
        // scelta da un grafico: la riga corrispondente deve vedersi
        if (_vm?.RipetizioneSelezionata is { } riga) TabellaRipetizioni.ScrollIntoView(riga);
        var barre = GraficoBarre.Plot;
        var traccia = GraficoTraccia.Plot;
        barre.Clear();
        traccia.Clear();
        if (serie is not null && serie.Ripetizioni.Count > 0)
        {
            if (scelta >= 0 && scelta < serie.Ripetizioni.Count)
            {
                InterazioneGrafici.Evidenzia(barre, scelta + 0.5, scelta + 1.5);
                if (serie.Campioni.Count > 1)
                {
                    var (da, a) = IntervalloRipetizione.Di(serie.Ripetizioni[scelta].Misure);
                    InterazioneGrafici.Evidenzia(traccia, da, a);
                }
            }
            DisegnaBarre(barre, serie);
        }
        else
        {
            Stile(barre, TitoloBarre, "", "");
            AsseDestro(barre, null);
        }
        if (serie is { Campioni.Count: > 1 })
        {
            DisegnaCurve(traccia, serie);
            traccia.Axes.AutoScale();
            // le attese prima e dopo la serie schiaccerebbero le curve; si possono ancora vedere trascinando il grafico.
            // Dopo l'ultima ripetizione resta un po' di registrazione (fino a CodaMassimaS), come nella traccia dal vivo.
            if (IntervalloRipetizione.DellaSerie(serie.Ripetizioni.Select(r => r.Misure).ToList(),
                    serie.Campioni[^1].TempoS) is { } intervallo)
                traccia.Axes.SetLimitsX(intervallo.Inizio, intervallo.Fine);
        }
        else
        {
            Stile(traccia, TitoloTraccia, "", "");
            AsseDestro(traccia, null);
        }
        GraficoBarre.Refresh();
        GraficoTraccia.Refresh();
    }

    /// <summary>
    /// La metrica scelta per le barre; l'MPV nelle serie a V media non c'è (§8) e al suo posto va la V media della salita,
    /// come nella colonna "Migliore".
    /// </summary>
    private static DefinizioneMetrica? Metrica(VoceGrafico? voce, MetricaPrincipale principale)
    {
        if (voce is null || voce.Id.Length == 0) return null;
        var m = CatalogoMetriche.DiRipetizione.FirstOrDefault(d => d.Id == voce.Id);
        if (m is null || CatalogoMetriche.Mostrata(m, principale)) return m;
        return CatalogoMetriche.DiRipetizione.First(d => d.Id == "v_media");
    }

    private void DisegnaBarre(ScottPlot.Plot barre, SerieSalvata serie)
    {
        if (_vm is null) return;
        var prima = Metrica(_vm.BarraPrima, serie.Metrica);
        var seconda = Metrica(_vm.BarraSeconda, serie.Metrica);
        if (seconda?.Id == prima?.Id) seconda = null;
        var righe = _vm.Ripetizioni;
        bool destra = prima is not null && seconda is not null && seconda.Unita != prima.Unita;
        Stile(barre, TitoloBarre, Titolo(prima?.Nome, seconda?.Nome), prima?.Unita ?? "");
        AsseDestro(barre, destra ? seconda!.Unita : null);

        // con una sola metrica la barra sta al centro della ripetizione, con due affiancate
        double larghezza = seconda is null ? 0.6 : 0.38, scarto = seconda is null ? 0 : 0.2;
        (double Min, double Max) Aggiungi(DefinizioneMetrica m, double spostamento, ScottPlot.Color colore, bool aDestra)
        {
            var elenco = new List<ScottPlot.Bar>();
            double min = 0, max = 0;
            for (int i = 0; i < righe.Count; i++)
            {
                double v = m.Valore!(righe[i].Contesto);
                if (!double.IsFinite(v)) continue;
                elenco.Add(new ScottPlot.Bar
                {
                    Position = i + 1 + spostamento, Value = v, Size = larghezza, FillColor = righe[i].Esclusa ? Grigio : colore,
                });
                min = Math.Min(min, v);
                max = Math.Max(max, v);
            }
            if (elenco.Count > 0)
            {
                var b = barre.Add.Bars(elenco);
                if (aDestra) b.Axes.YAxis = barre.Axes.Right;
            }
            return (min, max);
        }
        static (double, double) Margini((double Min, double Max) r)
        {
            double ampiezza = Math.Max(r.Max - r.Min, 1e-6);
            return (r.Min < 0 ? r.Min - ampiezza * 0.1 : 0, r.Max > 0 ? r.Max + ampiezza * 0.15 : 0.05 * ampiezza);
        }

        var sinistra = prima is null ? (0.0, 1.0) : Aggiungi(prima, -scarto, Accento, aDestra: false);
        if (seconda is not null)
        {
            var r = Aggiungi(seconda, scarto, Arancione, destra);
            if (destra)
            {
                var (basso, alto) = Margini(r);
                barre.Axes.SetLimitsY(basso, alto, barre.Axes.Right);
            }
            else
            {
                sinistra = (Math.Min(sinistra.Item1, r.Min), Math.Max(sinistra.Item2, r.Max));
            }
        }
        var (giu, su) = Margini(sinistra);
        barre.Axes.SetLimits(0.4, righe.Count + 0.6, giu, su);
        barre.Axes.Bottom.TickGenerator = LiveView.TacchePerRipetizione(righe.Count);
    }

    private SerieSalvata? _serieFiltrata;
    private SegnaleFiltrato _segnale = SegnaleFiltrato.Vuoto;

    /// <summary>
    /// Posizione dai campioni; accelerazione sempre a 10 Hz, perché senza quel filtro è solo rumore; velocità con il filtro scelto.
    /// </summary>
    private void DisegnaCurve(ScottPlot.Plot traccia, SerieSalvata serie)
    {
        if (_vm is null) return;
        var prima = _vm.CurvaPrima;
        var seconda = _vm.CurvaSeconda is { Id.Length: > 0 } s && s.Id != prima.Id ? s : null;
        bool destra = seconda is not null && seconda.Unita != prima.Unita;
        Stile(traccia, TitoloTraccia, Titolo(NomeCurva(prima), seconda is null ? null : NomeCurva(seconda)), prima.Unita);
        AsseDestro(traccia, destra ? seconda!.Unita : null);
        Curva(traccia, serie, prima.Id, Accento, aDestra: false);
        if (seconda is not null) Curva(traccia, serie, seconda.Id, Arancione, destra);
        // con un altro filtro la velocità a 10 Hz resta sopra, in chiaro, come riferimento
        if (_vm.FiltroScelto.Tipo != TipoFiltro.Hz10 && new[] { prima, seconda }.FirstOrDefault(c => c?.Id == StoricoViewModel.CurvaVelocita) is { } v)
            Linea(traccia, Segnale(serie), Segnale(serie).VelocitaMs, Riferimento, aDestra: destra && v == seconda, spessore: 1.5f);
    }

    private static readonly ScottPlot.Color Riferimento = ScottPlot.Color.FromHex("#E8EAED");

    private SegnaleFiltrato Segnale(SerieSalvata serie)
    {
        if (!ReferenceEquals(_serieFiltrata, serie))
        {
            _segnale = ElaborazioneSegnale.Elabora(serie.Campioni);
            _serieFiltrata = serie;
        }
        return _segnale;
    }

    private static void Linea(ScottPlot.Plot traccia, SegnaleFiltrato s, double[] valori, ScottPlot.Color colore, bool aDestra, float spessore) =>
        Linea(traccia, Enumerable.Range(0, s.Lunghezza).Select(s.Tempo).ToArray(), valori, colore, aDestra, spessore);

    private static void Linea(ScottPlot.Plot traccia, double[] tempi, double[] valori, ScottPlot.Color colore, bool aDestra, float spessore)
    {
        if (tempi.Length < 2) return;
        var linea = traccia.Add.Scatter(tempi, valori);
        linea.MarkerSize = 0;
        linea.LineWidth = spessore;
        linea.Color = colore;
        if (aDestra) linea.Axes.YAxis = traccia.Axes.Right;
    }

    private void Curva(ScottPlot.Plot traccia, SerieSalvata serie, string id, ScottPlot.Color colore, bool aDestra)
    {
        var filtro = _vm?.FiltroScelto.Tipo ?? TipoFiltro.Hz10;
        if (id == StoricoViewModel.CurvaPosizione)
            Linea(traccia, serie.Campioni.Select(c => c.TempoS).ToArray(), serie.Campioni.Select(c => c.PosizioneMm).ToArray(), colore, aDestra, 2);
        else if (id == StoricoViewModel.CurvaVelocita && filtro != TipoFiltro.Hz10)
        {
            var curva = ConfrontoFiltri.Velocita(serie.Campioni, filtro);
            Linea(traccia, curva.TempiS, curva.VelocitaMs, colore, aDestra, 1.5f);
        }
        else
            Linea(traccia, Segnale(serie), id == StoricoViewModel.CurvaVelocita ? Segnale(serie).VelocitaMs : Segnale(serie).AccelerazioneMs2,
                colore, aDestra, 2);
    }

    /// <summary>L'asse di destra solo per una seconda metrica con un'altra unità; senza, niente numeri rimasti da prima.</summary>
    private static void AsseDestro(ScottPlot.Plot plot, string? unita)
    {
        plot.Axes.Right.Label.Text = unita ?? "";
        plot.Axes.Right.TickGenerator = unita is null
            ? new ScottPlot.TickGenerators.NumericManual()
            : new ScottPlot.TickGenerators.NumericAutomatic();
    }

    private string NomeCurva(VoceGrafico v) => v.Id switch
    {
        StoricoViewModel.CurvaVelocita => _vm?.FiltroScelto.Tipo switch
        {
            TipoFiltro.Media5mm => "Velocità media su 5 mm (in chiaro: 10 Hz)",
            TipoFiltro.Grezzo => "Velocità senza filtro (in chiaro: 10 Hz)",
            _ => "Velocità",
        },
        StoricoViewModel.CurvaAccelerazione => "Accelerazione",
        _ => "Posizione",
    };

    private static string Titolo(string? prima, string? seconda) =>
        seconda is null ? prima ?? "" : $"{prima} (blu) e {seconda} (arancione)";
}
