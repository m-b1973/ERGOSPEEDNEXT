using System.Globalization;
using ErgoSpeed.Reports;

namespace ErgoSpeed.App;

/// <summary>Numeri e date per l'interfaccia; un valore mancante (NaN) diventa "–".</summary>
public static class Formato
{
    public static string Num(double valore, string formato) =>
        FormatoReport.Num(valore, formato, CultureInfo.CurrentCulture);

    public static string Data(DateTime d) => d.ToString("dd/MM/yyyy HH:mm", CultureInfo.CurrentCulture);

    public static string Kg(double kg) => $"{Num(kg, "0.#")} kg";
}
