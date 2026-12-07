using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using ErgoSpeed.App.ViewModels;

namespace ErgoSpeed.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private bool _chiusuraPronta;

    public MainWindow(MainViewModel vm)
    {
        InitializeComponent();
        DataContext = _vm = vm;
        PreviewKeyDown += AlTasto;
        Closing += AllaChiusura;
    }

    /// <summary>Barra spaziatrice: avvia o ferma la serie; Ctrl+Z: annulla l'ultima ripetizione (§13). Mai mentre si scrive.</summary>
    private void AlTasto(object sender, KeyEventArgs e)
    {
        if (_vm.SezioneSelezionata.Contenuto is not LiveViewModel live) return;
        if (Keyboard.FocusedElement is TextBoxBase or ComboBox or ComboBoxItem) return;
        // tasto tenuto premuto: la ripetizione automatica fermerebbe la serie appena avviata
        if (e.IsRepeat && (e.Key == Key.Space || e.Key == Key.Z))
        {
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.None)
        {
            Esegui(live.AvviaFermaCommand);
            e.Handled = true;
        }
        else if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control)
        {
            Esegui(live.AnnullaUltimaCommand);
            e.Handled = true;
        }
    }

    private static void Esegui(ICommand comando)
    {
        if (comando.CanExecute(null)) comando.Execute(null);
    }

    /// <summary>Una serie in corso viene fermata e salvata prima di chiudere.</summary>
    private async void AllaChiusura(object? sender, CancelEventArgs e)
    {
        if (_chiusuraPronta || !_vm.Live.SerieInCorso) return;
        e.Cancel = true;
        await _vm.Live.FermaSeInCorsoAsync();
        _chiusuraPronta = true;
        // lo stop può finire senza una vera attesa: Close() chiamato dentro Closing verrebbe ignorato da WPF
        _ = Dispatcher.InvokeAsync(Close);
    }
}
