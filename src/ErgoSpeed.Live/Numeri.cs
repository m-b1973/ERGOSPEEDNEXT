using System.Globalization;

namespace ErgoSpeed.Live;

public static class Numeri
{
    /// <summary>Legge un numero scritto con la virgola o con il punto decimale ("82,5" o "82.5").</summary>
    public static bool ProvaLeggi(string? testo, out double valore)
    {
        valore = 0;
        if (string.IsNullOrWhiteSpace(testo)) return false;
        string normalizzato = testo.Trim().Replace(',', '.');
        return double.TryParse(normalizzato, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                   CultureInfo.InvariantCulture, out valore)
               && double.IsFinite(valore);
    }
}
