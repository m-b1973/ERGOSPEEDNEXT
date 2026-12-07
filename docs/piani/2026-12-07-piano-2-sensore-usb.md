# ErgoSpeed Next — Piano 2: lettura del sensore USB vero

> **Per chi esegue il piano (agenti):** SKILL RICHIESTA: usare superpowers:subagent-driven-development (consigliata) oppure superpowers:executing-plans per eseguire il piano un task alla volta. I passi usano le caselle (`- [ ]`) per tenere traccia dell'avanzamento.

**Obiettivo:** il nuovo programma deve leggere il sensore ErgoSpeed reale:
- trovarlo e identificarlo;
- avviare e fermare l'acquisizione con i comandi `$F` e `$T`;
- decodificare i report in campioni;
- sopravvivere allo scollegamento e ricollegarsi da solo;
- annotare nel log i dati anomali.

Il piano si chiude con un collaudo sul sensore vero, confrontando i risultati con quelli del vecchio programma.

**Architettura:**
- **`DecodificatoreReport`** trasforma i report HID da 65 byte in `Campione`. È pura logica, testata sui report reali catturati.
- **`SensoreUsb`** implementa `ISensore` sopra un'astrazione `ICanaleHid`. Nei test un canale finto si comporta come il sensore (risponde a `$D`, emette i dati dopo `$F`, simula lo scollegamento); in produzione `CanaleHidSharp` usa HidSharp.
- **Log:** un piccolo `ILogDiagnostica` scrive in `%LOCALAPPDATA%\ErgoSpeedNext\log\`.
- **Probe:** `ErgoSpeed.ProtocolProbe` riceve tre comandi nuovi per il collaudo: `acquisisci`, `decodifica` e `analizza`.

**Tecnologie:** .NET 10 (`net10.0`), C#, xUnit, HidSharp 2.6.4.

**Documenti da leggere:**
- **Specifica:** `docs/specifiche/2026-12-07-ergospeed-next-design.md`, in particolare §5.
- **Protocollo:** `docs/protocollo/note-protocollo.md`, che descrive il formato dei report e i comandi verificati.

Tutti i comandi si eseguono in PowerShell o in bash dalla cartella `C:\Users\matte\Desktop\Spinitalia\ErgoSpeedNext`. Si lavora sul branch `piano-2`, creato da `main`.

## Vincoli globali

- **Mai scrivere, spostare o cancellare** nella cartella `C:\Users\matte\Desktop\Spinitalia\ergospeed_2023`.
- **Piattaforma:** .NET 10, C#, Windows 10/11 a 64 bit. Niente ActiveX/COM. Funziona offline.
- **Sensore:** HID VID `0x0461`, PID `0x0020`.
  - **Report in ingresso:** 65 byte (ID `00` + 8 record da 8 byte). Ogni record contiene: marcatore `0x24`, posizione uint16 little-endian in mm, intervallo int32 little-endian in tick a 12 MHz con segno (verso), un byte di riempimento.
  - **Report in uscita:** 9 byte: ID `00`, `$`, una lettera, sei zeri.
- **Comandi consentiti:** `$T` (stop), `$D` (identificazione), `$F` (avvio). Non inviare al sensore nessun altro comando.
- **Tempi dei campioni:** in secondi dall'avvio dell'acquisizione, calcolati come somma cumulativa di |intervallo| / 12 000 000. Sempre strettamente crescenti.
- **Collegamento:** il sensore si cerca ogni 2 secondi finché non viene trovato (specifica §5.3).
- **Log:** in `%LOCALAPPDATA%\ErgoSpeedNext\log\`. Una scrittura fallita nel log non deve mai interrompere l'acquisizione.
- **Lingua:** messaggi per l'utente in italiano.
- **Commit:** ogni messaggio di commit termina con la riga `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Cose da controllare in revisione

1. **Report non di dati durante l'acquisizione.** Esempi: la risposta a `$D` che arriva in ritardo, o un report corrotto con un marcatore diverso da `0x24`. Il report va scartato per intero, annotato nel log e non deve far avanzare il tempo. Test nei Task 1 e 4.
2. **Scollegamento del cavo durante l'acquisizione.** Nessun crash. Lo stato passa a `NonCollegato`; al ricollegamento torna `Collegato` **senza** ripartire da solo (la serie interrotta la gestisce il piano 3). Test nel Task 4.
3. **Avvio senza sensore collegato.** `AvviaAsync` dà un errore chiaro e non resta bloccata. Test nel Task 4.
4. **Report di lunghezza inattesa** (64 byte senza ID, o troncati). I 64 byte si accettano, le altre lunghezze si scartano. Test nel Task 1.
5. **Cartella del log non scrivibile.** Nessuna eccezione verso chi chiama. Test nel Task 3.

---

## Struttura dei file

```
src/ErgoSpeed.Analysis/Formati/FormatoErgoSpeed.cs     (modifica) + scrittura dei file grezzi
src/ErgoSpeed.Device/Protocollo/ProtocolloErgoSpeed.cs  costanti, comandi, riconoscimento della risposta a $D
src/ErgoSpeed.Device/Protocollo/DecodificatoreReport.cs report → campioni
src/ErgoSpeed.Device/Diagnostica/LogDiagnostica.cs      ILogDiagnostica, LogSuFile, LogNullo
src/ErgoSpeed.Device/Diagnostica/LogProbe.cs            lettura dei log del probe (righe IN)
src/ErgoSpeed.Device/Usb/ICanaleHid.cs                  ICanaleHid, IFornitoreCanale
src/ErgoSpeed.Device/Usb/SensoreUsb.cs                  ISensore sul sensore reale
src/ErgoSpeed.Device/Usb/CanaleHidSharp.cs              canale e fornitore con HidSharp
src/ErgoSpeed.ProtocolProbe/Program.cs                  (sostituito) + acquisisci, decodifica, analizza
tests/ErgoSpeed.Tests/Supporto/ReportReali.cs           report reali catturati il 7/12/2026
tests/ErgoSpeed.Tests/Supporto/FintiUsb.cs              CanaleFinto, FornitoreFinto, LogInMemoria
tests/ErgoSpeed.Tests/DecodificatoreReportTest.cs
tests/ErgoSpeed.Tests/ScritturaFormatoTest.cs
tests/ErgoSpeed.Tests/LogSuFileTest.cs
tests/ErgoSpeed.Tests/SensoreUsbTest.cs
tests/ErgoSpeed.Tests/LogProbeTest.cs
docs/protocollo/note-protocollo.md                      (modifica) esito del collaudo
```

