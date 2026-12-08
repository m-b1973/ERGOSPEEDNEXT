using System.Globalization;
using System.Text;
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Analysis.Formati;

public enum TipoFileVecchio { Sconosciuto, Grezzo, Riepilogo }

/// <summary>Una riga del riepilogo: misure del vecchio programma, propulsive non disponibili (NaN).</summary>
public sealed record RigaRiepilogo(string Nome, string Esercizio, double CaricoKg, Ripetizione Misure, string? Nota);

public sealed record RiepilogoVecchio(DateTime? DataOra, IReadOnlyList<RigaRiepilogo> Righe);

/// <summary>
/// File di riepilogo del vecchio ErgoSpeed (Windows-1252): riga "gg mm aaaa;hh:mm:ss;", intestazioni, poi una riga per
/// ripetizione con concentrica ed eccentrica (Durata, Spost mm, Vmedia e Vmax in mm/s, TdiVmax s, SdiVmax mm).
/// </summary>
public static class FormatoRiepilogo
{
    private const string InizioIntestazioni = "Nome;Esercizio;Carico";

    /// <summary>Guarda le prime due righe, senza modificare il file.</summary>
    public static TipoFileVecchio Riconosci(string percorso)
    {
        using var lettore = Apri(percorso);
        string? prima = lettore.ReadLine();
        if (prima is null) return TipoFileVecchio.Sconosciuto;
        if (prima.TrimStart().StartsWith(FormatoErgoSpeed.Intestazione, StringComparison.Ordinal)) return TipoFileVecchio.Grezzo;
        string? seconda = lettore.ReadLine();
        return seconda is not null && seconda.TrimStart().StartsWith(InizioIntestazioni, StringComparison.OrdinalIgnoreCase)
            ? TipoFileVecchio.Riepilogo
            : TipoFileVecchio.Sconosciuto;
    }

    public static RiepilogoVecchio LeggiFile(string percorso)
    {
        using var lettore = Apri(percorso);
        return Leggi(lettore);
    }

    public static RiepilogoVecchio Leggi(TextReader lettore)
    {
        string? prima = lettore.ReadLine();
        string? seconda = lettore.ReadLine();
        if (seconda is null || !seconda.TrimStart().StartsWith(InizioIntestazioni, StringComparison.OrdinalIgnoreCase))
            throw new FormatException("File non compatibile: non è un riepilogo di ErgoSpeed.");

        DateTime? dataOra = null;
        var testata = (prima ?? "").Split(';');
        if (testata.Length >= 2 && DateTime.TryParseExact($"{testata[0].Trim()} {testata[1].Trim()}", "dd MM yyyy HH:mm:ss",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            dataOra = d;

        var righe = new List<RigaRiepilogo>();
        string? riga;
        while ((riga = lettore.ReadLine()) is not null)
        {
            if (Leggi(riga) is { } letta) righe.Add(letta);
        }
        if (righe.Count == 0) throw new FormatException("File non compatibile: nessuna ripetizione nel riepilogo.");
        return new RiepilogoVecchio(dataOra, righe);
    }

    private static RigaRiepilogo? Leggi(string riga)
    {
        var p = riga.Split(';');
        if (p.Length < 17) return null;
        var v = new double[17];
        for (int i = 2; i < 17; i++)
        {
            if (i == 3) continue;
            if (!double.TryParse(p[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]) || !double.IsFinite(v[i]))
                return null;
        }
        if (!int.TryParse(p[3].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int numero)) return null;

        var concentrica = new MisureFase(VersoFase.Concentrica, v[4], Math.Abs(v[6]), v[5], Math.Abs(v[7]) / 1000,
            Math.Abs(v[8]) / 1000, v[9], Math.Abs(v[10]));
        var eccentrica = new MisureFase(VersoFase.Eccentrica, double.NaN, Math.Abs(v[12]), v[11], Math.Abs(v[13]) / 1000,
            Math.Abs(v[14]) / 1000, v[15], Math.Abs(v[16]));
        var propulsive = new MisurePropulsive(double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN);
        string? nota = p.Length > 17 && !string.IsNullOrWhiteSpace(p[17]) ? p[17].Trim() : null;
        return new RigaRiepilogo(p[0].Trim(), p[1].Trim(), v[2], new Ripetizione(numero, concentrica, propulsive, eccentrica), nota);
    }

    private static StreamReader Apri(string percorso)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var flusso = new FileStream(percorso, FileMode.Open, FileAccess.Read, FileShare.Read);
        return new StreamReader(flusso, Encoding.GetEncoding(1252));
    }
}
