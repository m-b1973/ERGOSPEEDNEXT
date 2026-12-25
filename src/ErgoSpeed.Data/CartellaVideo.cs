namespace ErgoSpeed.Data;

/// <summary>La cartella dove stanno i video delle serie: copia con un nome che dice a quale serie appartengono.</summary>
public static class CartellaVideo
{
    public static readonly IReadOnlyList<string> Estensioni =
        [".mp4", ".mov", ".m4v", ".avi", ".mkv", ".wmv", ".webm", ".3gp", ".mts", ".m2ts", ".mpg", ".mpeg"];

    public static string Predefinita =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "ErgoSpeed Next");

    public static bool EVideo(string percorso) =>
        Estensioni.Contains(Path.GetExtension(percorso), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Mette il video nella cartella con il nome dato (senza estensione) e restituisce il percorso. L'originale resta dov'è;
    /// un file che sta già nella cartella non si copia e tiene il suo nome. Non sovrascrive mai: aggiunge (2), (3)…
    /// </summary>
    public static async Task<string> AggiungiAsync(string origine, string cartella, string nome, CancellationToken annulla = default)
    {
        if (!EVideo(origine)) throw new ArgumentException($"«{Path.GetFileName(origine)}» non è un video riconosciuto.");
        origine = Path.GetFullPath(origine);
        if (Dentro(origine, cartella)) return origine;

        Directory.CreateDirectory(cartella);
        // la copia ha un nome provvisorio finché non è completa: un'interruzione non lascia un video a metà
        TogliAbbandonati(cartella);
        string provvisorio = Path.Combine(cartella, $"{PrefissoProvvisorio}{Guid.NewGuid():N}.parziale");
        try
        {
            await using (var da = new FileStream(origine, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, useAsync: true))
            await using (var a = new FileStream(provvisorio, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 20, useAsync: true))
                await da.CopyToAsync(a, 1 << 20, annulla).ConfigureAwait(false);
            string estensione = Path.GetExtension(origine).ToLowerInvariant();
            for (int n = 1; ; n++)
            {
                string destinazione = Path.Combine(cartella, (n == 1 ? nome : $"{nome} ({n})") + estensione);
                if (File.Exists(destinazione)) continue;
                File.Move(provvisorio, destinazione);
                return destinazione;
            }
        }
        catch
        {
            File.Delete(provvisorio);
            throw;
        }
    }

    private const string PrefissoProvvisorio = "ergospeed-";

    /// <summary>Copie a metà lasciate da una chiusura del programma durante la copia (più vecchie di un giorno).</summary>
    private static void TogliAbbandonati(string cartella)
    {
        foreach (string file in Directory.GetFiles(cartella, PrefissoProvvisorio + "*.parziale"))
        {
            try
            {
                if (File.GetLastWriteTimeUtc(file) < DateTime.UtcNow.AddDays(-1)) File.Delete(file);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // resta lì: si riprova al prossimo video
            }
        }
    }

    /// <summary>
    /// Dov'è adesso il video: al percorso salvato, oppure con lo stesso nome nella cartella attuale (cartella spostata o
    /// archivio portato su un altro PC). Null se non si trova.
    /// </summary>
    public static string? Trova(string percorso, string cartella)
    {
        if (File.Exists(percorso)) return percorso;
        string qui = Path.Combine(cartella, Path.GetFileName(percorso));
        return File.Exists(qui) ? qui : null;
    }

    private static bool Dentro(string file, string cartella) =>
        file.StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(cartella)) + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);
}
