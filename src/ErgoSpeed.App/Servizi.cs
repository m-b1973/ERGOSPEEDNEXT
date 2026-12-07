using System.IO;
using ErgoSpeed.Data;
using ErgoSpeed.Device;
using ErgoSpeed.Device.Diagnostica;
using ErgoSpeed.Device.Usb;
using ErgoSpeed.Live;

namespace ErgoSpeed.App;

/// <summary>Oggetti condivisi dall'applicazione, creati una volta all'avvio.</summary>
public sealed record Servizi(Archivio Archivio, ISensore Sensore, string? FileSimulatore, ILogDiagnostica Log, string? Avviso)
{
    public static Servizi Crea(string[] argomenti, ILogDiagnostica log)
    {
        var archivio = Archivio.Predefinito();
        archivio.Inizializza();
        try
        {
            if (Backup.SeNecessario(archivio, DateTime.Now) is { } copia) log.Scrivi($"Backup creato: {copia}");
        }
        catch (Exception e)
        {
            log.Scrivi($"Backup non riuscito: {e.Message}");
        }

        var opzioni = OpzioniAvvio.Leggi(argomenti);
        string? simulatore = opzioni.FileSimulatore ?? archivio.LeggiPreferenze().SimulatoreFile;
        string? avviso = null;
        if (simulatore is not null)
        {
            try
            {
                log.Scrivi($"Simulatore: {simulatore} (velocità ×{opzioni.Velocita}).");
                return new Servizi(archivio, SensoreSimulato.DaFile(simulatore, opzioni.Velocita), simulatore, log, null);
            }
            catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException)
            {
                log.Scrivi($"Simulatore non disponibile ({simulatore}): {e.Message}");
                avviso = $"Il file del simulatore non si può leggere ({e.Message}): si usa il sensore USB.";
            }
        }

        var usb = new SensoreUsb(new FornitoreHidSharp(), log);
        usb.Collega();
        return new Servizi(archivio, usb, null, log, avviso);
    }
}
