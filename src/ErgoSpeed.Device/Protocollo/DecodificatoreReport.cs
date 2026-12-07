using System.Buffers.Binary;
using ErgoSpeed.Analysis;

namespace ErgoSpeed.Device.Protocollo;

/// <summary>
/// Trasforma i report del sensore in campioni. Il tempo è la somma cumulativa degli intervalli (in valore
/// assoluto) dall'ultimo Azzera. Un report con un record non valido viene scartato per intero.
/// </summary>
public sealed class DecodificatoreReport
{
    private long _tickTotali;

    public int ReportScartati { get; private set; }

    public void Azzera()
    {
        _tickTotali = 0;
        ReportScartati = 0;
    }

    public IReadOnlyList<Campione>? Decodifica(ReadOnlySpan<byte> report)
    {
        var dati = report.Length == ProtocolloErgoSpeed.LunghezzaDatiReport + 1 ? report[1..] : report;
        if (dati.Length != ProtocolloErgoSpeed.LunghezzaDatiReport) return Scarta();

        for (int k = 0; k < ProtocolloErgoSpeed.RecordPerReport; k++)
        {
            var record = dati.Slice(k * ProtocolloErgoSpeed.LunghezzaRecord, ProtocolloErgoSpeed.LunghezzaRecord);
            if (record[0] != ProtocolloErgoSpeed.Marcatore) return Scarta();
            if (BinaryPrimitives.ReadInt32LittleEndian(record.Slice(3, 4)) == 0) return Scarta();
        }

        var campioni = new Campione[ProtocolloErgoSpeed.RecordPerReport];
        long tick = _tickTotali;
        for (int k = 0; k < ProtocolloErgoSpeed.RecordPerReport; k++)
        {
            var record = dati.Slice(k * ProtocolloErgoSpeed.LunghezzaRecord, ProtocolloErgoSpeed.LunghezzaRecord);
            int posizione = BinaryPrimitives.ReadInt16LittleEndian(record.Slice(1, 2)); // con segno: -1 = filo sotto lo zero
            int intervallo = BinaryPrimitives.ReadInt32LittleEndian(record.Slice(3, 4));
            tick += Math.Abs((long)intervallo);
            campioni[k] = new Campione(tick / ProtocolloErgoSpeed.FrequenzaClockHz, posizione);
        }
        _tickTotali = tick;
        return campioni;
    }

    private IReadOnlyList<Campione>? Scarta()
    {
        ReportScartati++;
        return null;
    }
}