---

### Task 1: Protocollo e decodificatore dei report

**File:**
- Creare: `src/ErgoSpeed.Device/Protocollo/ProtocolloErgoSpeed.cs`
- Creare: `src/ErgoSpeed.Device/Protocollo/DecodificatoreReport.cs`
- Creare: `tests/ErgoSpeed.Tests/Supporto/ReportReali.cs`
- Test: `tests/ErgoSpeed.Tests/DecodificatoreReportTest.cs`

**Interfacce:**
- Usa: `Campione` (`ErgoSpeed.Analysis`); `Esadecimale.Analizza` (`ErgoSpeed.Device.Diagnostica`).
- Produce (namespace `ErgoSpeed.Device.Protocollo`):
  - la classe statica `ProtocolloErgoSpeed`, con le costanti `Vid`, `Pid`, `FrequenzaClockHz = 12_000_000`, `Marcatore = 0x24`, `RecordPerReport = 8`, `LunghezzaRecord = 8`, `LunghezzaDatiReport = 64`;
  - in `ProtocolloErgoSpeed`, il metodo `byte[] Comando(char lettera)`, i campi `Avvio`, `Stop`, `Identificazione` e il metodo `int? TipoScheda(ReadOnlySpan<byte> report)`;
  - la classe `DecodificatoreReport`, con `IReadOnlyList<Campione>? Decodifica(ReadOnlySpan<byte> report)`, `int ReportScartati` e `void Azzera()`;
  - per i test (namespace `ErgoSpeed.Tests.Supporto`): `ReportReali.Dati1`, `Dati2`, `Riposo`, `RispostaIdentificazione`, tutti `byte[]` da 65 byte.

Valori attesi, calcolati dai report reali:
- **`Dati1`:** posizioni da 325 a 318, primo intervallo −18130 tick, totale 144 538 tick (0,012044833 s).
- **`Dati2`:** posizioni da 317 a 310, totale cumulativo 290 496 tick (0,024208 s).
- **`Riposo`** da solo: posizione 8 per 8 volte, 2 687 097 + 7 × 2 687 095 = 21 496 762 tick (1,7913968 s).

- [ ] **Passo 1: creare il branch e i report reali per i test**

```powershell
git switch -c piano-2
```

`tests/ErgoSpeed.Tests/Supporto/ReportReali.cs`:

```csharp
using ErgoSpeed.Device.Diagnostica;

namespace ErgoSpeed.Tests.Supporto;

/// <summary>Report reali del sensore (ID 00 + 64 byte), catturati il 7/12/2026 con ProtocolProbe e USBPcap.</summary>
public static class ReportReali
{
    public static byte[] Dati1 => Esadecimale.Analizza(
        "00 24 45 01 2E B9 FF FF 07 24 44 01 A8 B9 FF FF 0F 24 43 01 66 B9 FF FF AE 24 42 01 F8 B8 FF FF " +
        "58 24 41 01 71 B9 FF FF 30 24 40 01 9D B9 FF FF 12 24 3F 01 92 B9 FF FF 88 24 3E 01 92 B9 FF FF 4F");

    public static byte[] Dati2 => Esadecimale.Analizza(
        "00 24 3D 01 38 B9 FF FF 07 24 3C 01 CC B8 FF FF 0F 24 3B 01 CC B8 FF FF AE 24 3A 01 A0 B8 FF FF " +
        "58 24 39 01 69 B8 FF FF 30 24 38 01 95 B8 FF FF 12 24 37 01 A0 B8 FF FF 88 24 36 01 CC B8 FF FF 4F");

    public static byte[] Riposo => Esadecimale.Analizza(
        "00 24 08 00 79 00 29 00 07 24 08 00 77 00 29 00 0F 24 08 00 77 00 29 00 AE 24 08 00 77 00 29 00 " +
        "58 24 08 00 77 00 29 00 30 24 08 00 77 00 29 00 12 24 08 00 77 00 29 00 88 24 08 00 77 00 29 00 4F");

    /// <summary>Risposta al comando $D: "Scheda tipo 3". Non è un report di dati.</summary>
    public static byte[] RispostaIdentificazione => Esadecimale.Analizza(
        "00 24 03 5F 29 4E 02 49 07 08 09 0A 0B 0C 0D 0E 0F B0 51 B0 31 0C 08 11 AA 03 18 02 F1 08 01 11 " +
        "58 24 1A 24 DA 0C CA 05 30 AB 32 5A C5 21 CF 74 12 88 25 40 1C 48 37 40 80 5A 00 67 15 40 91 00 4F");
}
```

