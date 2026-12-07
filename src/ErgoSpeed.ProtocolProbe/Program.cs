using System.Diagnostics;
using System.Globalization;
using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Formati;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Device;
using ErgoSpeed.Device.Diagnostica;
using ErgoSpeed.Device.Protocollo;
using ErgoSpeed.Device.Usb;
using HidSharp;

return (args.FirstOrDefault() ?? "elenca") switch
{
    "elenca" => Elenca(),
    "ascolta" => Ascolta(args[1..]),
    "acquisisci" => await Acquisisci(args[1..]),
    "decodifica" => Decodifica(args[1..]),
    "analizza" => Analizza(args[1..]),
    _ => Uso(),
};

static int Uso()
{
    Console.WriteLine("Uso: ErgoSpeed.ProtocolProbe elenca");
    Console.WriteLine("     ErgoSpeed.ProtocolProbe ascolta [secondi=20] [--invia \"00 xx xx ...\"]");
    Console.WriteLine("     ErgoSpeed.ProtocolProbe acquisisci [secondi=20] [file.csv]");
    Console.WriteLine("     ErgoSpeed.ProtocolProbe decodifica <log del probe> <file.csv>");
    Console.WriteLine("     ErgoSpeed.ProtocolProbe analizza <file.csv>");
    return 1;
}

static int Elenca()
{
    foreach (var d in DeviceList.Local.GetHidDevices())
    {
        string nome;
        try { nome = d.GetProductName(); } catch { nome = "?"; }
        string segno = d.VendorID == ProtocolloErgoSpeed.Vid && d.ProductID == ProtocolloErgoSpeed.Pid ? "   <== ERGOSPEED" : "";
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

    var dispositivo = DeviceList.Local.GetHidDeviceOrNull(ProtocolloErgoSpeed.Vid, ProtocolloErgoSpeed.Pid);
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
        Scrivi($"# sensore {ProtocolloErgoSpeed.Vid:X4}:{ProtocolloErgoSpeed.Pid:X4} in={dispositivo.GetMaxInputReportLength()} out={dispositivo.GetMaxOutputReportLength()}");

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

static async Task<int> Acquisisci(string[] a)
{
    double secondi = a.Length > 0 && double.TryParse(a[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var s) ? s : 20;
    string file = a.Length > 1 ? a[1] : Path.Combine("probe-log", $"acquisizione_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
    var campioni = new List<Campione>();

    await using var sensore = new SensoreUsb(new FornitoreHidSharp(), LogSuFile.Predefinito());
    sensore.StatoCambiato += (_, stato) => Console.WriteLine($"[stato] {stato}");
    sensore.CampioniRicevuti += (_, lotto) => { lock (campioni) campioni.AddRange(lotto); };
    sensore.Collega();

    var attesa = Stopwatch.StartNew();
    while (sensore.Stato != StatoSensore.Collegato && attesa.Elapsed < TimeSpan.FromSeconds(5)) await Task.Delay(50);
    if (sensore.Stato != StatoSensore.Collegato) { Console.WriteLine("Sensore non trovato."); return 2; }

    Console.WriteLine($"Scheda tipo {sensore.TipoScheda?.ToString() ?? "?"}. Acquisizione per {secondi} s: muovi il filo.");
    await sensore.AvviaAsync();
    await Task.Delay(TimeSpan.FromSeconds(secondi));
    await sensore.FermaAsync();

    List<Campione> copia;
    lock (campioni) copia = [.. campioni];
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
    FormatoErgoSpeed.ScriviFileGrezzo(file, copia);
    Console.WriteLine($"{copia.Count} campioni salvati in {Path.GetFullPath(file)}");
    StampaRipetizioni(copia);
    return 0;
}

static int Decodifica(string[] a)
{
    if (a.Length < 2) return Uso();
    var decodificatore = new DecodificatoreReport();
    var campioni = new List<Campione>();
    using (var lettore = File.OpenText(a[0]))
    {
        foreach (var report in LogProbe.LeggiReport(lettore))
        {
            var c = decodificatore.Decodifica(report);
            if (c is not null) campioni.AddRange(c);
        }
    }
    FormatoErgoSpeed.ScriviFileGrezzo(a[1], campioni);
    Console.WriteLine($"{campioni.Count} campioni, {decodificatore.ReportScartati} report scartati → {Path.GetFullPath(a[1])}");
    return 0;
}

static int Analizza(string[] a)
{
    if (a.Length < 1) return Uso();
    IReadOnlyList<Campione> campioni;
    try
    {
        campioni = FormatoErgoSpeed.LeggiFileGrezzo(a[0]);
    }
    catch (Exception e) when (e is FormatException or IOException)
    {
        Console.WriteLine($"Impossibile leggere {a[0]}: {e.Message}");
        return 2;
    }
    Console.WriteLine($"{campioni.Count} campioni, durata {campioni[^1].TempoS - campioni[0].TempoS:F2} s");
    StampaRipetizioni(campioni);
    return 0;
}

static void StampaRipetizioni(IReadOnlyList<Campione> campioni)
{
    var ripetizioni = AnalisiSerie.Analizza(campioni, new ParametriRilevamento(), massaSistemaKg: 0);
    Console.WriteLine($"Ripetizioni: {ripetizioni.Count}");
    foreach (var r in ripetizioni)
    {
        Console.WriteLine($"  {r.Numero}: ampiezza {r.Concentrica.AmpiezzaMm:F0} mm, durata {r.Concentrica.DurataS:F2} s, " +
                          $"Vmedia {r.Concentrica.VelocitaMediaMs:F2} m/s, Vpicco {r.Concentrica.VelocitaPiccoMs:F2} m/s, " +
                          $"MPV {r.Propulsiva.MpvMs:F2} m/s");
    }
}
