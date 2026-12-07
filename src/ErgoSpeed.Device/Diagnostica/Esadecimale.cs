namespace ErgoSpeed.Device.Diagnostica;

public static class Esadecimale
{
    public static string Formatta(ReadOnlySpan<byte> dati) =>
        string.Join(' ', dati.ToArray().Select(b => b.ToString("X2")));

    public static byte[] Analizza(string testo)
    {
        var pulito = new string(testo.Where(c => c is not (' ' or '-' or ':')).ToArray());
        if (pulito.Length % 2 != 0)
            throw new FormatException("Numero di cifre esadecimali dispari.");
        return Convert.FromHexString(pulito); // FormatException se ci sono caratteri non validi
    }
}