- [ ] **Passo 2: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/DecodificatoreReportTest.cs`:

```csharp
using ErgoSpeed.Device.Protocollo;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public class DecodificatoreReportTest
{
    [Fact]
    public void ReportDiDati_OttoCampioniConPosizioniETempiCumulativi()
    {
        var campioni = new DecodificatoreReport().Decodifica(ReportReali.Dati1);

        Assert.NotNull(campioni);
        Assert.Equal(new double[] { 325, 324, 323, 322, 321, 320, 319, 318 }, campioni.Select(c => c.PosizioneMm));
        Assert.Equal(18130 / 12e6, campioni[0].TempoS, 12);
        Assert.Equal(144538 / 12e6, campioni[^1].TempoS, 12);
        Assert.True(campioni.Zip(campioni.Skip(1)).All(c => c.Second.TempoS > c.First.TempoS));
    }

    [Fact]
    public void ReportConsecutivi_IlTempoProsegue()
    {
        var decodificatore = new DecodificatoreReport();
        decodificatore.Decodifica(ReportReali.Dati1);

        var secondo = decodificatore.Decodifica(ReportReali.Dati2)!;

        Assert.Equal(317, secondo[0].PosizioneMm);
        Assert.Equal(290496 / 12e6, secondo[^1].TempoS, 12);
    }

    [Fact]
    public void ReportDaFermo_PosizioneCostanteETempoCheAvanza()
    {
        var campioni = new DecodificatoreReport().Decodifica(ReportReali.Riposo)!;

        Assert.All(campioni, c => Assert.Equal(8, c.PosizioneMm));
        Assert.Equal(21496762 / 12e6, campioni[^1].TempoS, 9);
    }

    [Fact]
    public void RispostaIdentificazione_ScartataSenzaFarAvanzareIlTempo()
    {
        var decodificatore = new DecodificatoreReport();

        Assert.Null(decodificatore.Decodifica(ReportReali.RispostaIdentificazione));
        Assert.Equal(1, decodificatore.ReportScartati);
        Assert.Equal(18130 / 12e6, decodificatore.Decodifica(ReportReali.Dati1)![0].TempoS, 12);
    }

    [Fact]
    public void ReportDa64ByteSenzaId_Accettato()
    {
        var campioni = new DecodificatoreReport().Decodifica(ReportReali.Dati1.AsSpan(1));

        Assert.NotNull(campioni);
        Assert.Equal(325, campioni[0].PosizioneMm);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(63)]
    [InlineData(66)]
    public void LunghezzaInattesa_Scartato(int lunghezza)
    {
        var decodificatore = new DecodificatoreReport();

        Assert.Null(decodificatore.Decodifica(new byte[lunghezza]));
        Assert.Equal(1, decodificatore.ReportScartati);
    }

    [Fact]
    public void IntervalloZero_ReportScartato()
    {
        var report = ReportReali.Dati1;
        // quarto record (byte 25-32 del report): intervallo a zero
        report[28] = 0; report[29] = 0; report[30] = 0; report[31] = 0;

        Assert.Null(new DecodificatoreReport().Decodifica(report));
    }

    [Fact]
    public void Azzera_IlTempoRiparteDaZero()
    {
        var decodificatore = new DecodificatoreReport();
        decodificatore.Decodifica(ReportReali.Dati1);
        decodificatore.Decodifica(ReportReali.RispostaIdentificazione);

        decodificatore.Azzera();

        Assert.Equal(0, decodificatore.ReportScartati);
        Assert.Equal(18120 / 12e6, decodificatore.Decodifica(ReportReali.Dati2)![0].TempoS, 12);
    }

    [Fact]
    public void TipoScheda_RiconosceSoloLaRispostaIdentificazione()
    {
        Assert.Equal(3, ProtocolloErgoSpeed.TipoScheda(ReportReali.RispostaIdentificazione));
        Assert.Null(ProtocolloErgoSpeed.TipoScheda(ReportReali.Dati1));
        Assert.Null(ProtocolloErgoSpeed.TipoScheda(new byte[5]));
    }

    [Fact]
    public void Comandi_NoveByteConIdDollaroELettera()
    {
        Assert.Equal(new byte[] { 0x00, 0x24, 0x46, 0, 0, 0, 0, 0, 0 }, ProtocolloErgoSpeed.Avvio);
        Assert.Equal(new byte[] { 0x00, 0x24, 0x54, 0, 0, 0, 0, 0, 0 }, ProtocolloErgoSpeed.Stop);
        Assert.Equal(new byte[] { 0x00, 0x24, 0x44, 0, 0, 0, 0, 0, 0 }, ProtocolloErgoSpeed.Identificazione);
    }
}
```

- [ ] **Passo 3: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~DecodificatoreReportTest"`
Atteso: la compilazione fallisce, perché lo spazio dei nomi `ErgoSpeed.Device.Protocollo` non esiste ancora.

- [ ] **Passo 4: scrivere l'implementazione**

`src/ErgoSpeed.Device/Protocollo/ProtocolloErgoSpeed.cs`:

```csharp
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
```

`src/ErgoSpeed.Device/Protocollo/DecodificatoreReport.cs`:

```csharp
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
            int posizione = BinaryPrimitives.ReadUInt16LittleEndian(record.Slice(1, 2));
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
```

- [ ] **Passo 5: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~DecodificatoreReportTest"`
Atteso: 13 test superati (la `Theory` conta come 4).

- [ ] **Passo 6: commit**

```powershell
git add -A
git commit -m "Protocollo del sensore e decodificatore dei report HID" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 2: Scrittura dei file grezzi nel formato del vecchio ErgoSpeed

**File:**
- Modificare: `src/ErgoSpeed.Analysis/Formati/FormatoErgoSpeed.cs` (aggiungere due metodi)
- Test: `tests/ErgoSpeed.Tests/ScritturaFormatoTest.cs`

**Interfacce:**
- Usa: `FormatoErgoSpeed.LeggiGrezzo` e `FormatoErgoSpeed.LeggiFileGrezzo` (piano 1).
- Produce:
  - `FormatoErgoSpeed.ScriviGrezzo(TextWriter, IReadOnlyList<Campione>)`;
  - `FormatoErgoSpeed.ScriviFileGrezzo(string percorso, IReadOnlyList<Campione>)`.
- **Formato scritto:**
  - riga 1: `Ergo01;`;
  - riga 2: i nomi delle colonne;
  - poi una riga per campione: `tempo;posizione;velocità;dt`, con tempo in s (6 decimali), posizione in mm, velocità in mm/s (4 decimali) e dt in s (7 decimali);
  - il dt ha segno negativo quando la posizione scende, come nel vecchio formato.

- [ ] **Passo 1: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/ScritturaFormatoTest.cs`:

