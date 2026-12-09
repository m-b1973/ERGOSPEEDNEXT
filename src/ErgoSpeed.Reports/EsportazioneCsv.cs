using System.Text;
using ErgoSpeed.Data;

namespace ErgoSpeed.Reports;

/// <summary>CSV in formato italiano (§14): separatore ';', virgola decimale, UTF-8 con BOM.</summary>
public static class EsportazioneCsv
{
    public static void Ripetizioni(IEnumerable<DatiSessione> sessioni, TextWriter w)
    {
        Riga(w, ColonneReport.Ripetizioni.Select(c => (object?)c.Intestazione));
        foreach (var riga in ColonneReport.Righe(sessioni)) Riga(w, ColonneReport.Ripetizioni.Select(c => (object?)c.Valore(riga)));
    }

    /// <summary>Campioni grezzi (tempo, posizione) di una serie; ArgumentException se la serie non li ha.</summary>
    public static void Campioni(SerieSalvata serie, TextWriter w)
    {
        if (serie.Campioni.Count == 0)
            throw new ArgumentException("questa serie non ha i campioni grezzi: è stata importata da un riepilogo del " +
                                        "vecchio programma.");
        w.WriteLine("Tempo (s);Posizione (mm)");
        foreach (var c in serie.Campioni) Riga(w, [c.TempoS, c.PosizioneMm]);
    }

    /// <summary>Prepara il testo in memoria e scrive il file solo alla fine: se scrivi fallisce, nessun file a metà.</summary>
    public static void Salva(string percorso, Action<TextWriter> scrivi)
    {
        var testo = new StringWriter(FormatoReport.Italiano);
        scrivi(testo);
        File.WriteAllText(percorso, testo.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    public static string Campo(object? valore) => valore switch
    {
        null => "",
        double d => double.IsFinite(d) ? d.ToString("0.######", FormatoReport.Italiano) : "",
        DateTime t => t.ToString("dd/MM/yyyy HH:mm", FormatoReport.Italiano),
        string s => s.IndexOfAny([';', '"', '\r', '\n']) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s,
        _ => Campo(Convert.ToString(valore, FormatoReport.Italiano)),
    };

    private static void Riga(TextWriter w, IEnumerable<object?> valori) => w.WriteLine(string.Join(';', valori.Select(Campo)));
}
