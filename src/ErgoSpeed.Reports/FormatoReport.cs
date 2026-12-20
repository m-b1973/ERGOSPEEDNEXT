using System.Globalization;

namespace ErgoSpeed.Reports;

/// <summary>Numeri e date dei report sempre in italiano; un valore mancante (NaN) diventa "–".</summary>
public static class FormatoReport
{
    public static CultureInfo Italiano { get; } = CultureInfo.GetCultureInfo("it-IT");

    public static string Num(double valore, string formato) =>
        Num(valore, formato, Italiano);

    /// <summary>Un valore negativo che si arrotonda a zero si scrive senza il meno ("0", non "-0").</summary>
    public static string Num(double valore, string formato, CultureInfo cultura)
    {
        if (!double.IsFinite(valore)) return "–";
        string testo = valore.ToString(formato, cultura);
        return valore < 0 && !testo.Any(c => c is >= '1' and <= '9') ? 0.0.ToString(formato, cultura) : testo;
    }

    public static string Data(DateTime d) => d.ToString("dd/MM/yyyy", Italiano);

    public static string DataOra(DateTime d) => d.ToString("dd/MM/yyyy HH:mm", Italiano);

    public static string Kg(double kg) => double.IsFinite(kg) ? $"{Num(kg, "0.#")} kg" : "–";
}