```csharp
using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Formati;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public class ScritturaFormatoTest
{
    private static IReadOnlyList<Campione> AndataERitorno(IReadOnlyList<Campione> campioni)
    {
        var scrittore = new StringWriter();
        FormatoErgoSpeed.ScriviGrezzo(scrittore, campioni);
        return FormatoErgoSpeed.LeggiGrezzo(new StringReader(scrittore.ToString()));
    }

    [Fact]
    public void ScritturaELettura_StessiCampioni()
    {
        Campione[] campioni = [new(0.0015108, 325), new(0.003, 324), new(0.0045, 325), new(0.2284, 325)];

        var riletti = AndataERitorno(campioni);

        Assert.Equal(campioni.Length, riletti.Count);
        for (int i = 0; i < campioni.Length; i++)
        {
            Assert.Equal(campioni[i].PosizioneMm, riletti[i].PosizioneMm);
            Assert.Equal(campioni[i].TempoS, riletti[i].TempoS, 6);
        }
    }

    [Fact]
    public void Intestazione_ESegnoDelDtSecondoIlVerso()
    {
        var scrittore = new StringWriter();

        FormatoErgoSpeed.ScriviGrezzo(scrittore, [new(0.001, 325), new(0.002, 324), new(0.003, 325)]);

        var righe = scrittore.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.StartsWith("Ergo01;", righe[0]);
        Assert.StartsWith("-", righe[3].Split(';')[3].Trim());   // 325 → 324: scende
        Assert.DoesNotContain("-", righe[4].Split(';')[3]);      // 324 → 325: sale
    }

    [Fact]
    public void RegistrazioneReale_SopravviveAScritturaELettura()
    {
        var originali = FormatoErgoSpeed.LeggiFileGrezzo(Percorsi.Dati("registrazione_2024-11-02.csv"));

        var riletti = AndataERitorno(originali);

        Assert.Equal(originali.Count, riletti.Count);
        Assert.Equal(originali.Select(c => c.PosizioneMm), riletti.Select(c => c.PosizioneMm));
    }

    [Fact]
    public void ScriviFileGrezzo_CreaUnFileLeggibile()
    {
        string percorso = Path.Combine(Path.GetTempPath(), $"ergospeed-test-{Guid.NewGuid():N}.csv");
        try
        {
            FormatoErgoSpeed.ScriviFileGrezzo(percorso, [new(0.01, 100), new(0.02, 101)]);

            Assert.Equal(2, FormatoErgoSpeed.LeggiFileGrezzo(percorso).Count);
        }
        finally
        {
            File.Delete(percorso);
        }
    }
}
```

- [ ] **Passo 2: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~ScritturaFormatoTest"`
Atteso: la compilazione fallisce, perché `ScriviGrezzo` e `ScriviFileGrezzo` non esistono ancora.

- [ ] **Passo 3: scrivere l'implementazione**

In `src/ErgoSpeed.Analysis/Formati/FormatoErgoSpeed.cs`, aggiungere dentro la classe `FormatoErgoSpeed`, dopo `LeggiGrezzo`:

```csharp
    /// <summary>Scrive il file (ASCII, leggibile anche dal vecchio programma) sovrascrivendolo se esiste.</summary>
    public static void ScriviFileGrezzo(string percorso, IReadOnlyList<Campione> campioni)
    {
        using var scrittore = new StreamWriter(percorso, append: false, new UTF8Encoding(false));
        ScriviGrezzo(scrittore, campioni);
    }

    public static void ScriviGrezzo(TextWriter scrittore, IReadOnlyList<Campione> campioni)
    {
        var c = CultureInfo.InvariantCulture;
        scrittore.Write(Intestazione + ";\n");
        scrittore.Write("Tempo         ;             Posizione     ;             Velocita      ;             dt\n");
        for (int i = 0; i < campioni.Count; i++)
        {
            double t = campioni[i].TempoS, p = campioni[i].PosizioneMm;
            double dt = i == 0 ? t : t - campioni[i - 1].TempoS;
            double dp = i == 0 ? 0 : p - campioni[i - 1].PosizioneMm;
            double velocita = dt > 0 ? dp / dt : 0;
            double dtConSegno = dp < 0 ? -dt : dt;
            scrittore.Write(string.Create(c,
                $"{t:F6} ; {p:0} ; {velocita:F4} ; {dtConSegno:F7}\n"));
        }
    }
```

- [ ] **Passo 4: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~ScritturaFormatoTest|FullyQualifiedName~FormatoErgoSpeedTest"`
Atteso: tutti superati (4 nuovi più i 4 esistenti del lettore).

- [ ] **Passo 5: commit**

```powershell
git add -A
git commit -m "Scrittura dei file grezzi nel formato del vecchio ErgoSpeed" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 3: Log di diagnostica

**File:**
- Creare: `src/ErgoSpeed.Device/Diagnostica/LogDiagnostica.cs`
- Test: `tests/ErgoSpeed.Tests/LogSuFileTest.cs`

**Interfacce:**
- Produce (namespace `ErgoSpeed.Device.Diagnostica`):
  - `interface ILogDiagnostica { void Scrivi(string messaggio); }`;
  - `sealed class LogSuFile(string cartella, Func<DateTime>? orologio = null) : ILogDiagnostica`, con il metodo statico `LogSuFile Predefinito()` (cartella `%LOCALAPPDATA%\ErgoSpeedNext\log`) e la proprietà `string Cartella`;
  - `sealed class LogNullo : ILogDiagnostica`, con l'istanza statica `LogNullo.Istanza`.
- **File:** `ergospeed_AAAAMMGG.log`, una riga per messaggio nel formato `hh:mm:ss.fff messaggio`.

- [ ] **Passo 1: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/LogSuFileTest.cs`:

