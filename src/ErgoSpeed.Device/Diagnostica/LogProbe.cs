namespace ErgoSpeed.Device.Diagnostica;

/// <summary>Legge i report in ingresso dai log di ProtocolProbe (righe "  tempo IN  xx xx ...").</summary>
public static class LogProbe
{
    public static IEnumerable<byte[]> LeggiReport(TextReader lettore)
    {
        string? riga;
        while ((riga = lettore.ReadLine()) is not null)
        {
            int i = riga.IndexOf(" IN ", StringComparison.Ordinal);
            if (i < 0) continue;
            byte[] report;
            try
            {
                report = Esadecimale.Analizza(riga[(i + 4)..].Trim());
            }
            catch (FormatException)
            {
                continue;
            }
            yield return report;
        }
    }
}
