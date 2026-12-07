namespace ErgoSpeed.Device.Protocollo;

/// <summary>Protocollo USB del sensore ErgoSpeed (vedi docs/protocollo/note-protocollo.md).</summary>
public static class ProtocolloErgoSpeed
{
    public const int Vid = 0x0461;
    public const int Pid = 0x0020;
    public const double FrequenzaClockHz = 12_000_000;
    public const byte Marcatore = 0x24;
    public const int RecordPerReport = 8;
    public const int LunghezzaRecord = 8;
    public const int LunghezzaDatiReport = RecordPerReport * LunghezzaRecord;

    /// <summary>Report di uscita: ID 00, '$', lettera, sei zeri.</summary>
    public static byte[] Comando(char lettera) => [0x00, Marcatore, (byte)lettera, 0, 0, 0, 0, 0, 0];

    public static readonly byte[] Avvio = Comando('F');
    public static readonly byte[] Stop = Comando('T');
    public static readonly byte[] Identificazione = Comando('D');

    /// <summary>
    /// Se il report è la risposta a $D restituisce il tipo di scheda (secondo byte dei dati), altrimenti null.
    /// I report di dati hanno il marcatore anche all'inizio del secondo record; la risposta a $D no.
    /// </summary>
    public static int? TipoScheda(ReadOnlySpan<byte> report)
    {
        var dati = report.Length == LunghezzaDatiReport + 1 ? report[1..] : report;
        if (dati.Length != LunghezzaDatiReport || dati[0] != Marcatore) return null;
        if (dati[LunghezzaRecord] == Marcatore) return null;
        return dati[1];
    }
}
