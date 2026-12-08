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
        string cartella = Cartella(archivio);
        var ultima = Directory.Exists(cartella)
            ? Directory.GetFiles(cartella, Prefisso + "*.db").Order(StringComparer.Ordinal).LastOrDefault()
            : null;
        if (ultima is not null && DataDa(ultima) is { } data && adesso - data < TimeSpan.FromDays(1)) return null;
        return Crea(archivio, adesso);
    }

    /// <summary>Crea subito una copia (backup manuale) e tiene le ultime DaConservare.</summary>
    public static string Crea(Archivio archivio, DateTime adesso)
    {
        string cartella = Cartella(archivio);
        Directory.CreateDirectory(cartella);
        string file = Path.Combine(cartella,
            Prefisso + adesso.ToString(FormatoNome, CultureInfo.InvariantCulture) + ".db");
        if (File.Exists(file)) return file;
        archivio.CopiaIn(file);
        var esistenti = Directory.GetFiles(cartella, Prefisso + "*.db").Order(StringComparer.Ordinal).ToList();
        foreach (var vecchio in esistenti.SkipLast(DaConservare)) File.Delete(vecchio);
        return file;
    }

    public static string Cartella(Archivio archivio) =>
        Path.Combine(Path.GetDirectoryName(archivio.PercorsoDb)!, "backup");

    private static DateTime? DataDa(string percorso)
    {
        string nome = Path.GetFileNameWithoutExtension(percorso);
        return DateTime.TryParseExact(nome[Prefisso.Length..], FormatoNome, CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var data) ? data : null;
    }
}
