using System.Windows;
using System.Windows.Controls;

namespace ErgoSpeed.App.Views;

public partial class GuidaView : UserControl
{
    public GuidaView() => InitializeComponent();

    private void VaiAiFiltri(object sender, RoutedEventArgs e) =>
        Pagina.ScrollToVerticalOffset(ParteFiltri.TranslatePoint(new Point(0, 0), (UIElement)Pagina.Content).Y);
}
