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

    /// <summary>
    /// Campioni grezzi di una serie con dt dal campione precedente, velocità grezza (Δposizione/dt, in m/s, senza
    /// filtri: negativa in discesa) e massa corporea della sessione su ogni riga; il primo campione ha dt e velocità vuoti.
    /// ArgumentException se la serie non ha campioni.
    /// </summary>
    public static void Campioni(SerieSalvata serie, double massaCorporeaKg, TextWriter w)
    {
        if (serie.Campioni.Count == 0)
            throw new ArgumentException("questa serie non ha i campioni grezzi: è stata importata da un riepilogo del " +
                                        "vecchio programma.");
        w.WriteLine("Tempo (s);Posizione (mm);dt (s);Velocità (m/s);Massa corporea (kg)");
        for (int i = 0; i < serie.Campioni.Count; i++)
        {
            var c = serie.Campioni[i];
            if (i == 0) { Riga(w, [c.TempoS, c.PosizioneMm, null, null, massaCorporeaKg]); continue; }
            var p = serie.Campioni[i - 1];
            double dt = c.TempoS - p.TempoS;
            double? v = dt > 0 ? (c.PosizioneMm - p.PosizioneMm) / 1000.0 / dt : null;
            Riga(w, [c.TempoS, c.PosizioneMm, dt, v, massaCorporeaKg]);
        }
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
