using System.Windows;
using ErgoSpeed.App.ViewModels;

namespace ErgoSpeed.App.Views;

public partial class CorrezioneSerieWindow : Window
{
    public CorrezioneSerieWindow(CorrezioneSerieViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        vm.Chiudi += (_, riuscita) => DialogResult = riuscita;
    }
}
