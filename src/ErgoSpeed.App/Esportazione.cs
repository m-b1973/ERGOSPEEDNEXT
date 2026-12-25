using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace ErgoSpeed.App;

/// <summary>Finestra "Salva con nome", salvataggio con messaggio di esito e apertura del PDF.</summary>
public static class Esportazione
{
    public const string FiltroPdf = "PDF (*.pdf)|*.pdf";
    public const string FiltroExcel = "Excel (*.xlsx)|*.xlsx";
    public const string FiltroCsv = "CSV (*.csv)|*.csv";

    /// <summary>Chiede dove salvare e salva; null se l'utente annulla, altrimenti il messaggio da mostrare.</summary>
    public static (string Testo, bool Errore)? Salva(string titolo, string filtro, string nomeProposto, Action<string> salva,
        bool apri)
    {
        var dialogo = new SaveFileDialog
        {
            Title = titolo,
            Filter = filtro,
            FileName = nomeProposto,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            AddExtension = true,
            OverwritePrompt = true,
        };
        if (dialogo.ShowDialog() != true) return null;
        string percorso = dialogo.FileName;
        try
        {
            salva(percorso);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SqliteException or ArgumentException
                                      or KeyNotFoundException)
        {
            string consiglio = e is IOException ? " Se il file è aperto in un altro programma, chiudilo e riprova." : "";
            return ($"File non salvato: {e.Message}{consiglio}", true);
        }
        if (apri) Apri(percorso);
        return ($"Salvato: {percorso}", false);
    }

    /// <summary>Apre la cartella in Esplora file, creandola se non c'è.</summary>
    public static void ApriCartella(string cartella)
    {
        Directory.CreateDirectory(cartella);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{cartella}\"") { UseShellExecute = true });
    }

    private static void Apri(string percorso)
    {
        try
        {
            Process.Start(new ProcessStartInfo(percorso) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            // nessun programma associato ai PDF: il file è comunque salvato e il messaggio lo dice
        }
    }
}
