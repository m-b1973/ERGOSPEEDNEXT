using System.IO;
using ErgoSpeed.App.ViewModels;
using ErgoSpeed.Data;
using ErgoSpeed.Reports;
using Microsoft.Win32;

namespace ErgoSpeed.App;

/// <summary>Scelta, copia e proprietà dei file video delle serie, per lo Storico e l'Analisi video.</summary>
internal static class VideoSuDisco
{
    public const double FotogrammiPredefiniti = 30;

    /// <summary>I file scelti dall'utente; vuoto se rinuncia.</summary>
    public static IReadOnlyList<string> Scegli(RiepilogoSerie serie)
    {
        var dialogo = new OpenFileDialog
        {
            Title = $"Video della serie {serie.Ordine}: {serie.NomeEsercizio}, {Formato.Kg(serie.CaricoKg)}",
            Filter = $"Video|{string.Join(';', CartellaVideo.Estensioni.Select(x => "*" + x))}",
            Multiselect = true,
        };
        return dialogo.ShowDialog() == true ? dialogo.FileNames : [];
    }

    /// <summary>Copia un video nella cartella dei video e lo collega alla serie.</summary>
    public static async Task CollegaAsync(Archivio archivio, RiepilogoSessione sessione, RiepilogoSerie serie, string origine) =>
        archivio.CollegaVideo(serie.Id,
            await CartellaVideo.AggiungiAsync(origine, archivio.LeggiCartellaVideo(), NomeFile.Video(sessione, serie)));

    /// <summary>Fotogrammi al secondo come li legge Windows (in millesimi); null se non li conosce.</summary>
    public static double? FotogrammiAlSecondo(string percorso) =>
        Proprieta(percorso, "System.Video.FrameRate") / 1000 is { } fps and >= 1 and <= 2000 ? fps : null;

    /// <summary>Di quanto girare l'immagine, in senso orario: i telefoni tenuti in verticale lo scrivono nel file, ma il lettore non ne tiene conto.</summary>
    public static int Orientamento(string percorso) =>
        Proprieta(percorso, "System.Video.Orientation") is { } gradi and (90 or 180 or 270) ? (int)gradi : 0;

    private static double? Proprieta(string percorso, string nome)
    {
        try
        {
            if (Type.GetTypeFromProgID("Shell.Application") is not { } tipo) return null;
            dynamic shell = Activator.CreateInstance(tipo)!;
            dynamic? file = shell.NameSpace(Path.GetDirectoryName(percorso))?.ParseName(Path.GetFileName(percorso));
            object? valore = file?.ExtendedProperty(nome);
            return valore is null ? null : Convert.ToDouble(valore);
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException
                                      or InvalidCastException or FormatException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
