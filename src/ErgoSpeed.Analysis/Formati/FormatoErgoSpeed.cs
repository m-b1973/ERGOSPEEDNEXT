using System.Globalization;
using System.Text;

namespace ErgoSpeed.Analysis.Formati;

/// <summary>File grezzi del vecchio ErgoSpeed: riga "Ergo01;", riga dei nomi, poi Tempo;Posizione;Velocita;dt.</summary>
public static class FormatoErgoSpeed
{
    public const string Intestazione = "Ergo01";

    /// <summary>Apre il file in sola lettura con codifica Windows-1252.</summary>
    public static IReadOnlyList<Campione> LeggiFileGrezzo(string percorso)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        using var flusso = new FileStream(percorso, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var lettore = new StreamReader(flusso, Encoding.GetEncoding(1252));
        return LeggiGrezzo(lettore);
    }

    public static IReadOnlyList<Campione> LeggiGrezzo(TextReader lettore)
    {
        var prima = lettore.ReadLine();
        if (prima is null || !prima.TrimStart().StartsWith(Intestazione, StringComparison.Ordinal))
            throw new FormatException("File non compatibile: manca l'intestazione Ergo01.");
        lettore.ReadLine(); // nomi delle colonne

        var campioni = new List<Campione>();
        double ultimoTempo = double.NegativeInfinity;
        string? riga;
        while ((riga = lettore.ReadLine()) is not null)
        {
            var parti = riga.Split(';');
            // tutte e 4 le colonne: un'ultima riga troncata può avere un numero tagliato a metà
            if (parti.Length < 4 || string.IsNullOrWhiteSpace(parti[3])) continue;
            if (!double.TryParse(parti[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var tempo)) continue;
            if (!double.TryParse(parti[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var posizione)) continue;
            if (!double.IsFinite(tempo) || !double.IsFinite(posizione)) continue;
            if (tempo <= ultimoTempo) continue;
            campioni.Add(new Campione(tempo, posizione));
            ultimoTempo = tempo;
        }

        if (campioni.Count == 0)
            throw new FormatException("File non compatibile: nessun campione valido.");
        return campioni;
    }
}