```csharp
using ErgoSpeed.Device.Diagnostica;

namespace ErgoSpeed.Tests;

public sealed class LogSuFileTest : IDisposable
{
    private readonly string _cartella = Path.Combine(Path.GetTempPath(), $"ergospeed-log-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_cartella)) Directory.Delete(_cartella, recursive: true);
    }

    [Fact]
    public void Scrivi_UnaRigaConOrarioNelFileDelGiorno()
    {
        var log = new LogSuFile(_cartella, () => new DateTime(2026, 12, 7, 10, 11, 12, 345));

        log.Scrivi("primo");
        log.Scrivi("secondo");

        var righe = File.ReadAllLines(Path.Combine(_cartella, "ergospeed_20261207.log"));
        Assert.Equal(new[] { "10:11:12.345 primo", "10:11:12.345 secondo" }, righe);
    }

    [Fact]
    public void CartellaNonScrivibile_NessunaEccezione()
    {
        // la "cartella" è in realtà un file: Directory.CreateDirectory fallisce
        Directory.CreateDirectory(_cartella);
        string file = Path.Combine(_cartella, "sono-un-file");
        File.WriteAllText(file, "x");
        var log = new LogSuFile(file);

        var errore = Record.Exception(() => log.Scrivi("messaggio"));

        Assert.Null(errore);
    }

    [Fact]
    public void Predefinito_InLocalAppData()
    {
        string atteso = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ErgoSpeedNext", "log");

        Assert.Equal(atteso, LogSuFile.Predefinito().Cartella);
    }

    [Fact]
    public void LogNullo_NonFaNiente()
    {
        Assert.Null(Record.Exception(() => LogNullo.Istanza.Scrivi("x")));
    }
}
```

- [ ] **Passo 2: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~LogSuFileTest"`
Atteso: la compilazione fallisce, perché `LogSuFile` non esiste ancora.

- [ ] **Passo 3: scrivere l'implementazione**

`src/ErgoSpeed.Device/Diagnostica/LogDiagnostica.cs`:

```csharp
namespace ErgoSpeed.Device.Diagnostica;

public interface ILogDiagnostica
{
    void Scrivi(string messaggio);
}

/// <summary>Log giornaliero su file. Non lancia mai eccezioni: un log che fallisce non deve fermare il sensore.</summary>
public sealed class LogSuFile(string cartella, Func<DateTime>? orologio = null) : ILogDiagnostica
{
    private readonly Func<DateTime> _orologio = orologio ?? (() => DateTime.Now);
    private readonly object _lock = new();

    public string Cartella { get; } = cartella;

    public static LogSuFile Predefinito() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ErgoSpeedNext", "log"));

    public void Scrivi(string messaggio)
    {
        var adesso = _orologio();
        try
        {
            lock (_lock)
            {
                Directory.CreateDirectory(Cartella);
                File.AppendAllText(Path.Combine(Cartella, $"ergospeed_{adesso:yyyyMMdd}.log"),
                    $"{adesso:HH:mm:ss.fff} {messaggio}{Environment.NewLine}");
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // il log è solo diagnostica: si ignora l'errore
        }
    }
}

public sealed class LogNullo : ILogDiagnostica
{
    public static LogNullo Istanza { get; } = new();

    public void Scrivi(string messaggio)
    {
    }
}
```

- [ ] **Passo 4: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~LogSuFileTest"`
Atteso: 4 test superati.

- [ ] **Passo 5: commit**

```powershell
git add -A
git commit -m "Log di diagnostica su file che non interrompe mai il sensore" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 4: `SensoreUsb` (collegamento, acquisizione, scollegamento)

**File:**
- Creare: `src/ErgoSpeed.Device/Usb/ICanaleHid.cs`
- Creare: `src/ErgoSpeed.Device/Usb/SensoreUsb.cs`
- Creare: `tests/ErgoSpeed.Tests/Supporto/FintiUsb.cs`
- Test: `tests/ErgoSpeed.Tests/SensoreUsbTest.cs`

**Interfacce:**
- Usa:
  - `ISensore`, `StatoSensore` (piano 1, namespace `ErgoSpeed.Device`);
  - `ProtocolloErgoSpeed` (con `Avvio`, `Stop`, `Identificazione`, `TipoScheda`) e `DecodificatoreReport` (Task 1);
  - `ILogDiagnostica`, `LogNullo` (Task 3), `Esadecimale.Formatta` (piano 1);
  - `ReportReali` (Task 1, test).
- Produce (namespace `ErgoSpeed.Device.Usb`):
  - `interface ICanaleHid : IDisposable { void Scrivi(byte[] report); byte[]? Leggi(int timeoutMs); }`. Entrambi i metodi lanciano `IOException` se il sensore è scollegato; `Leggi` restituisce `null` se scade il timeout;
  - `interface IFornitoreCanale { ICanaleHid? TryApri(); }`, che restituisce `null` se il sensore non c'è;
  - `sealed class SensoreUsb(IFornitoreCanale fornitore, ILogDiagnostica? log = null, TimeSpan? intervalloRicerca = null) : ISensore`, con il metodo `void Collega()` e la proprietà `int? TipoScheda`;
  - per i test (namespace `ErgoSpeed.Tests.Supporto`): `CanaleFinto`, `FornitoreFinto`, `LogInMemoria`.
- **Comportamento:**
  - **`Collega()`** avvia un ciclo in background. Il ciclo cerca il sensore ogni `intervalloRicerca` (predefinito 2 s). Quando lo trova invia `$T` e `$D`, legge per al massimo 500 ms la risposta con il tipo di scheda, poi passa a `Collegato`.
  - **`AvviaAsync`** invia `$T`, azzera il decodificatore e invia `$F`, poi passa ad `Acquisizione`. Senza sensore dà `InvalidOperationException`.
  - **`FermaAsync`** invia `$T` e torna a `Collegato`.
  - **Scollegamento** (`IOException` o `ObjectDisposedException`): il programma chiude il canale, annota nel log, passa a `NonCollegato` e riprende la ricerca. Al ricollegamento passa a `Collegato` senza riavviare l'acquisizione.
  - **Thread degli eventi:** `StatoCambiato` e `CampioniRicevuti` arrivano dal thread in background, tranne `Acquisizione` e il ritorno a `Collegato` dopo uno stop, che arrivano dal thread che chiama `AvviaAsync` o `FermaAsync`. I cambi di stato avvengono sotto un lock, quindi restano in ordine. Il piano 3 porterà gli eventi sul thread dell'interfaccia con `BeginInvoke`.

- [ ] **Passo 1: scrivere i finti per i test**

`tests/ErgoSpeed.Tests/Supporto/FintiUsb.cs`:

```csharp
using ErgoSpeed.Device.Diagnostica;
using ErgoSpeed.Device.Usb;

