using ErgoSpeed.Device.Protocollo;
using HidSharp;

namespace ErgoSpeed.Device.Usb;

public sealed class FornitoreHidSharp : IFornitoreCanale
{
    public ICanaleHid? TryApri()
    {
        var dispositivo = DeviceList.Local.GetHidDeviceOrNull(ProtocolloErgoSpeed.Vid, ProtocolloErgoSpeed.Pid);
        if (dispositivo is null || !dispositivo.TryOpen(out HidStream flusso)) return null;
        return new CanaleHidSharp(flusso, dispositivo.DevicePath,
            dispositivo.GetMaxInputReportLength(), dispositivo.GetMaxOutputReportLength());
    }
}

/// <summary>
/// Rispetta il contratto di ICanaleHid: un timeout di lettura dà null, ogni altro errore di HidSharp (anche il
/// timeout di scrittura) diventa IOException, così SensoreUsb lo tratta come uno scollegamento.
/// </summary>
internal sealed class CanaleHidSharp : ICanaleHid
{
    private const int TimeoutScritturaMs = 500;

    private readonly HidStream _flusso;
    private readonly string _percorso;
    private readonly int _lunghezzaIngresso;
    private readonly int _lunghezzaUscita;

    public CanaleHidSharp(HidStream flusso, string percorso, int lunghezzaIngresso, int lunghezzaUscita)
    {
        _flusso = flusso;
        _percorso = percorso;
        _lunghezzaIngresso = lunghezzaIngresso;
        _lunghezzaUscita = lunghezzaUscita;
        _flusso.WriteTimeout = TimeoutScritturaMs;
    }

    public void Scrivi(byte[] report)
    {
        var buffer = new byte[_lunghezzaUscita];
        Array.Copy(report, buffer, Math.Min(report.Length, buffer.Length));
        try
        {
            _flusso.Write(buffer);
        }
        catch (Exception e) when (e is not IOException)
        {
            throw new IOException($"Scrittura verso il sensore non riuscita: {e.Message}", e);
        }
    }

    public byte[]? Leggi(int timeoutMs)
    {
        var buffer = new byte[_lunghezzaIngresso];
        try
        {
            _flusso.ReadTimeout = timeoutMs;
            int letti = _flusso.Read(buffer, 0, buffer.Length);
            return buffer[..letti];
        }
        catch (TimeoutException)
        {
            return null;
        }
        catch (Exception e) when (e is not IOException)
        {
            throw new IOException($"Lettura dal sensore non riuscita: {e.Message}", e);
        }
    }

    public bool Presente() =>
        DeviceList.Local.GetHidDevices(ProtocolloErgoSpeed.Vid, ProtocolloErgoSpeed.Pid)
            .Any(d => string.Equals(d.DevicePath, _percorso, StringComparison.OrdinalIgnoreCase));

    public void Dispose() => _flusso.Dispose();
}
