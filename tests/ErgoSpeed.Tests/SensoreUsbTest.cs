using System.Diagnostics;
using ErgoSpeed.Analysis;
using ErgoSpeed.Device;
using ErgoSpeed.Device.Usb;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public class SensoreUsbTest
{
    private static SensoreUsb Crea(IFornitoreCanale fornitore, LogInMemoria? log = null) =>
        new(fornitore, log, intervalloRicerca: TimeSpan.FromMilliseconds(10));

    private static async Task Attendi(Func<bool> condizione, string cosa)
    {
        var orologio = Stopwatch.StartNew();
        while (!condizione())
        {
            if (orologio.Elapsed > TimeSpan.FromSeconds(3)) Assert.Fail($"Timeout in attesa di: {cosa}");
            await Task.Delay(10);
        }
    }

    [Fact]
    public async Task Collega_InviaTEDELeggeIlTipoDiScheda()
    {
        var canale = new CanaleFinto();
        await using var sensore = Crea(new FornitoreFinto(canale));

        sensore.Collega();
        await Attendi(() => sensore.Stato == StatoSensore.Collegato, "collegato");

        Assert.Equal(3, sensore.TipoScheda);
        Assert.Equal(new[] { "$T", "$D" }, canale.Comandi());
    }

    [Fact]
    public async Task SensoreAssenteAllInizio_VieneTrovatoAiTentativiSuccessivi()
    {
        var fornitore = new FornitoreFinto(null, null, new CanaleFinto());
        await using var sensore = Crea(fornitore);

        sensore.Collega();
        await Attendi(() => sensore.Stato == StatoSensore.Collegato, "collegato");

        Assert.True(fornitore.Tentativi >= 3);
    }

    [Fact]
    public async Task Avvia_InviaTEFEDecodificaICampioni()
    {
        var canale = new CanaleFinto { FlussoDopoAvvio = [ReportReali.Dati1, ReportReali.Dati2] };
        await using var sensore = Crea(new FornitoreFinto(canale));
        var ricevuti = new List<Campione>();
        sensore.CampioniRicevuti += (_, lotto) => { lock (ricevuti) ricevuti.AddRange(lotto); };
        sensore.Collega();
        await Attendi(() => sensore.Stato == StatoSensore.Collegato, "collegato");

        await sensore.AvviaAsync();
        await Attendi(() => { lock (ricevuti) return ricevuti.Count == 16; }, "16 campioni");

        Assert.Equal(StatoSensore.Acquisizione, sensore.Stato);
        Assert.Equal(Enumerable.Range(310, 16).Reverse().Select(p => (double)p), ricevuti.Select(c => c.PosizioneMm));
        Assert.Equal(18130 / 12e6, ricevuti[0].TempoS, 12);
        Assert.Equal(new[] { "$T", "$D", "$T", "$F" }, canale.Comandi());
    }

    [Fact]
    public async Task ReportNonDiDatiDuranteLAcquisizione_ScartatoEAnnotato()
    {
        var log = new LogInMemoria();
        var canale = new CanaleFinto { FlussoDopoAvvio = [ReportReali.RispostaIdentificazione, ReportReali.Dati1] };
        await using var sensore = Crea(new FornitoreFinto(canale), log);
        var ricevuti = new List<Campione>();
        sensore.CampioniRicevuti += (_, lotto) => { lock (ricevuti) ricevuti.AddRange(lotto); };
        sensore.Collega();
        await Attendi(() => sensore.Stato == StatoSensore.Collegato, "collegato");

        await sensore.AvviaAsync();
        await Attendi(() => { lock (ricevuti) return ricevuti.Count == 8; }, "8 campioni");

        Assert.Equal(325, ricevuti[0].PosizioneMm);
        Assert.Equal(18130 / 12e6, ricevuti[0].TempoS, 12);
        Assert.Contains(log.Righe, r => r.Contains("scartato", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Ferma_InviaTETornaCollegato()
    {
        var canale = new CanaleFinto();
        await using var sensore = Crea(new FornitoreFinto(canale));
        sensore.Collega();
        await Attendi(() => sensore.Stato == StatoSensore.Collegato, "collegato");
        await sensore.AvviaAsync();

        await sensore.FermaAsync();

        Assert.Equal(StatoSensore.Collegato, sensore.Stato);
        Assert.Equal("$T", canale.Comandi()[^1]);
    }

    [Fact]
    public async Task ScollegamentoDuranteLAcquisizione_NonCollegatoPoiRicollegaSenzaRiavviare()
    {
        var log = new LogInMemoria();
        var primo = new CanaleFinto { FlussoDopoAvvio = [ReportReali.Dati1, null] };
        var secondo = new CanaleFinto();
        await using var sensore = Crea(new FornitoreFinto(primo, secondo), log);
        var stati = new List<StatoSensore>();
        sensore.StatoCambiato += (_, s) => { lock (stati) stati.Add(s); };
        sensore.Collega();
        await Attendi(() => sensore.Stato == StatoSensore.Collegato, "collegato");

        await sensore.AvviaAsync();
        await Attendi(() => { lock (stati) return stati.Count >= 4; }, "ricollegamento");

        Assert.Equal(new[] { StatoSensore.Collegato, StatoSensore.Acquisizione, StatoSensore.NonCollegato, StatoSensore.Collegato },
            stati.Take(4));
        Assert.Equal(StatoSensore.Collegato, sensore.Stato);
        Assert.True(primo.Smaltito);
        Assert.Equal(new[] { "$T", "$D" }, secondo.Comandi());
        Assert.Contains(log.Righe, r => r.Contains("scollegato", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task AvviaSenzaSensore_ErroreChiaro()
    {
        await using var sensore = Crea(new FornitoreFinto());
        sensore.Collega();

        var errore = await Assert.ThrowsAsync<InvalidOperationException>(() => sensore.AvviaAsync());

        Assert.Contains("non collegato", errore.Message);
    }

    [Fact]
    public async Task ChiusuraDuranteLaRicerca_TerminaSubito()
    {
        var sensore = Crea(new FornitoreFinto());
        sensore.Collega();
        await Task.Delay(50);

        var orologio = Stopwatch.StartNew();
        await sensore.DisposeAsync();

        Assert.True(orologio.Elapsed < TimeSpan.FromSeconds(1));
        Assert.Equal(StatoSensore.NonCollegato, sensore.Stato);
    }

    [Fact]
    public async Task EccezioneInChiAscolta_IlCicloContinua()
    {
        var canale = new CanaleFinto { FlussoDopoAvvio = [ReportReali.Dati1, ReportReali.Dati2] };
        await using var sensore = Crea(new FornitoreFinto(canale), new LogInMemoria());
        int lotti = 0;
        sensore.CampioniRicevuti += (_, _) =>
        {
            if (Interlocked.Increment(ref lotti) == 1) throw new InvalidOperationException("errore di chi ascolta");
        };
        sensore.Collega();
        await Attendi(() => sensore.Stato == StatoSensore.Collegato, "collegato");

        await sensore.AvviaAsync();

        await Attendi(() => Volatile.Read(ref lotti) == 2, "secondo lotto");
    }

    [Fact]
    public async Task TimeoutDiScritturaAllAvvio_ErroreChiaroENessunaAcquisizione()
    {
        var canale = new CanaleFinto { EccezioneSuAvvio = new TimeoutException("scrittura scaduta") };
        await using var sensore = Crea(new FornitoreFinto(canale));
        sensore.Collega();
        await Attendi(() => sensore.Stato == StatoSensore.Collegato, "collegato");

        await Assert.ThrowsAsync<InvalidOperationException>(() => sensore.AvviaAsync());
        await sensore.FermaAsync();

        Assert.Equal(StatoSensore.Collegato, sensore.Stato);
        Assert.Equal("$T", canale.Comandi()[^1]);
        Assert.Equal(2, canale.Comandi().Count(c => c == "$T"));   // FermaAsync non invia altro: non era in acquisizione
    }

    [Fact]
    public async Task AvviaDueVolte_IlSecondoNonFaNiente()
    {
        var canale = new CanaleFinto();
        await using var sensore = Crea(new FornitoreFinto(canale));
        sensore.Collega();
        await Attendi(() => sensore.Stato == StatoSensore.Collegato, "collegato");

        await sensore.AvviaAsync();
        await sensore.AvviaAsync();

        Assert.Equal(new[] { "$T", "$D", "$T", "$F" }, canale.Comandi());
    }

    [Fact]
    public async Task FermaMentreUnLottoVieneConsegnato_CollegatoArrivaDopoIlLotto()
    {
        var canale = new CanaleFinto { FlussoDopoAvvio = [ReportReali.Dati1] };
        await using var sensore = Crea(new FornitoreFinto(canale));
        var eventi = new List<string>();
        using var entrato = new ManualResetEventSlim();
        using var via = new ManualResetEventSlim();
        sensore.CampioniRicevuti += (_, _) =>
        {
            entrato.Set();
            via.Wait(TimeSpan.FromSeconds(2));
            lock (eventi) eventi.Add("campioni");
        };
        sensore.StatoCambiato += (_, s) => { lock (eventi) eventi.Add(s.ToString()); };
        sensore.Collega();
        await Attendi(() => sensore.Stato == StatoSensore.Collegato, "collegato");
        await sensore.AvviaAsync();
        Assert.True(entrato.Wait(TimeSpan.FromSeconds(3)));

        var ferma = Task.Run(() => sensore.FermaAsync());
        await Task.Delay(100);
        via.Set();
        await ferma;

        lock (eventi) Assert.Equal(new[] { "Collegato", "Acquisizione", "campioni", "Collegato" }, eventi);
    }

    [Fact]
    public async Task UltimoReportDopoStop_NonVieneLettoComeIdentificazione()
    {
        var canale = new CanaleFinto { UltimoReportDopoStop = true };
        await using var sensore = Crea(new FornitoreFinto(canale));

        sensore.Collega();
        await Attendi(() => sensore.Stato == StatoSensore.Collegato, "collegato");

        Assert.Equal(3, sensore.TipoScheda);
    }

    [Fact]
    public async Task ScollegamentoSilenzioso_RilevatoControllandoLaPresenza()
    {
        var primo = new CanaleFinto { FlussoDopoAvvio = [ReportReali.Dati1] };
        var secondo = new CanaleFinto();
        await using var sensore = Crea(new FornitoreFinto(primo, secondo));
        var stati = new List<StatoSensore>();
        sensore.StatoCambiato += (_, s) => { lock (stati) stati.Add(s); };
        int campioni = 0;
        sensore.CampioniRicevuti += (_, lotto) => Interlocked.Add(ref campioni, lotto.Count);
        sensore.Collega();
        await Attendi(() => sensore.Stato == StatoSensore.Collegato, "collegato");
        await sensore.AvviaAsync();
        await Attendi(() => Volatile.Read(ref campioni) == 8, "8 campioni");

        primo.Collegato = false;

        await Attendi(() => { lock (stati) return stati.Count >= 4; }, "ricollegamento");
        Assert.Equal(new[] { StatoSensore.Collegato, StatoSensore.Acquisizione, StatoSensore.NonCollegato, StatoSensore.Collegato },
            stati.Take(4));
        Assert.True(primo.Smaltito);
    }

    [Fact]
    public async Task UltimoReportDopoStopAllAvvio_NonEntraNellaSerie()
    {
        var canale = new CanaleFinto { UltimoReportDopoStop = true, FlussoDopoAvvio = [ReportReali.Dati2] };
        await using var sensore = Crea(new FornitoreFinto(canale));
        var ricevuti = new List<Campione>();
        sensore.CampioniRicevuti += (_, lotto) => { lock (ricevuti) ricevuti.AddRange(lotto); };
        sensore.Collega();
        await Attendi(() => sensore.Stato == StatoSensore.Collegato, "collegato");

        await sensore.AvviaAsync();
        await Attendi(() => { lock (ricevuti) return ricevuti.Count >= 8; }, "8 campioni");
        await Task.Delay(50);

        lock (ricevuti)
        {
            Assert.Equal(8, ricevuti.Count);
            Assert.Equal(317, ricevuti[0].PosizioneMm);
            Assert.Equal(18120 / 12e6, ricevuti[0].TempoS, 12);
        }
    }

    [Fact]
    public async Task ChiusuraDoppia_NessunErrore_CollegaDopoLaChiusuraVieta()
    {
        var sensore = Crea(new FornitoreFinto(new CanaleFinto()));
        sensore.Collega();
        await Attendi(() => sensore.Stato == StatoSensore.Collegato, "collegato");

        await sensore.DisposeAsync();
        var errore = await Record.ExceptionAsync(() => sensore.DisposeAsync().AsTask());

        Assert.Null(errore);
        Assert.Throws<ObjectDisposedException>(() => sensore.Collega());
    }

    [Fact]
    public async Task MoltiReportScartati_NelLogSoloIPrimiVentiEUnRiepilogo()
    {
        var log = new LogInMemoria();
        var flusso = Enumerable.Repeat<byte[]?>(ReportReali.RispostaIdentificazione, 30).Append(ReportReali.Dati1).ToList();
        var canale = new CanaleFinto { FlussoDopoAvvio = flusso };
        await using var sensore = Crea(new FornitoreFinto(canale), log);
        int campioni = 0;
        sensore.CampioniRicevuti += (_, lotto) => Interlocked.Add(ref campioni, lotto.Count);
        sensore.Collega();
        await Attendi(() => sensore.Stato == StatoSensore.Collegato, "collegato");

        await sensore.AvviaAsync();
        await Attendi(() => Volatile.Read(ref campioni) == 8, "8 campioni");
        await sensore.FermaAsync();

        Assert.Equal(20, log.Righe.Count(r => r.StartsWith("Report scartato:", StringComparison.Ordinal)));
        Assert.Contains(log.Righe, r => r.Contains("30") && r.Contains("scartati", StringComparison.OrdinalIgnoreCase));
    }
}
