using System.Windows;
using System.Windows.Threading;
using ErgoSpeed.App.ViewModels;
using ErgoSpeed.Device.Diagnostica;

namespace ErgoSpeed.App;

public partial class App : Application
{
    private readonly LogSuFile _log = LogSuFile.Predefinito();
    private Servizi? _servizi;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += AlErroreNonGestito;
        _log.Scrivi("Avvio di ErgoSpeed Next.");
        try
        {
            _servizi = Servizi.Crea(e.Args, _log);
        }
        catch (Exception ex)
        {
            _log.Scrivi($"Avvio non riuscito: {ex}");
            MessageBox.Show($"Impossibile avviare ErgoSpeed Next: {ex.Message}\n\nIl dettaglio è nel log in {_log.Cartella}.",
                "ErgoSpeed Next", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }
        var finestra = new MainWindow(new MainViewModel(_servizi));
        MainWindow = finestra;
        finestra.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            // su un altro thread: DisposeAsync riprende dopo gli await sul thread grafico, che qui è fermo in Wait
            if (_servizi is { } servizi)
                Task.Run(() => servizi.Sensore.DisposeAsync().AsTask()).Wait(TimeSpan.FromSeconds(2));
        }
        catch (Exception ex)
        {
            _log.Scrivi($"Chiusura del sensore non riuscita: {ex.Message}");
        }
        _log.Scrivi("Chiusura di ErgoSpeed Next.");
        base.OnExit(e);
    }

    private void AlErroreNonGestito(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _log.Scrivi($"Errore non gestito: {e.Exception}");
        MessageBox.Show($"Errore imprevisto: {e.Exception.Message}\n\nIl dettaglio è nel log in {_log.Cartella}.",
            "ErgoSpeed Next", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