namespace ErgoSpeed.Tests.Supporto;

/// <summary>
/// Si comporta come il sensore: a $D risponde con l'identificazione, dopo $F emette FlussoDopoAvvio.
/// Un elemento null in FlussoDopoAvvio simula lo scollegamento del cavo.
/// </summary>
public sealed class CanaleFinto : ICanaleHid
{
    private readonly object _lock = new();
    private readonly Queue<byte[]?> _inArrivo = new();
    private readonly List<byte[]> _scritti = [];
    private bool _scollegato;

    public List<byte[]?> FlussoDopoAvvio { get; init; } = [];
    public bool Smaltito { get; private set; }

    public IReadOnlyList<string> Comandi()
    {
        lock (_lock) return _scritti.Select(r => "$" + (char)r[2]).ToList();
    }

    public void Scrivi(byte[] report)
    {
        lock (_lock)
        {
            if (_scollegato) throw new IOException("Dispositivo scollegato.");
            _scritti.Add(report);
            if (report[2] == 'D') _inArrivo.Enqueue(ReportReali.RispostaIdentificazione);
            if (report[2] == 'F') foreach (var r in FlussoDopoAvvio) _inArrivo.Enqueue(r);
        }
    }

    public byte[]? Leggi(int timeoutMs)
    {
        lock (_lock)
        {
            if (_scollegato) throw new IOException("Dispositivo scollegato.");
            if (_inArrivo.Count > 0)
            {
                var report = _inArrivo.Dequeue();
                if (report is null)
                {
                    _scollegato = true;
                    throw new IOException("Dispositivo scollegato.");
                }
                return report;
            }
        }
        Thread.Sleep(Math.Min(timeoutMs, 5));
        return null;
    }

    public void Dispose() => Smaltito = true;
}

/// <summary>Restituisce in ordine i canali indicati (null = sensore assente); finiti quelli, null.</summary>
public sealed class FornitoreFinto(params ICanaleHid?[] sequenza) : IFornitoreCanale
{
    private int _prossimo;

    public int Tentativi => Volatile.Read(ref _prossimo);

    public ICanaleHid? TryApri()
    {
        int i = Interlocked.Increment(ref _prossimo) - 1;
        return i < sequenza.Length ? sequenza[i] : null;
    }
}

public sealed class LogInMemoria : ILogDiagnostica
{
    private readonly List<string> _righe = [];

    public IReadOnlyList<string> Righe
    {
        get { lock (_righe) return _righe.ToList(); }
    }

    public void Scrivi(string messaggio)
    {
        lock (_righe) _righe.Add(messaggio);
    }
}
```

- [ ] **Passo 2: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/SensoreUsbTest.cs`:

```csharp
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
}
```

- [ ] **Passo 3: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~SensoreUsbTest"`
Atteso: la compilazione fallisce, perché lo spazio dei nomi `ErgoSpeed.Device.Usb` non esiste ancora.

- [ ] **Passo 4: scrivere l'implementazione**

`src/ErgoSpeed.Device/Usb/ICanaleHid.cs`:

```csharp
namespace ErgoSpeed.Device.Usb;

/// <summary>Canale verso il sensore. IOException se il sensore è stato scollegato.</summary>
public interface ICanaleHid : IDisposable
{
    /// <summary>Scrive un report di uscita (ID compreso).</summary>
    void Scrivi(byte[] report);

    /// <summary>Legge un report di ingresso (ID compreso); null se nessun report arriva entro il timeout.</summary>
    byte[]? Leggi(int timeoutMs);
}

public interface IFornitoreCanale
{
    /// <summary>Apre il sensore; null se non è collegato o non si riesce ad aprirlo.</summary>
    ICanaleHid? TryApri();
}
```

`src/ErgoSpeed.Device/Usb/SensoreUsb.cs`:

