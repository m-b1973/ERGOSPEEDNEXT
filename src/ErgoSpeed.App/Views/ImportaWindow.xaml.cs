using System.Windows;
using ErgoSpeed.App.ViewModels;

namespace ErgoSpeed.App.Views;

public partial class ImportaWindow : Window
{
    public ImportaWindow(ImportaViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        vm.Chiudi += (_, riuscita) => DialogResult = riuscita;
    }
}
