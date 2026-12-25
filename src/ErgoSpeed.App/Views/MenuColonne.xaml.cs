using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using ErgoSpeed.App.ViewModels;

namespace ErgoSpeed.App.Views;

/// <summary>Contenuto del riquadro "Colonne…": spunte per mostrare, trascinamento per ordinare.</summary>
public partial class MenuColonne : UserControl
{
    private const double BordoScorrimento = 24;

    // AltezzaFissa: titolo, pulsante e margini del riquadro
    private const double AltezzaFissa = 120, AltezzaMinima = 150, AltezzaMassima = 420;

    private readonly DispatcherTimer _scorrimento = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private ColonnaVisibile? _premuta, _trascinata;
    private double _partenza;

    public MenuColonne()
    {
        InitializeComponent();
        _scorrimento.Tick += (_, _) => ScorriAiBordi();
    }

    /// <summary>La riga in cima al riquadro, per chi sceglie altro che colonne.</summary>
    public string Istruzione
    {
        get => TestoIstruzione.Text;
        set => TestoIstruzione.Text = value;
    }

    /// <summary>Riquadro accanto al pulsante: può usare quasi tutta l'altezza della finestra.</summary>
    public void AdattaA(double altezzaFinestra) =>
        Scorrimento.MaxHeight = Math.Clamp(altezzaFinestra - AltezzaFissa - 60, AltezzaMinima, 640);

    private SceltaColonne? Scelta => DataContext as SceltaColonne;

    /// <summary>
    /// L'elenco sta nello spazio sopra il pulsante: più alto uscirebbe dallo schermo, coprendo la tabella e lasciando fuori
    /// il fondo dell'elenco e "Torna alle fondamentali".
    /// </summary>
    public void AdattaSopra(FrameworkElement pulsante)
    {
        if (Window.GetWindow(pulsante) is not { } finestra) return;
        double spazio = pulsante.TranslatePoint(new Point(0, 0), finestra).Y - AltezzaFissa;
        Scorrimento.MaxHeight = Math.Clamp(spazio, AltezzaMinima, AltezzaMassima);
    }

    private void AllaPressione(object sender, MouseButtonEventArgs e)
    {
        // dal contenitore della riga: il testo della spunta ha come DataContext la scritta, non la colonna
        var riga = e.OriginalSource is DependencyObject elemento ? Elenco.ContainerFromElement(elemento) : null;
        _premuta = riga is null ? null : Elenco.ItemContainerGenerator.ItemFromContainer(riga) as ColonnaVisibile;
        _partenza = e.GetPosition(Elenco).Y;
    }

    private void AlMovimento(object sender, MouseEventArgs e)
    {
        if (_trascinata is null)
        {
            if (e.LeftButton != MouseButtonState.Pressed) _premuta = null;
            // sotto la soglia resta un clic sulla spunta
            if (_premuta is null ||
                Math.Abs(e.GetPosition(Elenco).Y - _partenza) < SystemParameters.MinimumVerticalDragDistance) return;
            // il mouse passa all'elenco: la spunta sotto il puntatore non scatta al rilascio
            if (!Elenco.CaptureMouse()) return;
            _trascinata = _premuta;
            _trascinata.Trascinata = true;
            _scorrimento.Start();
        }
        PortaA(e.GetPosition(Elenco).Y);
        e.Handled = true;
    }

    private void AlRilascio(object sender, MouseButtonEventArgs e)
    {
        _premuta = null;
        if (_trascinata is null) return;
        e.Handled = true;
        Elenco.ReleaseMouseCapture(); // termina in AllaPerditaDelMouse
    }

    /// <summary>Rilascio, oppure un'altra finestra ha preso il mouse: la colonna resta dov'è arrivata.</summary>
    private void AllaPerditaDelMouse(object sender, MouseEventArgs e)
    {
        // l'evento risale anche dalle spunte, che perdono il mouse proprio quando il trascinamento comincia
        if (e.OriginalSource != Elenco || _trascinata is null) return;
        _scorrimento.Stop();
        _trascinata.Trascinata = false;
        _trascinata = _premuta = null;
        Scelta?.ConfermaOrdine();
    }

    /// <summary>Sposta la voce trascinata finché il puntatore non ha superato la metà delle vicine.</summary>
    private void PortaA(double y)
    {
        if (Scelta is not { } scelta || _trascinata is null) return;
        int i = scelta.Voci.IndexOf(_trascinata);
        while (i > 0 && y < Meta(i - 1)) Scambia(i, --i);
        while (i < scelta.Voci.Count - 1 && y > Meta(i + 1)) Scambia(i, ++i);

        void Scambia(int da, int a)
        {
            scelta.Voci.Move(da, a);
            Elenco.UpdateLayout();
        }
    }

    private double Meta(int indice)
    {
        var riga = (FrameworkElement)Elenco.ItemContainerGenerator.ContainerFromIndex(indice);
        return riga.TranslatePoint(new Point(0, riga.ActualHeight / 2), Elenco).Y;
    }

    /// <summary>Vicino al bordo l'elenco scorre, anche a mouse fermo.</summary>
    private void ScorriAiBordi()
    {
        double y = Mouse.GetPosition(Scorrimento).Y;
        if (y < BordoScorrimento) Scorrimento.LineUp();
        else if (y > Scorrimento.ActualHeight - BordoScorrimento) Scorrimento.LineDown();
        else return;
        Scorrimento.UpdateLayout();
        PortaA(Mouse.GetPosition(Elenco).Y);
    }
}