```csharp
using ErgoSpeed.Analysis;
using ErgoSpeed.Device.Diagnostica;
using ErgoSpeed.Device.Protocollo;

namespace ErgoSpeed.Device.Usb;

/// <summary>
/// Sensore ErgoSpeed reale. Collega() avvia un ciclo in background che cerca il sensore, lo identifica e legge i
/// report; StatoCambiato e CampioniRicevuti arrivano da quel thread (tranne Acquisizione, dal chiamante di AvviaAsync).
/// </summary>
public sealed class SensoreUsb(IFornitoreCanale fornitore, ILogDiagnostica? log = null, TimeSpan? intervalloRicerca = null)
    : ISensore
{
    private const int TimeoutLetturaMs = 100;
    private static readonly TimeSpan AttesaIdentificazione = TimeSpan.FromMilliseconds(500);

    private readonly ILogDiagnostica _log = log ?? LogNullo.Istanza;
    private readonly TimeSpan _intervalloRicerca = intervalloRicerca ?? TimeSpan.FromSeconds(2);
    private readonly DecodificatoreReport _decodificatore = new();
    private readonly object _lock = new();
    private ICanaleHid? _canale;
    private CancellationTokenSource? _cts;
    private Task? _ciclo;
    private volatile bool _acquisizione;

    public StatoSensore Stato { get; private set; } = StatoSensore.NonCollegato;

    public int? TipoScheda { get; private set; }

    public event EventHandler<StatoSensore>? StatoCambiato;
    public event EventHandler<IReadOnlyList<Campione>>? CampioniRicevuti;

    public void Collega()
    {
        if (_ciclo is not null) return;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _ciclo = Task.Factory.StartNew(() => Ciclo(token), token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    public Task AvviaAsync(CancellationToken ct = default)
    {
        lock (_lock)
        {
            if (_canale is null) throw new InvalidOperationException("Sensore non collegato.");
            try
            {
                _canale.Scrivi(ProtocolloErgoSpeed.Stop);
                _decodificatore.Azzera();
                _acquisizione = true;
                _canale.Scrivi(ProtocolloErgoSpeed.Avvio);
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
                _acquisizione = false;
                throw new InvalidOperationException("Sensore non collegato: scollegato durante l'avvio.", e);
            }
            CambiaStato(StatoSensore.Acquisizione);
        }
        return Task.CompletedTask;
    }

    public Task FermaAsync()
    {
        lock (_lock)
        {
            if (!_acquisizione) return Task.CompletedTask;
            _acquisizione = false;
            try { _canale?.Scrivi(ProtocolloErgoSpeed.Stop); }
            catch (Exception e) when (e is IOException or ObjectDisposedException) { /* il ciclo gestisce lo scollegamento */ }
            if (_canale is not null) CambiaStato(StatoSensore.Collegato);
        }
        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await FermaAsync();
        _cts?.Cancel();
        if (_ciclo is not null) await _ciclo;
        lock (_lock)
        {
            _canale?.Dispose();
            _canale = null;
        }
        _cts?.Dispose();
    }

    private void Ciclo(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var canale = _canale;
            if (canale is null)
            {
                if (!ProvaACollegare()) ct.WaitHandle.WaitOne(_intervalloRicerca);
                continue;
            }

            byte[]? report;
            try
            {
                report = canale.Leggi(TimeoutLetturaMs);
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
                GestisciScollegamento(e);
                continue;
            }

            if (report is null || !_acquisizione) continue;
            var campioni = _decodificatore.Decodifica(report);
            if (campioni is null)
            {
                _log.Scrivi($"Report scartato: {Esadecimale.Formatta(report)}");
                continue;
            }
            CampioniRicevuti?.Invoke(this, campioni);
        }
    }

    private bool ProvaACollegare()
    {
        ICanaleHid? canale;
        try
        {
            canale = fornitore.TryApri();
        }
        catch (Exception e)
        {
            _log.Scrivi($"Errore nella ricerca del sensore: {e.Message}");
            return false;
        }
        if (canale is null) return false;

        try
        {
            canale.Scrivi(ProtocolloErgoSpeed.Stop);
            canale.Scrivi(ProtocolloErgoSpeed.Identificazione);
            var limite = DateTime.UtcNow + AttesaIdentificazione;
            int? tipo = null;
            while (tipo is null && DateTime.UtcNow < limite)
            {
                var risposta = canale.Leggi(TimeoutLetturaMs);
                if (risposta is not null) tipo = ProtocolloErgoSpeed.TipoScheda(risposta);
            }
            TipoScheda = tipo;
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException)
        {
            _log.Scrivi($"Sensore trovato ma non risponde: {e.Message}");
            canale.Dispose();
            return false;
        }

        _log.Scrivi($"Sensore collegato, scheda tipo {TipoScheda?.ToString() ?? "sconosciuto"}.");
        lock (_lock)
        {
            _acquisizione = false;
            _canale = canale;
            CambiaStato(StatoSensore.Collegato);
        }
        return true;
    }

    private void GestisciScollegamento(Exception e)
    {
        bool eraInAcquisizione;
        lock (_lock)
        {
            eraInAcquisizione = _acquisizione;
            _acquisizione = false;
            _canale?.Dispose();
            _canale = null;
            CambiaStato(StatoSensore.NonCollegato);
        }
        _log.Scrivi($"Sensore scollegato{(eraInAcquisizione ? " durante l'acquisizione" : "")}: {e.Message}");
    }

    /// <summary>
    /// Sempre chiamato dentro _lock: le transizioni di stato restano in ordine anche se AvviaAsync/FermaAsync
    /// corrono insieme a uno scollegamento. Chi ascolta StatoCambiato non deve bloccarsi in attesa di un altro
    /// thread (nel piano 3 usare Dispatcher.BeginInvoke, non Invoke).
    /// </summary>
    private void CambiaStato(StatoSensore nuovo)
    {
        Stato = nuovo;
        StatoCambiato?.Invoke(this, nuovo);
    }
}
```

- [ ] **Passo 5: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~SensoreUsbTest"`
Atteso: 8 test superati. Poi ripetere 5 volte `dotnet test --no-build --filter "FullyQualifiedName~SensoreUsbTest"`, perché i test dipendono dai tempi. Atteso: sempre 8 su 8.

- [ ] **Passo 6: commit**

```powershell
git add -A
git commit -m "SensoreUsb: ricerca, identificazione, acquisizione e ricollegamento" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 5: Canale HidSharp, comandi del probe e collaudo sul sensore vero

**File:**
- Creare: `src/ErgoSpeed.Device/Usb/CanaleHidSharp.cs`
- Creare: `src/ErgoSpeed.Device/Diagnostica/LogProbe.cs`
- Modificare: `src/ErgoSpeed.ProtocolProbe/Program.cs` (sostituire tutto il contenuto)
- Modificare: `docs/protocollo/note-protocollo.md` (aggiungere una sezione "Collaudo del piano 2")
- Test: `tests/ErgoSpeed.Tests/LogProbeTest.cs`

**Interfacce:**
- Usa:
  - `SensoreUsb`, `IFornitoreCanale`, `ICanaleHid` (Task 4);
  - `DecodificatoreReport`, `ProtocolloErgoSpeed` (Task 1);
  - `FormatoErgoSpeed.ScriviFileGrezzo` (Task 2), `LogSuFile` (Task 3);
  - `AnalisiSerie`, `ParametriRilevamento` (piano 1).
- Produce:
  - `sealed class FornitoreHidSharp : IFornitoreCanale` (namespace `ErgoSpeed.Device.Usb`);
  - `LogProbe.LeggiReport(TextReader) : IEnumerable<byte[]>` (namespace `ErgoSpeed.Device.Diagnostica`), che legge solo le righe ` IN ` dei log del probe;
  - nel probe i comandi `acquisisci [secondi] [file.csv]`, `decodifica <log> <file.csv>` e `analizza <file.csv>`.

- [ ] **Passo 1: scrivere il test che deve fallire**

`tests/ErgoSpeed.Tests/LogProbeTest.cs`:

```csharp
using ErgoSpeed.Device.Diagnostica;

