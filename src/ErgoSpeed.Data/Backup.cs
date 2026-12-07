using System.Globalization;

namespace ErgoSpeed.Data;

/// <summary>Backup giornaliero (specifica §12): copia in &lt;cartella del db&gt;\backup, si tengono le ultime 10.</summary>
public static class Backup
{
    public const int DaConservare = 10;
    private const string Prefisso = "ergospeed_";
    private const string FormatoNome = "yyyyMMdd_HHmmss";

    /// <summary>Crea una copia se l'ultima ha più di un giorno. Restituisce il file creato, oppure null.</summary>
    public static string? SeNecessario(Archivio archivio, DateTime adesso)
    {
        if (!File.Exists(archivio.PercorsoDb)) return null;
        string cartella = Path.Combine(Path.GetDirectoryName(archivio.PercorsoDb)!, "backup");
        Directory.CreateDirectory(cartella);

        var esistenti = Directory.GetFiles(cartella, Prefisso + "*.db").Order(StringComparer.Ordinal).ToList();
        if (esistenti.Count > 0 && DataDa(esistenti[^1]) is { } ultima && adesso - ultima < TimeSpan.FromDays(1))
            return null;

        string file = Path.Combine(cartella,
            Prefisso + adesso.ToString(FormatoNome, CultureInfo.InvariantCulture) + ".db");
        archivio.CopiaIn(file);
        esistenti.Add(file);
        foreach (var vecchio in esistenti.Order(StringComparer.Ordinal).SkipLast(DaConservare)) File.Delete(vecchio);
        return file;
    }

    private static DateTime? DataDa(string percorso)
    {
        string nome = Path.GetFileNameWithoutExtension(percorso);
        return DateTime.TryParseExact(nome[Prefisso.Length..], FormatoNome, CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var data) ? data : null;
    }
}
