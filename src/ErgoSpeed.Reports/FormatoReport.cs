using System.Globalization;

namespace ErgoSpeed.Reports;

/// <summary>Numeri e date dei report sempre in italiano; un valore mancante (NaN) diventa "–".</summary>
public static class FormatoReport
{
    public static CultureInfo Italiano { get; } = CultureInfo.GetCultureInfo("it-IT");

    public static string Num(double valore, string formato) =>
        double.IsFinite(valore) ? valore.ToString(formato, Italiano) : "–";

    public static string Data(DateTime d) => d.ToString("dd/MM/yyyy", Italiano);

    public static string DataOra(DateTime d) => d.ToString("dd/MM/yyyy HH:mm", Italiano);

    public static string Kg(double kg) => double.IsFinite(kg) ? $"{Num(kg, "0.#")} kg" : "–";
}
