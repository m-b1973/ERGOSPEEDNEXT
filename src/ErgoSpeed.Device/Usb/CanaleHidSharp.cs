using ErgoSpeed.Device.Protocollo;
using HidSharp;

namespace ErgoSpeed.Device.Usb;

public sealed class FornitoreHidSharp : IFornitoreCanale
{
    public ICanaleHid? TryApri()
    {
        var dispositivo = DeviceList.Local.GetHidDeviceOrNull(ProtocolloErgoSpeed.Vid, ProtocolloErgoSpeed.Pid);
        if (dispositivo is null || !dispositivo.TryOpen(out HidStream flusso)) return null;
        return new CanaleHidSharp(flusso, dispositivo.GetMaxInputReportLength(), dispositivo.GetMaxOutputReportLength());
    }
}

internal sealed class CanaleHidSharp(HidStream flusso, int lunghezzaIngresso, int lunghezzaUscita) : ICanaleHid
{
    public void Scrivi(byte[] report)
    {
        var buffer = new byte[lunghezzaUscita];
        Array.Copy(report, buffer, Math.Min(report.Length, buffer.Length));
        flusso.Write(buffer);
    }

    public byte[]? Leggi(int timeoutMs)
    {
        flusso.ReadTimeout = timeoutMs;
        var buffer = new byte[lunghezzaIngresso];
        try
        {
            int letti = flusso.Read(buffer, 0, buffer.Length);
            return buffer[..letti];
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    public void Dispose() => flusso.Dispose();
}
