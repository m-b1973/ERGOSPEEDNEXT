using System.Diagnostics;
using System.Globalization;
using ErgoSpeed.Device.Diagnostica;
using HidSharp;

const int Vid = 0x0461, Pid = 0x0020;

return (args.FirstOrDefault() ?? "elenca") switch
{
    "elenca" => Elenca(),
    "ascolta" => Ascolta(args[1..]),
    _ => Uso(),
};

static int Uso()
{
    Console.WriteLine("Uso: ErgoSpeed.ProtocolProbe elenca");
    Console.WriteLine("     ErgoSpeed.ProtocolProbe ascolta [secondi=20] [--invia \"00 xx xx ...\"]");
    Console.WriteLine("     (in --invia il primo byte è l'ID del report, di solito 00)");
    return 1;
}

static int Elenca()
{
    foreach (var d in DeviceList.Local.GetHidDevices())
    {
        string nome;
        try { nome = d.GetProductName(); } catch { nome = "?"; }
        string segno = d.VendorID == Vid && d.ProductID == Pid ? "   <== ERGOSPEED" : "";
        Console.WriteLine($"{d.VendorID:X4}:{d.ProductID:X4}  {nome}  in={d.GetMaxInputReportLength()} " +
                          $"out={d.GetMaxOutputReportLength()} feature={d.GetMaxFeatureReportLength()}{segno}");
        Console.WriteLine($"    {d.DevicePath}");
    }
    return 0;
}

static int Ascolta(string[] a)
{
    double secondi = 20;
    byte[]? invia = null;
    for (int i = 0; i < a.Length; i++)
    {
        if (a[i] == "--invia" && i + 1 < a.Length) invia = Esadecimale.Analizza(a[++i]);
        else if (double.TryParse(a[i], NumberStyles.Float, CultureInfo.InvariantCulture, out var s)) secondi = s;
    }

    var dispositivo = DeviceList.Local.GetHidDeviceOrNull(Vid, Pid);
    if (dispositivo is null) { Console.WriteLine("Sensore 0461:0020 non trovato."); return 2; }
    if (!dispositivo.TryOpen(out HidStream flusso)) { Console.WriteLine("Impossibile aprire il sensore."); return 3; }

    Directory.CreateDirectory("probe-log");
    string file = Path.Combine("probe-log", $"probe_{DateTime.Now:yyyyMMdd_HHmmss}.log");
    using var log = new StreamWriter(file);
    void Scrivi(string riga) { Console.WriteLine(riga); log.WriteLine(riga); }

    using (flusso)
    {
        flusso.ReadTimeout = 500;
        var orologio = Stopwatch.StartNew();
        Scrivi($"# sensore {Vid:X4}:{Pid:X4} in={dispositivo.GetMaxInputReportLength()} out={dispositivo.GetMaxOutputReportLength()}");

        if (invia is not null)
        {
            var report = new byte[dispositivo.GetMaxOutputReportLength()];
            Array.Copy(invia, report, Math.Min(invia.Length, report.Length));
            flusso.Write(report);
            Scrivi($"{orologio.Elapsed.TotalSeconds,10:F4} OUT {Esadecimale.Formatta(report)}");
        }

        var buffer = new byte[dispositivo.GetMaxInputReportLength()];
        int conteggio = 0;
        while (orologio.Elapsed.TotalSeconds < secondi)
        {
            try
            {
                int letti = flusso.Read(buffer, 0, buffer.Length);
                conteggio++;
                Scrivi($"{orologio.Elapsed.TotalSeconds,10:F4} IN  {Esadecimale.Formatta(buffer.AsSpan(0, letti))}");
            }
            catch (TimeoutException)
            {
                // nessun report in 500 ms: si continua ad ascoltare
            }
        }
        Scrivi($"# fine: {conteggio} report in {secondi} s");
    }
    Console.WriteLine($"Log salvato in {Path.GetFullPath(file)}");
    return 0;
}