namespace ErgoSpeed.Tests;

public class LogProbeTest
{
    [Fact]
    public void LeggeSoloLeRigheIn()
    {
        var log = "# sensore 0461:0020 in=65 out=9\n"
                + "    0,0053 OUT 00 24 46 00 00 00 00 00 00\n"
                + "    1,7974 IN  00 24 1B 00\n"
                + "\n"
                + "    3,5884 IN  00 24 1C 00\n"
                + "# fine: 2 report in 6 s\n";

        var report = LogProbe.LeggiReport(new StringReader(log)).ToList();

        Assert.Equal(2, report.Count);
        Assert.Equal(new byte[] { 0x00, 0x24, 0x1B, 0x00 }, report[0]);
        Assert.Equal(new byte[] { 0x00, 0x24, 0x1C, 0x00 }, report[1]);
    }

    [Fact]
    public void RigaInConEsadecimaleNonValido_Saltata()
    {
        var log = "    1,0000 IN  00 2\n    2,0000 IN  00 24\n";

        Assert.Single(LogProbe.LeggiReport(new StringReader(log)));
    }
}
```

- [ ] **Passo 2: eseguire il test e verificare che fallisca**

Comando: `dotnet test --filter "FullyQualifiedName~LogProbeTest"`
Atteso: la compilazione fallisce, perché `LogProbe` non esiste ancora.

- [ ] **Passo 3: scrivere l'implementazione**

`src/ErgoSpeed.Device/Diagnostica/LogProbe.cs`:

```csharp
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
```

`src/ErgoSpeed.Device/Usb/CanaleHidSharp.cs`:

```csharp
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
```

`src/ErgoSpeed.ProtocolProbe/Program.cs` (contenuto completo):

```csharp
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
```

- [ ] **Passo 4: eseguire test e compilazione**

Comandi: `dotnet test --filter "FullyQualifiedName~LogProbeTest"`, poi `dotnet build` e `dotnet test`.
Atteso: 2 test superati; compilazione con 0 avvisi; suite completa tutta verde.

- [ ] **Passo 5: commit**

```powershell
git add -A
git commit -m "Canale HidSharp e comandi acquisisci, decodifica, analizza del probe" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

- [ ] **Passo 6: collaudo sul sensore vero (con l'utente presente)**

Lanciare il probe con `dotnet run --project src/ErgoSpeed.ProtocolProbe -- <comando>`. Il vecchio ErgoSpeed deve essere **chiuso** per i punti 1 e 2.

1. **Acquisizione con il nuovo codice.** Lanciare `acquisisci 20 probe-log/nuovo.csv`; nel frattempo l'utente fa 3 trazioni del filo di circa mezzo metro, con una pausa fra l'una e l'altra.
   - **Atteso:** stato `Collegato`, "Scheda tipo 3", 3 ripetizioni stampate con ampiezze plausibili (300–700 mm).
   - **Controllo:** nel log `%LOCALAPPDATA%\ErgoSpeedNext\log` deve comparire "Sensore collegato, scheda tipo 3".
2. **Scollegamento.** Lanciare `acquisisci 30 probe-log/scollegamento.csv`; dopo circa 10 s l'utente stacca il cavo USB e lo riattacca dopo circa 5 s.
   - **Atteso:** stati `NonCollegato` e poi `Collegato`, nessun crash, la riga "Sensore scollegato durante l'acquisizione" nel log.
3. **Confronto con il vecchio programma** (specifica §5.2, punto 4).
   1. L'utente apre il vecchio ErgoSpeed e preme AVVIA.
   2. Si lancia `ascolta 20`, mentre l'utente fa 3 trazioni.
   3. L'utente ferma il vecchio programma e salva i dati con "Salva file intero con nome…" in `ErgoSpeedNext\probe-log\vecchio.csv`. Non va salvato nella cartella `ergospeed_2023`.
   4. Lanciare `decodifica probe-log/<log appena creato> probe-log/decodificato.csv`, poi `analizza probe-log/decodificato.csv` e `analizza probe-log/vecchio.csv`.
   - **Atteso:** stesso numero di ripetizioni; ampiezze uguali entro ±2 mm; numero di campioni simile. Il vecchio programma può aver salvato anche i campioni arrivati prima che il probe iniziasse ad ascoltare.
4. **Annotare i risultati** in `docs/protocollo/note-protocollo.md`, in una nuova sezione "Collaudo del piano 2":
   - campioni e ripetizioni del punto 1;
   - comportamento allo scollegamento;
   - tabella di confronto del punto 3.

**Punto di decisione:** se il punto 3 mostra differenze di ampiezza oltre ±2 mm o un numero di ripetizioni diverso, fermarsi e analizzare con l'utente prima di chiudere il piano.

- [ ] **Passo 7: commit del collaudo**

```powershell
git add docs/protocollo/note-protocollo.md
git commit -m "Collaudo del sensore USB reale con il nuovo codice" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

## Cosa copre questo piano rispetto alla specifica

| Specifica | Dove |
|---|---|
| §5.2 punto 3: decodificatore con test sui pacchetti catturati | Task 1 |
| §5.2 punto 4: verifica con il vecchio programma entro ±2 mm | Task 5, passo 6.3 |
| §5.3: ricerca all'avvio e ogni 2 s | Task 4 |
| §5.3: scollegamento durante la serie, ricollegamento automatico | Task 4 (la serie "interrotta" si salva nel piano 3) |
| §5.3: pacchetti non validi scartati e annotati nel log | Task 1, Task 3, Task 4 |
| §5.3: simulatore che rilegge anche "il formato nuovo" | Task 2: il formato scritto è quello vecchio, quindi `SensoreSimulato.DaFile` lo rilegge già |
| §5.3: opzione `--simulatore` e stato del sensore nella barra | piano 3 (interfaccia) |
| §15 test del protocollo (decodificatore sui pacchetti catturati) | Task 1 |
