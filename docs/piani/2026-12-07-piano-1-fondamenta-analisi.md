# ErgoSpeed Next — Piano 1: fondamenta, analisi, simulatore e probe del sensore

> **Per chi esegue il piano (agenti):** SKILL RICHIESTA: usare superpowers:subagent-driven-development (consigliata) oppure superpowers:executing-plans per eseguire il piano un task alla volta. I passi usano le caselle (`- [ ]`) per tenere traccia dell'avanzamento.

**Obiettivo:** creare la soluzione .NET con tutta la logica di analisi già testata: segnale, ripetizioni, misure, profili e perdita di velocità. In più un sensore simulato che rilegge le registrazioni e uno strumento da riga di comando per leggere i pacchetti grezzi del sensore vero.

**Architettura:**
- **`ErgoSpeed.Analysis`:** libreria di sola logica. Riceve campioni `(tempo s, posizione mm)` e restituisce ripetizioni, misure e profili, senza interfaccia grafica né USB.
- **`ErgoSpeed.Device`:** contiene l'interfaccia `ISensore`, il `SensoreSimulato` e gli strumenti di diagnostica.
- **`ErgoSpeed.ProtocolProbe`:** programma da console che usa HidSharp per elencare e ascoltare il sensore VID 0461 / PID 0020.
- **Fuori da questo piano:** la decodifica del protocollo vero (piano 2, che dipende da quello che troverà il probe), l'interfaccia WPF (piano 3) e archivio, report e installer (piano 4).

**Tecnologie:** .NET 10 (`net10.0`), C#, xUnit, HidSharp.

**Specifica:** `docs/specifiche/2026-12-07-ergospeed-next-design.md`. Chi esegue deve leggere sia la specifica sia questo piano.

Tutti i comandi si eseguono in PowerShell dalla cartella `C:\Users\matte\Desktop\Spinitalia\ErgoSpeedNext`, salvo dove indicato.

## Vincoli globali

- **Mai scrivere, spostare o cancellare** nella cartella `C:\Users\matte\Desktop\Spinitalia\ergospeed_2023`. I suoi file si possono solo leggere o copiare.
- **Piattaforma:** .NET 10 (`net10.0`), C#, Windows 10/11 a 64 bit. Niente ActiveX/COM. Funziona offline.
- **Sensore:** HID definito dal fornitore, VID `0x0461`, PID `0x0020`.
- **Lingua:** messaggi per l'utente in italiano.
- **Unità:** nel codice le posizioni dei campioni sono in mm, il segnale filtrato in m, le velocità in m/s, le ampiezze mostrate in mm.
- **Elaborazione del segnale:** ricampionamento a 1 kHz per interpolazione lineare; filtro Butterworth del 4° ordine a 10 Hz a fase zero (in avanti e all'indietro); g = 9,81 m/s².
- **Valori predefiniti:**
  - soglia di perdita di velocità 10%, fascia gialla 3 punti sotto la soglia;
  - metrica principale MPV;
  - ampiezza minima di una fase 100 mm, durata minima 0,15 s;
  - soglia di velocità per il movimento 0,05 m/s;
  - fermo che chiude una fase 100 ms;
  - R² minimo dei profili 0,9; almeno 3 carichi distinti per un profilo.
- **Commit:** ogni messaggio di commit termina con la riga `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Cose da controllare in revisione

1. **Registrazione che inizia a movimento già in corso.** Il primo campione è già in discesa: la prima fase parte dall'indice 0 e deve essere contata come una fase normale. Test nel Task 5, sulla registrazione del 2/11/2024.
2. **Lunghi periodi da fermo con soli campioni periodici (circa uno ogni 0,22 s) e piccoli tremolii di 5 mm.** Non deve comparire nessuna ripetizione fantasma. Test nei Task 3 e 5.
3. **Serie vuote o con 0–2 campioni**, per esempio con il sensore appena avviato. Il risultato deve essere vuoto, senza eccezioni. Test nei Task 2 e 5.
4. **File CSV di un altro tipo, troncato o con righe incomplete.** Un file di altro tipo dà l'errore "File non compatibile"; le righe incomplete vengono scartate. Test nel Task 1.
5. **Profilo con carichi tutti uguali o con velocità che non scende al crescere del carico.** Deve dare un errore chiaro, mai un 1RM con valore NaN, infinito o negativo. Test nel Task 6.

---

## Struttura dei file

```
ErgoSpeedNext/
  Directory.Build.props                  impostazioni comuni (nullable, warning come errori)
  ErgoSpeed.slnx
  src/ErgoSpeed.Analysis/
    Campione.cs                          tipo base (tempo s, posizione mm)
    Formati/FormatoErgoSpeed.cs          lettura dei file grezzi del vecchio ErgoSpeed
    Segnale/SegnaleFiltrato.cs           segnale ricampionato: posizione, velocità, accelerazione
    Segnale/FiltroButterworth.cs         Butterworth 4° ordine a fase zero (due biquad)
    Segnale/ElaborazioneSegnale.cs       ricampionamento, filtro, derivate
    Ripetizioni/ParametriRilevamento.cs  soglie, verso, ordine delle fasi
    Ripetizioni/RilevatoreFasi.cs        divisione in fasi concentriche/eccentriche
    Ripetizioni/CalcoloMisure.cs         misure di fase e della fase propulsiva
    Ripetizioni/AnalisiSerie.cs          campioni → ripetizioni (anche dal vivo)
    Profili/Regressione.cs               regressione lineare
    Profili/CalcoloProfili.cs            profili carico-velocità e forza-velocità
    Profili/PerditaVelocita.cs           riferimento, perdita, colore
  src/ErgoSpeed.Device/
    ISensore.cs                          interfaccia comune dei sensori
    SensoreSimulato.cs                   rilegge una registrazione
    Diagnostica/Esadecimale.cs           formattazione e lettura di byte esadecimali
  src/ErgoSpeed.ProtocolProbe/
    Program.cs                           elenca / ascolta il sensore USB
  tests/ErgoSpeed.Tests/
    Supporto/Percorsi.cs                 percorso dei dati di prova
    Supporto/SegnaliSintetici.cs         emulazione del sensore su traiettorie note
    Dati/registrazione_2024-11-02.csv    copia della registrazione originale
    Dati/riepilogo_2024-11-02.csv        copia del riepilogo originale
    (un file di test per ogni classe)
  docs/protocollo/note-protocollo.md     risultati della sessione con il sensore (Task 9)
```

---

### Task 1: Soluzione, tipo `Campione` e lettura dei vecchi file grezzi

**File:**
- Creare: `Directory.Build.props`, `ErgoSpeed.slnx` (con `dotnet new sln`) e i quattro progetti
- Creare: `src/ErgoSpeed.Analysis/Campione.cs`
- Creare: `src/ErgoSpeed.Analysis/Formati/FormatoErgoSpeed.cs`
- Creare: `tests/ErgoSpeed.Tests/Supporto/Percorsi.cs`
- Creare: `tests/ErgoSpeed.Tests/Dati/registrazione_2024-11-02.csv`, `riepilogo_2024-11-02.csv` (copie)
- Test: `tests/ErgoSpeed.Tests/FormatoErgoSpeedTest.cs`

**Interfacce:**
- Usa: niente.
- Produce:
  - `public readonly record struct Campione(double TempoS, double PosizioneMm)` nel namespace `ErgoSpeed.Analysis`;
  - `FormatoErgoSpeed.LeggiGrezzo(TextReader) : IReadOnlyList<Campione>` e `FormatoErgoSpeed.LeggiFileGrezzo(string percorso) : IReadOnlyList<Campione>` nel namespace `ErgoSpeed.Analysis.Formati`;
  - `Percorsi.Dati(string nome) : string` per i test.

- [ ] **Passo 1: installare l'SDK .NET 10 (chiedere conferma all'utente prima)**

È un'installazione di sistema. Chiedere all'utente il permesso, poi:

```powershell
winget install --id Microsoft.DotNet.SDK.10 -e
```

Verifica (aprire una nuova PowerShell): `dotnet --version`. Atteso: `10.0.xxx`.

- [ ] **Passo 2: creare repository git, soluzione e progetti**

```powershell
git init
dotnet new gitignore
dotnet new sln -n ErgoSpeed
dotnet new classlib -n ErgoSpeed.Analysis -o src/ErgoSpeed.Analysis -f net10.0
dotnet new classlib -n ErgoSpeed.Device -o src/ErgoSpeed.Device -f net10.0
dotnet new console -n ErgoSpeed.ProtocolProbe -o src/ErgoSpeed.ProtocolProbe -f net10.0
dotnet new xunit -n ErgoSpeed.Tests -o tests/ErgoSpeed.Tests -f net10.0
dotnet sln add src/ErgoSpeed.Analysis src/ErgoSpeed.Device src/ErgoSpeed.ProtocolProbe tests/ErgoSpeed.Tests
dotnet add src/ErgoSpeed.Device reference src/ErgoSpeed.Analysis
dotnet add src/ErgoSpeed.ProtocolProbe reference src/ErgoSpeed.Device
dotnet add tests/ErgoSpeed.Tests reference src/ErgoSpeed.Analysis src/ErgoSpeed.Device
dotnet add src/ErgoSpeed.Device package HidSharp
Remove-Item src/ErgoSpeed.Analysis/Class1.cs, src/ErgoSpeed.Device/Class1.cs, tests/ErgoSpeed.Tests/UnitTest1.cs
```

Creare `Directory.Build.props`:

```xml
<Project>
  <PropertyGroup>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <LangVersion>latest</LangVersion>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
</Project>
```

- [ ] **Passo 3: copiare i dati di prova (solo lettura sull'originale)**

```powershell
New-Item -ItemType Directory -Force tests/ErgoSpeed.Tests/Dati
Copy-Item "..\ergospeed_2023\prova\matteo\2024 11 02 13 14 26.csv" tests/ErgoSpeed.Tests/Dati/registrazione_2024-11-02.csv
Copy-Item "..\ergospeed_2023\prova\matteo\squat 2024 11 02 13 14 31.csv" tests/ErgoSpeed.Tests/Dati/riepilogo_2024-11-02.csv
```

In `tests/ErgoSpeed.Tests/ErgoSpeed.Tests.csproj`, aggiungere dentro `<Project>`:

```xml
  <ItemGroup>
    <None Include="Dati\**" CopyToOutputDirectory="PreserveNewest" />
  </ItemGroup>
```

Creare `tests/ErgoSpeed.Tests/Supporto/Percorsi.cs`:

```csharp
namespace ErgoSpeed.Tests.Supporto;

public static class Percorsi
{
    public static string Dati(string nome) => Path.Combine(AppContext.BaseDirectory, "Dati", nome);
}
```

- [ ] **Passo 4: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/FormatoErgoSpeedTest.cs`:

```csharp
using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Formati;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public class FormatoErgoSpeedTest
{
    [Fact]
    public void LeggeLaRegistrazioneDelVecchioProgramma()
    {
        var campioni = FormatoErgoSpeed.LeggiFileGrezzo(Percorsi.Dati("registrazione_2024-11-02.csv"));

        Assert.Equal(7526, campioni.Count);
        Assert.Equal(new Campione(0.0141, 699), campioni[0]);
        Assert.Equal(new Campione(13.2258, 40), campioni[^1]);
    }

    [Fact]
    public void FileDiAltroTipo_DaErroreChiaro()
    {
        var testo = "Nome;Esercizio;Carico\nmatteo;squat;10\n";

        var errore = Assert.Throws<FormatException>(() => FormatoErgoSpeed.LeggiGrezzo(new StringReader(testo)));
        Assert.Contains("File non compatibile", errore.Message);
    }

    [Fact]
    public void RigheIncompleteETempiNonCrescenti_VengonoScartati()
    {
        var testo = "Ergo01;\nTempo;Posizione;Velocita;dt\n"
                  + "0.1 ; 10 ; 0 ; 0\n"
                  + "0.05 ; 11 ; 0 ; 0\n"   // tempo che torna indietro: scartata
                  + "0.2 ; 12\n"            // solo due colonne: valida
                  + "0.3;\n";               // troncata: scartata

        var campioni = FormatoErgoSpeed.LeggiGrezzo(new StringReader(testo));

        Assert.Equal(new[] { new Campione(0.1, 10), new Campione(0.2, 12) }, campioni);
    }

    [Fact]
    public void FileSenzaCampioni_DaErroreChiaro()
    {
        var testo = "Ergo01;\nTempo;Posizione;Velocita;dt\n";

        Assert.Throws<FormatException>(() => FormatoErgoSpeed.LeggiGrezzo(new StringReader(testo)));
    }
}
```

- [ ] **Passo 5: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~FormatoErgoSpeedTest"`
Atteso: la compilazione fallisce, perché `Campione` e `FormatoErgoSpeed` non esistono ancora.

- [ ] **Passo 6: scrivere l'implementazione**

`src/ErgoSpeed.Analysis/Campione.cs`:

```csharp
namespace ErgoSpeed.Analysis;

/// <summary>Un campione del sensore: tempo in secondi e posizione del filo in millimetri.</summary>
public readonly record struct Campione(double TempoS, double PosizioneMm);
```

`src/ErgoSpeed.Analysis/Formati/FormatoErgoSpeed.cs`:

```csharp
using System.Globalization;
using System.Text;

namespace ErgoSpeed.Analysis.Formati;

/// <summary>File grezzi del vecchio ErgoSpeed: riga "Ergo01;", riga dei nomi, poi Tempo;Posizione;Velocita;dt.</summary>
public static class FormatoErgoSpeed
{
    public const string Intestazione = "Ergo01";

    /// <summary>Apre il file in sola lettura con codifica Windows-1252.</summary>
    public static IReadOnlyList<Campione> LeggiFileGrezzo(string percorso)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        using var flusso = new FileStream(percorso, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var lettore = new StreamReader(flusso, Encoding.GetEncoding(1252));
        return LeggiGrezzo(lettore);
    }

    public static IReadOnlyList<Campione> LeggiGrezzo(TextReader lettore)
    {
        var prima = lettore.ReadLine();
        if (prima is null || !prima.TrimStart().StartsWith(Intestazione, StringComparison.Ordinal))
            throw new FormatException("File non compatibile: manca l'intestazione Ergo01.");
        lettore.ReadLine(); // nomi delle colonne

        var campioni = new List<Campione>();
        double ultimoTempo = double.NegativeInfinity;
        string? riga;
        while ((riga = lettore.ReadLine()) is not null)
        {
            var parti = riga.Split(';');
            if (parti.Length < 2) continue;
            if (!double.TryParse(parti[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var tempo)) continue;
            if (!double.TryParse(parti[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var posizione)) continue;
            if (tempo <= ultimoTempo) continue;
            campioni.Add(new Campione(tempo, posizione));
            ultimoTempo = tempo;
        }

        if (campioni.Count == 0)
            throw new FormatException("File non compatibile: nessun campione valido.");
        return campioni;
    }
}
```

- [ ] **Passo 7: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~FormatoErgoSpeedTest"`
Atteso: 4 test superati. Poi `dotnet build`: atteso 0 avvisi e 0 errori.

- [ ] **Passo 8: commit**

```powershell
git add -A
git commit -m "Soluzione ErgoSpeed Next e lettura dei file grezzi del vecchio ErgoSpeed" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 2: Elaborazione del segnale (ricampionamento, filtro, derivate)

**File:**
- Creare: `src/ErgoSpeed.Analysis/Segnale/SegnaleFiltrato.cs`
- Creare: `src/ErgoSpeed.Analysis/Segnale/FiltroButterworth.cs`
- Creare: `src/ErgoSpeed.Analysis/Segnale/ElaborazioneSegnale.cs`
- Creare: `tests/ErgoSpeed.Tests/Supporto/SegnaliSintetici.cs`
- Test: `tests/ErgoSpeed.Tests/ElaborazioneSegnaleTest.cs`

**Interfacce:**
- Usa: `Campione` (Task 1).
- Produce (namespace `ErgoSpeed.Analysis.Segnale`):
  - `SegnaleFiltrato`, con proprietà `T0`, `Fs`, `double[] PosizioneM`, `double[] VelocitaMs`, `double[] AccelerazioneMs2`, `int Lunghezza`, il metodo `double Tempo(int indice)` e il valore statico `Vuoto`;
  - `ElaborazioneSegnale.Elabora(IReadOnlyList<Campione>, double fs = 1000, double taglioHz = 10) : SegnaleFiltrato`;
  - `ElaborazioneSegnale.Ricampiona(IReadOnlyList<Campione>, double fs) : double[]`, in metri;
  - `ElaborazioneSegnale.Derivata(double[], double fs) : double[]`;
  - `FiltroButterworth.FiltraFaseZero(double[], double fs, double taglioHz) : double[]`;
  - per i test (namespace `ErgoSpeed.Tests.Supporto`): `SegnaliSintetici.DaFunzione(Func<double,double> posizioneMm, double durataS) : List<Campione>`, la classe `Traiettoria` (`Fermo`, `VaiA`, `Durata`, `Posizione`, `Campioni`) e `Traiettoria.Squat(int ripetizioni)`.

- [ ] **Passo 1: scrivere il supporto per i segnali sintetici**

`tests/ErgoSpeed.Tests/Supporto/SegnaliSintetici.cs`:

```csharp
using ErgoSpeed.Analysis;

namespace ErgoSpeed.Tests.Supporto;

public static class SegnaliSintetici
{
    /// <summary>
    /// Emula il sensore: un campione per ogni millimetro di variazione e, da fermo,
    /// un campione periodico ogni 0,22 s. Il tempo avanza a passi di 0,1 ms.
    /// </summary>
    public static List<Campione> DaFunzione(Func<double, double> posizioneMm, double durataS,
        double passoS = 0.0001, double periodoFermoS = 0.22)
    {
        double ultimo = Math.Round(posizioneMm(0));
        double ultimoTempo = 0;
        var campioni = new List<Campione> { new(0, ultimo) };
        int passi = (int)(durataS / passoS);
        for (int i = 1; i <= passi; i++)
        {
            double t = i * passoS;
            double pos = Math.Round(posizioneMm(t));
            if (pos != ultimo || t - ultimoTempo >= periodoFermoS)
            {
                campioni.Add(new Campione(t, pos));
                ultimo = pos;
                ultimoTempo = t;
            }
        }
        return campioni;
    }
}

/// <summary>Traiettoria a tratti: pause e spostamenti a mezzo coseno (velocità nulla agli estremi).</summary>
public sealed class Traiettoria
{
    private readonly List<(double T0, double T1, double P0, double P1)> _tratti = [];
    private double _tempo;
    private double _posizione;

    public Traiettoria(double posizioneInizialeMm) => _posizione = posizioneInizialeMm;

    public double Durata => _tempo;

    public Traiettoria Fermo(double durataS) => VaiA(_posizione, durataS);

    public Traiettoria VaiA(double posizioneMm, double durataS)
    {
        _tratti.Add((_tempo, _tempo + durataS, _posizione, posizioneMm));
        _tempo += durataS;
        _posizione = posizioneMm;
        return this;
    }

    public double Posizione(double t)
    {
        foreach (var (t0, t1, p0, p1) in _tratti)
        {
            if (t <= t1)
            {
                double u = (t - t0) / (t1 - t0);
                return p0 + (p1 - p0) * (1 - Math.Cos(Math.PI * u)) / 2;
            }
        }
        return _posizione;
    }

    public List<Campione> Campioni() => SegnaliSintetici.DaFunzione(Posizione, Durata);

    /// <summary>
    /// Squat da 700 mm: 0,5 s fermo, poi per ogni ripetizione discesa a 100 mm in 0,8 s, pausa 0,3 s,
    /// salita a 700 mm in 0,6 s, pausa 0,5 s. Alla fine un tremolio di 5 mm e 0,2 s e 0,3 s di fermo.
    /// La salita della ripetizione k (da 0) va da 1,6 + 2,2k a 2,2 + 2,2k secondi.
    /// </summary>
    public static Traiettoria Squat(int ripetizioni)
    {
        var traiettoria = new Traiettoria(700).Fermo(0.5);
        for (int k = 0; k < ripetizioni; k++)
            traiettoria.VaiA(100, 0.8).Fermo(0.3).VaiA(700, 0.6).Fermo(0.5);
        return traiettoria.VaiA(705, 0.1).VaiA(700, 0.1).Fermo(0.3);
    }
}
```

- [ ] **Passo 2: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/ElaborazioneSegnaleTest.cs`:

```csharp
using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public class ElaborazioneSegnaleTest
{
    [Fact]
    public void Ricampiona_InterpolaLinearmenteEConverteInMetri()
    {
        var y = ElaborazioneSegnale.Ricampiona([new Campione(0, 0), new Campione(0.01, 10)], 1000);

        Assert.Equal(11, y.Length);
        Assert.InRange(y[5], 0.00499, 0.00501);
        Assert.InRange(y[10], 0.00999, 0.01001);
    }

    [Fact]
    public void Filtro_LasciaInvariatoUnSegnaleCostante()
    {
        var costante = Enumerable.Repeat(0.5, 2000).ToArray();

        var filtrato = FiltroButterworth.FiltraFaseZero(costante, 1000, 10);

        Assert.All(filtrato, v => Assert.InRange(v, 0.4999, 0.5001));
    }

    [Fact]
    public void Sinusoide_VelocitaDiPiccoEntroIlDuePerCento()
    {
        // 400 - 300 cos(2π·0,5·t) mm: velocità di picco teorica 2π·0,5·0,3 = 0,9425 m/s
        var campioni = SegnaliSintetici.DaFunzione(t => 400 - 300 * Math.Cos(2 * Math.PI * 0.5 * t), 4.0);

        var segnale = ElaborazioneSegnale.Elabora(campioni);

        double teorica = 2 * Math.PI * 0.5 * 0.3;
        Assert.InRange(segnale.VelocitaMs.Max(), teorica * 0.98, teorica * 1.02);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void PochiCampioni_SegnaleVuotoSenzaEccezioni(int quanti)
    {
        var campioni = Enumerable.Range(0, quanti).Select(i => new Campione(i * 0.01, 100)).ToList();

        var segnale = ElaborazioneSegnale.Elabora(campioni);

        Assert.Equal(0, segnale.Lunghezza);
    }

    [Fact]
    public void DueCampioniVicini_NessunaEccezione()
    {
        var segnale = ElaborazioneSegnale.Elabora([new Campione(0, 100), new Campione(0.001, 101)]);

        Assert.True(segnale.Lunghezza <= 2);
    }

    [Fact]
    public void Derivata_ComeDifferenzeCentrali()
    {
        var d = ElaborazioneSegnale.Derivata([0, 1, 4, 9], 1);

        Assert.Equal(new double[] { 1, 2, 4, 5 }, d);
    }
}
```

- [ ] **Passo 3: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~ElaborazioneSegnaleTest"`
Atteso: la compilazione fallisce, perché `ElaborazioneSegnale`, `FiltroButterworth` e `SegnaleFiltrato` non esistono ancora.

- [ ] **Passo 4: scrivere l'implementazione**

`src/ErgoSpeed.Analysis/Segnale/SegnaleFiltrato.cs`:

```csharp
namespace ErgoSpeed.Analysis.Segnale;

/// <summary>Segnale a passo costante 1/Fs: posizione (m), velocità (m/s), accelerazione (m/s²).</summary>
public sealed class SegnaleFiltrato(double t0, double fs, double[] posizioneM, double[] velocitaMs, double[] accelerazioneMs2)
{
    public static SegnaleFiltrato Vuoto { get; } = new(0, 1000, [], [], []);

    public double T0 { get; } = t0;
    public double Fs { get; } = fs;
    public double[] PosizioneM { get; } = posizioneM;
    public double[] VelocitaMs { get; } = velocitaMs;
    public double[] AccelerazioneMs2 { get; } = accelerazioneMs2;
    public int Lunghezza => PosizioneM.Length;

    public double Tempo(int indice) => T0 + indice / Fs;
}
```

`src/ErgoSpeed.Analysis/Segnale/FiltroButterworth.cs`:

```csharp
namespace ErgoSpeed.Analysis.Segnale;

/// <summary>Passa-basso Butterworth del 4° ordine (due sezioni del secondo ordine), applicato in avanti e all'indietro.</summary>
public static class FiltroButterworth
{
    private static readonly double[] FattoriQ =
        [1 / (2 * Math.Cos(Math.PI / 8)), 1 / (2 * Math.Cos(3 * Math.PI / 8))];

    public static double[] FiltraFaseZero(double[] x, double fs, double taglioHz)
    {
        int n = x.Length;
        if (n < 2) return (double[])x.Clone();

        // Estensione dispari ai due lati per ridurre gli effetti di bordo.
        int pad = Math.Min(n - 1, (int)(3 * fs / taglioHz));
        var esteso = new double[n + 2 * pad];
        for (int i = 0; i < pad; i++) esteso[i] = 2 * x[0] - x[pad - i];
        Array.Copy(x, 0, esteso, pad, n);
        for (int i = 0; i < pad; i++) esteso[pad + n + i] = 2 * x[n - 1] - x[n - 2 - i];

        var sezioni = FattoriQ.Select(q => Biquad.PassaBasso(fs, taglioHz, q)).ToArray();
        foreach (var s in sezioni) s.Filtra(esteso);
        Array.Reverse(esteso);
        foreach (var s in sezioni) s.Filtra(esteso);
        Array.Reverse(esteso);

        var y = new double[n];
        Array.Copy(esteso, pad, y, 0, n);
        return y;
    }

    private readonly record struct Biquad(double B0, double B1, double B2, double A1, double A2)
    {
        public static Biquad PassaBasso(double fs, double fc, double q)
        {
            double w0 = 2 * Math.PI * fc / fs, cos = Math.Cos(w0), alfa = Math.Sin(w0) / (2 * q), a0 = 1 + alfa;
            return new Biquad((1 - cos) / 2 / a0, (1 - cos) / a0, (1 - cos) / 2 / a0, -2 * cos / a0, (1 - alfa) / a0);
        }

        /// <summary>Forma diretta II trasposta, sul posto; stato iniziale a regime sul primo valore.</summary>
        public void Filtra(double[] x)
        {
            if (x.Length == 0) return;
            double z2 = (B2 - A2) * x[0];
            double z1 = (B1 - A1) * x[0] + z2;
            for (int i = 0; i < x.Length; i++)
            {
                double xi = x[i];
                double y = B0 * xi + z1;
                z1 = B1 * xi - A1 * y + z2;
                z2 = B2 * xi - A2 * y;
                x[i] = y;
            }
        }
    }
}
```

`src/ErgoSpeed.Analysis/Segnale/ElaborazioneSegnale.cs`:

```csharp
namespace ErgoSpeed.Analysis.Segnale;

public static class ElaborazioneSegnale
{
    public const double FrequenzaCampionamento = 1000.0;
    public const double FrequenzaTaglio = 10.0;

    public static SegnaleFiltrato Elabora(IReadOnlyList<Campione> campioni,
        double fs = FrequenzaCampionamento, double taglioHz = FrequenzaTaglio)
    {
        if (campioni.Count < 2) return SegnaleFiltrato.Vuoto;
        var posizione = Ricampiona(campioni, fs);
        if (posizione.Length < 3) return SegnaleFiltrato.Vuoto;

        var filtrata = FiltroButterworth.FiltraFaseZero(posizione, fs, taglioHz);
        var velocita = Derivata(filtrata, fs);
        var accelerazione = Derivata(velocita, fs);
        return new SegnaleFiltrato(campioni[0].TempoS, fs, filtrata, velocita, accelerazione);
    }

    /// <summary>Interpolazione lineare a passo 1/fs da t0 a tN compresi; risultato in metri.</summary>
    public static double[] Ricampiona(IReadOnlyList<Campione> campioni, double fs)
    {
        double t0 = campioni[0].TempoS, tN = campioni[^1].TempoS;
        int n = (int)Math.Floor((tN - t0) * fs + 1e-9) + 1;
        var y = new double[n];
        int j = 0;
        for (int i = 0; i < n; i++)
        {
            double t = t0 + i / fs;
            while (j < campioni.Count - 2 && campioni[j + 1].TempoS < t) j++;
            var a = campioni[j];
            var b = campioni[Math.Min(j + 1, campioni.Count - 1)];
            double u = b.TempoS > a.TempoS ? Math.Clamp((t - a.TempoS) / (b.TempoS - a.TempoS), 0, 1) : 0;
            y[i] = (a.PosizioneMm + (b.PosizioneMm - a.PosizioneMm) * u) / 1000.0;
        }
        return y;
    }

    /// <summary>Differenze centrali all'interno, differenze unilaterali agli estremi.</summary>
    public static double[] Derivata(double[] x, double fs)
    {
        int n = x.Length;
        var d = new double[n];
        if (n < 2) return d;
        d[0] = (x[1] - x[0]) * fs;
        d[n - 1] = (x[n - 1] - x[n - 2]) * fs;
        for (int i = 1; i < n - 1; i++) d[i] = (x[i + 1] - x[i - 1]) * fs / 2;
        return d;
    }
}
```

- [ ] **Passo 5: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~ElaborazioneSegnaleTest"`
Atteso: 7 test superati (la `Theory` conta come 2).

- [ ] **Passo 6: commit**

```powershell
git add -A
git commit -m "Elaborazione del segnale: ricampionamento, Butterworth a fase zero, derivate" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 3: Rilevamento delle fasi

**File:**
- Creare: `src/ErgoSpeed.Analysis/Ripetizioni/ParametriRilevamento.cs`
- Creare: `src/ErgoSpeed.Analysis/Ripetizioni/RilevatoreFasi.cs`
- Test: `tests/ErgoSpeed.Tests/RilevatoreFasiTest.cs`

**Interfacce:**
- Usa: `SegnaleFiltrato`, `ElaborazioneSegnale.Elabora` (Task 2); `Traiettoria.Squat` (Task 2, test).
- Produce (namespace `ErgoSpeed.Analysis.Ripetizioni`):
  - `enum VersoFase { Concentrica, Eccentrica }`;
  - `sealed record ParametriRilevamento`, con le proprietà `init` `AmpiezzaMinimaMm = 100`, `DurataMinimaS = 0.15`, `SogliaVelocitaMs = 0.05`, `FermoFineFaseS = 0.10`, `ConcentricaVersoAlto = true`, `IniziaConEccentrica = true`;
  - `sealed record Fase(VersoFase Verso, int Inizio, int Fine)`, con indici compresi nel segnale filtrato;
  - `RilevatoreFasi.Trova(SegnaleFiltrato, ParametriRilevamento, bool soloChiuse = false) : IReadOnlyList<Fase>`.

- [ ] **Passo 1: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/RilevatoreFasiTest.cs`:

```csharp
using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public class RilevatoreFasiTest
{
    private static readonly ParametriRilevamento Predefiniti = new();

    [Fact]
    public void SquatSintetico_TreDisceseETreSalite_TremolioIgnorato()
    {
        var segnale = ElaborazioneSegnale.Elabora(Traiettoria.Squat(3).Campioni());

        var fasi = RilevatoreFasi.Trova(segnale, Predefiniti);

        Assert.Equal(
            new[] { VersoFase.Eccentrica, VersoFase.Concentrica, VersoFase.Eccentrica,
                    VersoFase.Concentrica, VersoFase.Eccentrica, VersoFase.Concentrica },
            fasi.Select(f => f.Verso));
        foreach (var f in fasi)
        {
            double ampiezzaMm = Math.Abs(segnale.PosizioneM[f.Fine] - segnale.PosizioneM[f.Inizio]) * 1000;
            Assert.InRange(ampiezzaMm, 590, 605);
        }
    }

    [Fact]
    public void LePauseNonEntranoNelleFasi()
    {
        var segnale = ElaborazioneSegnale.Elabora(Traiettoria.Squat(1).Campioni());

        var fasi = RilevatoreFasi.Trova(segnale, Predefiniti);

        // la discesa parte a 0,5 s dopo mezzo secondo di fermo
        Assert.InRange(segnale.Tempo(fasi[0].Inizio), 0.48, 0.53);
        // la salita dura 0,6 s: la fase non deve includere le pause prima e dopo
        double durataSalita = (fasi[1].Fine - fasi[1].Inizio) / segnale.Fs;
        Assert.InRange(durataSalita, 0.55, 0.62);
    }

    [Fact]
    public void VersoInvertito_LaPrimaDiscesaDiventaConcentrica()
    {
        var segnale = ElaborazioneSegnale.Elabora(Traiettoria.Squat(1).Campioni());

        var fasi = RilevatoreFasi.Trova(segnale, Predefiniti with { ConcentricaVersoAlto = false });

        Assert.Equal(new[] { VersoFase.Concentrica, VersoFase.Eccentrica }, fasi.Select(f => f.Verso));
    }

    [Fact]
    public void SoloTremoliiEFermi_NessunaFase()
    {
        var traiettoria = new Traiettoria(400).Fermo(1).VaiA(405, 0.1).VaiA(400, 0.1).Fermo(1).VaiA(395, 0.2).Fermo(1);

        var fasi = RilevatoreFasi.Trova(ElaborazioneSegnale.Elabora(traiettoria.Campioni()), Predefiniti);

        Assert.Empty(fasi);
    }

    [Fact]
    public void SoloChiuse_EscludeLaFaseAncoraInCorso()
    {
        // taglio a 6,3 s: a metà della terza salita (6,0 → 6,6 s)
        var campioni = Traiettoria.Squat(3).Campioni().Where(c => c.TempoS < 6.3).ToList();
        var segnale = ElaborazioneSegnale.Elabora(campioni);

        var tutte = RilevatoreFasi.Trova(segnale, Predefiniti);
        var chiuse = RilevatoreFasi.Trova(segnale, Predefiniti, soloChiuse: true);

        Assert.Equal(6, tutte.Count);
        Assert.Equal(VersoFase.Concentrica, tutte[^1].Verso);
        Assert.Equal(5, chiuse.Count);
        Assert.Equal(VersoFase.Eccentrica, chiuse[^1].Verso);
    }

    [Fact]
    public void SegnaleVuoto_NessunaFase()
    {
        Assert.Empty(RilevatoreFasi.Trova(SegnaleFiltrato.Vuoto, Predefiniti));
    }
}
```

- [ ] **Passo 2: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~RilevatoreFasiTest"`
Atteso: la compilazione fallisce, perché `RilevatoreFasi`, `ParametriRilevamento` e `VersoFase` non esistono ancora.

- [ ] **Passo 3: scrivere l'implementazione**

`src/ErgoSpeed.Analysis/Ripetizioni/ParametriRilevamento.cs`:

```csharp
namespace ErgoSpeed.Analysis.Ripetizioni;

public enum VersoFase { Concentrica, Eccentrica }

public sealed record ParametriRilevamento
{
    public double AmpiezzaMinimaMm { get; init; } = 100;
    public double DurataMinimaS { get; init; } = 0.15;
    public double SogliaVelocitaMs { get; init; } = 0.05;
    public double FermoFineFaseS { get; init; } = 0.10;
    /// <summary>true: la fase concentrica corrisponde a un aumento della posizione (filo che esce).</summary>
    public bool ConcentricaVersoAlto { get; init; } = true;
    /// <summary>true: ogni ripetizione abbina la concentrica all'eccentrica che la precede (es. squat).</summary>
    public bool IniziaConEccentrica { get; init; } = true;
}

/// <summary>Una fase valida: indici (compresi) nel segnale filtrato.</summary>
public sealed record Fase(VersoFase Verso, int Inizio, int Fine);
```

`src/ErgoSpeed.Analysis/Ripetizioni/RilevatoreFasi.cs`:

```csharp
using ErgoSpeed.Analysis.Segnale;

namespace ErgoSpeed.Analysis.Ripetizioni;

public static class RilevatoreFasi
{
    /// <summary>
    /// Divide il segnale in fasi di movimento nello stesso verso con |v| ≥ soglia, unendo le pause
    /// più brevi di FermoFineFaseS. Tiene solo le fasi con ampiezza e durata minime.
    /// Con soloChiuse esclude le fasi che finiscono a meno di FermoFineFaseS dalla fine del segnale.
    /// </summary>
    public static IReadOnlyList<Fase> Trova(SegnaleFiltrato s, ParametriRilevamento p, bool soloChiuse = false)
    {
        var v = s.VelocitaMs;
        int n = v.Length;
        int bucoMassimo = (int)Math.Round(p.FermoFineFaseS * s.Fs);
        var fasi = new List<Fase>();

        int i = 0;
        while (i < n)
        {
            int segno = Segno(v[i], p.SogliaVelocitaMs);
            if (segno == 0) { i++; continue; }

            int inizio = i, j = i;
            while (true)
            {
                while (j < n && Segno(v[j], p.SogliaVelocitaMs) == segno) j++;
                int k = j;
                while (k < n && Segno(v[k], p.SogliaVelocitaMs) == 0) k++;
                if (k < n && Segno(v[k], p.SogliaVelocitaMs) == segno && k - j <= bucoMassimo) { j = k; continue; }
                break;
            }
            int fine = j - 1;
            i = j;

            if (soloChiuse && n - 1 - fine < bucoMassimo) continue;
            double ampiezzaMm = Math.Abs(s.PosizioneM[fine] - s.PosizioneM[inizio]) * 1000;
            double durataS = (fine - inizio) / s.Fs;
            if (ampiezzaMm < p.AmpiezzaMinimaMm || durataS < p.DurataMinimaS) continue;

            bool versoAlto = segno > 0;
            var verso = versoAlto == p.ConcentricaVersoAlto ? VersoFase.Concentrica : VersoFase.Eccentrica;
            fasi.Add(new Fase(verso, inizio, fine));
        }
        return fasi;
    }

    private static int Segno(double v, double soglia) => v >= soglia ? 1 : v <= -soglia ? -1 : 0;
}
```

- [ ] **Passo 4: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~RilevatoreFasiTest"`
Atteso: 6 test superati.

- [ ] **Passo 5: commit**

```powershell
git add -A
git commit -m "Rilevamento delle fasi concentriche ed eccentriche con soglie minime" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 4: Misure di fase e della fase propulsiva

**File:**
- Creare: `src/ErgoSpeed.Analysis/Ripetizioni/CalcoloMisure.cs`
- Test: `tests/ErgoSpeed.Tests/CalcoloMisureTest.cs`

**Interfacce:**
- Usa: `SegnaleFiltrato` (Task 2); `Fase`, `VersoFase`, `ParametriRilevamento`, `RilevatoreFasi.Trova` (Task 3).
- Produce (namespace `ErgoSpeed.Analysis.Ripetizioni`):
  - `sealed record MisureFase(VersoFase Verso, double InizioS, double AmpiezzaMm, double DurataS, double VelocitaMediaMs, double VelocitaPiccoMs, double TempoAlPiccoS, double PosizionePiccoMm)`. Le velocità sono in valore positivo nel verso della fase;
  - `sealed record MisurePropulsive(double DurataPropulsivaS, double PercentualePropulsiva, double MpvMs, double ForzaMediaN, double PotenzaMediaW, double PotenzaPiccoW)`. `PercentualePropulsiva` è un valore tra 0 e 1;
  - `CalcoloMisure.G = 9.81`;
  - `CalcoloMisure.MisuraFase(SegnaleFiltrato, Fase, ParametriRilevamento) : MisureFase`;
  - `CalcoloMisure.MisuraPropulsiva(SegnaleFiltrato, Fase, ParametriRilevamento, double massaSistemaKg) : MisurePropulsive`.

Valori attesi per una salita a mezzo coseno da 100 a 700 mm in 0,5 s, verificati con il prototipo:
- velocità di picco teorica π·0,6/(2·0,5) = 1,885 m/s;
- accelerazione minima teorica −11,84 m/s², che scende sotto −g a t ≈ 0,405 s;
- durata propulsiva teorica ≈ 0,401 s (il prototipo con il filtro dà 0,413 s);
- forza media propulsiva con 50 kg ≈ 616 N teorica, circa 598 N con il filtro.

- [ ] **Passo 1: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/CalcoloMisureTest.cs`:

```csharp
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Analysis.Segnale;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public class CalcoloMisureTest
{
    private static readonly ParametriRilevamento Predefiniti = new();

    // 0,5 s fermo, salita 100 → 700 mm in 0,5 s, 0,5 s fermo
    private static (SegnaleFiltrato Segnale, Fase Salita) Salita()
    {
        var segnale = ElaborazioneSegnale.Elabora(new Traiettoria(100).Fermo(0.5).VaiA(700, 0.5).Fermo(0.5).Campioni());
        var fase = Assert.Single(RilevatoreFasi.Trova(segnale, Predefiniti));
        return (segnale, fase);
    }

    [Fact]
    public void MisuraFase_SalitaAMezzoCoseno()
    {
        var (segnale, fase) = Salita();

        var m = CalcoloMisure.MisuraFase(segnale, fase, Predefiniti);

        Assert.Equal(VersoFase.Concentrica, m.Verso);
        Assert.InRange(m.AmpiezzaMm, 595, 605);
        Assert.InRange(m.DurataS, 0.48, 0.52);
        Assert.InRange(m.VelocitaMediaMs, 1.16, 1.22);
        Assert.InRange(m.VelocitaPiccoMs, 1.885 * 0.98, 1.885 * 1.02);
        Assert.InRange(m.TempoAlPiccoS, 0.22, 0.27);
        Assert.InRange(m.PosizionePiccoMm, 280, 320);
        Assert.InRange(m.InizioS, 0.48, 0.52);
    }

    [Fact]
    public void FasePropulsiva_DurataEntroQuindiciMillisecondi()
    {
        var (segnale, fase) = Salita();

        var p = CalcoloMisure.MisuraPropulsiva(segnale, fase, Predefiniti, massaSistemaKg: 50);

        Assert.InRange(p.DurataPropulsivaS, 0.401 - 0.015, 0.401 + 0.015);
        Assert.InRange(p.PercentualePropulsiva, 0.75, 0.88);
        Assert.True(p.MpvMs > CalcoloMisure.MisuraFase(segnale, fase, Predefiniti).VelocitaMediaMs);
    }

    [Fact]
    public void FasePropulsiva_ForzaEPotenza()
    {
        var (segnale, fase) = Salita();

        var p = CalcoloMisure.MisuraPropulsiva(segnale, fase, Predefiniti, massaSistemaKg: 50);

        Assert.InRange(p.ForzaMediaN, 616 * 0.95, 616 * 1.05);
        Assert.True(p.PotenzaMediaW > 0);
        Assert.True(p.PotenzaPiccoW >= p.PotenzaMediaW);
    }

    [Fact]
    public void FaseEccentrica_VelocitaInValorePositivo()
    {
        var segnale = ElaborazioneSegnale.Elabora(new Traiettoria(700).Fermo(0.5).VaiA(100, 0.8).Fermo(0.5).Campioni());
        var fase = Assert.Single(RilevatoreFasi.Trova(segnale, Predefiniti));

        var m = CalcoloMisure.MisuraFase(segnale, fase, Predefiniti);

        Assert.Equal(VersoFase.Eccentrica, m.Verso);
        Assert.InRange(m.VelocitaMediaMs, 0.70, 0.78);
        Assert.InRange(m.VelocitaPiccoMs, 1.178 * 0.98, 1.178 * 1.02);
    }
}
```

- [ ] **Passo 2: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~CalcoloMisureTest"`
Atteso: la compilazione fallisce, perché `CalcoloMisure` non esiste ancora.

- [ ] **Passo 3: scrivere l'implementazione**

`src/ErgoSpeed.Analysis/Ripetizioni/CalcoloMisure.cs`:

```csharp
using ErgoSpeed.Analysis.Segnale;

namespace ErgoSpeed.Analysis.Ripetizioni;

public sealed record MisureFase(VersoFase Verso, double InizioS, double AmpiezzaMm, double DurataS,
    double VelocitaMediaMs, double VelocitaPiccoMs, double TempoAlPiccoS, double PosizionePiccoMm);

public sealed record MisurePropulsive(double DurataPropulsivaS, double PercentualePropulsiva, double MpvMs,
    double ForzaMediaN, double PotenzaMediaW, double PotenzaPiccoW);

public static class CalcoloMisure
{
    public const double G = 9.81;

    public static MisureFase MisuraFase(SegnaleFiltrato s, Fase f, ParametriRilevamento p)
    {
        double segno = SegnoFisico(f, p);
        double somma = 0, picco = double.MinValue;
        int iPicco = f.Inizio;
        for (int i = f.Inizio; i <= f.Fine; i++)
        {
            double v = s.VelocitaMs[i] * segno;
            somma += v;
            if (v > picco) { picco = v; iPicco = i; }
        }
        int campioni = f.Fine - f.Inizio + 1;
        return new MisureFase(
            f.Verso,
            s.Tempo(f.Inizio),
            Math.Abs(s.PosizioneM[f.Fine] - s.PosizioneM[f.Inizio]) * 1000,
            (f.Fine - f.Inizio) / s.Fs,
            somma / campioni,
            picco,
            (iPicco - f.Inizio) / s.Fs,
            Math.Abs(s.PosizioneM[iPicco] - s.PosizioneM[f.Inizio]) * 1000);
    }

    /// <summary>
    /// Fase propulsiva: dall'inizio della fase al primo istante, dopo il picco di velocità,
    /// in cui l'accelerazione (nel verso della fase) scende sotto −g; altrimenti fino alla fine.
    /// Forza = massa del sistema × (a + g); potenza = forza × velocità.
    /// </summary>
    public static MisurePropulsive MisuraPropulsiva(SegnaleFiltrato s, Fase f, ParametriRilevamento p, double massaSistemaKg)
    {
        double segno = SegnoFisico(f, p);
        int iPicco = f.Inizio;
        double picco = double.MinValue;
        for (int i = f.Inizio; i <= f.Fine; i++)
        {
            double v = s.VelocitaMs[i] * segno;
            if (v > picco) { picco = v; iPicco = i; }
        }

        int fineProp = f.Fine;
        for (int i = iPicco; i <= f.Fine; i++)
        {
            if (s.AccelerazioneMs2[i] * segno < -G) { fineProp = i; break; }
        }

        double sommaV = 0, sommaF = 0, sommaP = 0, piccoP = double.MinValue;
        for (int i = f.Inizio; i <= fineProp; i++)
        {
            double v = s.VelocitaMs[i] * segno;
            double forza = massaSistemaKg * (s.AccelerazioneMs2[i] * segno + G);
            double potenza = forza * v;
            sommaV += v;
            sommaF += forza;
            sommaP += potenza;
            piccoP = Math.Max(piccoP, potenza);
        }

        int campioni = fineProp - f.Inizio + 1;
        double durataProp = (fineProp - f.Inizio) / s.Fs;
        double durataFase = (f.Fine - f.Inizio) / s.Fs;
        return new MisurePropulsive(durataProp, durataFase > 0 ? durataProp / durataFase : 0,
            sommaV / campioni, sommaF / campioni, sommaP / campioni, piccoP);
    }

    /// <summary>+1 se la fase va verso posizioni crescenti, −1 altrimenti.</summary>
    private static double SegnoFisico(Fase f, ParametriRilevamento p) =>
        (f.Verso == VersoFase.Concentrica) == p.ConcentricaVersoAlto ? 1 : -1;
}
```

- [ ] **Passo 4: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~CalcoloMisureTest"`
Atteso: 4 test superati. Se `FasePropulsiva_DurataEntroQuindiciMillisecondi` fallisce di poco, riportare il valore misurato all'utente. Non allargare la tolleranza da soli: è scritta nella specifica (§15).

- [ ] **Passo 5: commit**

```powershell
git add -A
git commit -m "Misure di fase, fase propulsiva, MPV, forza e potenza" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 5: Analisi della serie (ripetizioni, modalità dal vivo, collaudo sulla registrazione reale)

**File:**
- Creare: `src/ErgoSpeed.Analysis/Ripetizioni/AnalisiSerie.cs`
- Test: `tests/ErgoSpeed.Tests/AnalisiSerieTest.cs`

**Interfacce:**
- Usa: `Campione`, `FormatoErgoSpeed` (Task 1); `ElaborazioneSegnale` (Task 2); `RilevatoreFasi`, `ParametriRilevamento` (Task 3); `CalcoloMisure`, `MisureFase`, `MisurePropulsive` (Task 4).
- Produce (namespace `ErgoSpeed.Analysis.Ripetizioni`):
  - `enum MetricaPrincipale { Mpv, VelocitaMedia }`;
  - `sealed record Ripetizione(int Numero, MisureFase Concentrica, MisurePropulsive Propulsiva, MisureFase? Eccentrica)`, con il metodo `double Valore(MetricaPrincipale)`;
  - `AnalisiSerie.Analizza(IReadOnlyList<Campione> campioni, ParametriRilevamento p, double massaSistemaKg, double? tempoCorrenteS = null) : IReadOnlyList<Ripetizione>`.

Riepilogo del vecchio programma per la registrazione del 2/11/2024 (squat, 10 kg). Ampiezze concentriche: 654, 681, 681, 714, 679 mm. Velocità medie: 1,273, 1,108, 1,368, 1,296, 1,273 m/s. Il prototipo ha ottenuto ampiezze di 655, 682, 683, 715, 680 mm e velocità di 1,285, 1,135, 1,357, 1,336, 1,289 m/s.

- [ ] **Passo 1: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/AnalisiSerieTest.cs`:

```csharp
using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Formati;
using ErgoSpeed.Analysis.Ripetizioni;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public class AnalisiSerieTest
{
    private static readonly ParametriRilevamento Predefiniti = new();

    private static IReadOnlyList<Campione> Registrazione() =>
        FormatoErgoSpeed.LeggiFileGrezzo(Percorsi.Dati("registrazione_2024-11-02.csv"));

    [Fact]
    public void RegistrazioneReale_CinqueRipetizioniCoerentiConIlVecchioProgramma()
    {
        double[] ampiezzeVecchie = [654, 681, 681, 714, 679];
        double[] velocitaVecchie = [1.273, 1.108, 1.368, 1.296, 1.273];

        var ripetizioni = AnalisiSerie.Analizza(Registrazione(), Predefiniti, massaSistemaKg: 10);

        Assert.Equal(5, ripetizioni.Count);
        for (int i = 0; i < 5; i++)
        {
            Assert.Equal(i + 1, ripetizioni[i].Numero);
            Assert.InRange(ripetizioni[i].Concentrica.AmpiezzaMm, ampiezzeVecchie[i] - 20, ampiezzeVecchie[i] + 20);
            Assert.InRange(ripetizioni[i].Concentrica.VelocitaMediaMs, velocitaVecchie[i] * 0.85, velocitaVecchie[i] * 1.15);
            Assert.NotNull(ripetizioni[i].Eccentrica);
        }
    }

    [Fact]
    public void RegistrazioneCheIniziaInMovimento_PrimaEccentricaPartedalPrimoCampione()
    {
        var ripetizioni = AnalisiSerie.Analizza(Registrazione(), Predefiniti, massaSistemaKg: 10);

        Assert.InRange(ripetizioni[0].Eccentrica!.InizioS, 0.0141, 0.02);
        Assert.InRange(ripetizioni[0].Eccentrica!.AmpiezzaMm, 640, 690);
    }

    [Fact]
    public void IniziaConConcentrica_AbbinaLEccentricaSuccessiva()
    {
        var p = Predefiniti with { IniziaConEccentrica = false };

        var ripetizioni = AnalisiSerie.Analizza(Registrazione(), p, massaSistemaKg: 10);

        Assert.Equal(5, ripetizioni.Count);
        Assert.All(ripetizioni, r => Assert.True(r.Eccentrica!.InizioS > r.Concentrica.InizioS));
    }

    [Fact]
    public void DalVivo_LaRipetizioneInCorsoNonVieneContata()
    {
        var campioni = Traiettoria.Squat(3).Campioni().Where(c => c.TempoS < 6.3).ToList();

        var dalVivo = AnalisiSerie.Analizza(campioni, Predefiniti, 10, tempoCorrenteS: 6.3);
        var aPosteriori = AnalisiSerie.Analizza(campioni, Predefiniti, 10);

        Assert.Equal(2, dalVivo.Count);
        Assert.Equal(3, aPosteriori.Count);
    }

    [Fact]
    public void DalVivo_FineSerie_UltimaRipetizioneChiusaDalTempoCorrente()
    {
        var traiettoria = Traiettoria.Squat(3);

        var ripetizioni = AnalisiSerie.Analizza(traiettoria.Campioni(), Predefiniti, 10, tempoCorrenteS: traiettoria.Durata);

        Assert.Equal(3, ripetizioni.Count);
    }

    [Fact]
    public void SoloFermiETremolii_NessunaRipetizione()
    {
        var traiettoria = new Traiettoria(400).Fermo(2).VaiA(405, 0.1).VaiA(400, 0.1).Fermo(2);

        Assert.Empty(AnalisiSerie.Analizza(traiettoria.Campioni(), Predefiniti, 10));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void PochiCampioni_NessunaRipetizioneSenzaEccezioni(int quanti)
    {
        var campioni = Enumerable.Range(0, quanti).Select(i => new Campione(i * 0.001, 100 + i)).ToList();

        Assert.Empty(AnalisiSerie.Analizza(campioni, Predefiniti, 10, tempoCorrenteS: 1.0));
        Assert.Empty(AnalisiSerie.Analizza(campioni, Predefiniti, 10));
    }

    [Fact]
    public void Valore_RestituisceLaMetricaScelta()
    {
        var r = AnalisiSerie.Analizza(Registrazione(), Predefiniti, 10)[0];

        Assert.Equal(r.Propulsiva.MpvMs, r.Valore(MetricaPrincipale.Mpv));
        Assert.Equal(r.Concentrica.VelocitaMediaMs, r.Valore(MetricaPrincipale.VelocitaMedia));
    }
}
```

- [ ] **Passo 2: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~AnalisiSerieTest"`
Atteso: la compilazione fallisce, perché `AnalisiSerie`, `Ripetizione` e `MetricaPrincipale` non esistono ancora.

- [ ] **Passo 3: scrivere l'implementazione**

`src/ErgoSpeed.Analysis/Ripetizioni/AnalisiSerie.cs`:

```csharp
using ErgoSpeed.Analysis.Segnale;

namespace ErgoSpeed.Analysis.Ripetizioni;

public enum MetricaPrincipale { Mpv, VelocitaMedia }

public sealed record Ripetizione(int Numero, MisureFase Concentrica, MisurePropulsive Propulsiva, MisureFase? Eccentrica)
{
    public double Valore(MetricaPrincipale metrica) =>
        metrica == MetricaPrincipale.Mpv ? Propulsiva.MpvMs : Concentrica.VelocitaMediaMs;
}

public static class AnalisiSerie
{
    /// <summary>
    /// Calcola le ripetizioni di una serie. Se tempoCorrenteS è indicato (modalità dal vivo), aggiunge un
    /// campione fermo all'ultima posizione fino a quell'istante (il sensore non invia dati se il filo non si
    /// muove) e conta solo le fasi chiuse.
    /// </summary>
    public static IReadOnlyList<Ripetizione> Analizza(IReadOnlyList<Campione> campioni, ParametriRilevamento p,
        double massaSistemaKg, double? tempoCorrenteS = null)
    {
        bool dalVivo = tempoCorrenteS is not null;
        IReadOnlyList<Campione> dati = campioni;
        if (dalVivo && campioni.Count > 0 && tempoCorrenteS!.Value > campioni[^1].TempoS)
            dati = [.. campioni, new Campione(tempoCorrenteS.Value, campioni[^1].PosizioneMm)];

        var segnale = ElaborazioneSegnale.Elabora(dati);
        var fasi = RilevatoreFasi.Trova(segnale, p, soloChiuse: dalVivo);

        var ripetizioni = new List<Ripetizione>();
        for (int k = 0; k < fasi.Count; k++)
        {
            if (fasi[k].Verso != VersoFase.Concentrica) continue;
            int vicina = p.IniziaConEccentrica ? k - 1 : k + 1;
            Fase? eccentrica = vicina >= 0 && vicina < fasi.Count && fasi[vicina].Verso == VersoFase.Eccentrica
                ? fasi[vicina]
                : null;

            ripetizioni.Add(new Ripetizione(
                ripetizioni.Count + 1,
                CalcoloMisure.MisuraFase(segnale, fasi[k], p),
                CalcoloMisure.MisuraPropulsiva(segnale, fasi[k], p, massaSistemaKg),
                eccentrica is null ? null : CalcoloMisure.MisuraFase(segnale, eccentrica, p)));
        }
        return ripetizioni;
    }
}
```

- [ ] **Passo 4: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~AnalisiSerieTest"`
Atteso: 10 test superati. Se il collaudo sulla registrazione reale fallisce, riportare le ampiezze e le velocità ottenute: la specifica (§15) chiede di analizzare le differenze, non di nasconderle.

- [ ] **Passo 5: eseguire tutti i test**

Comando: `dotnet test`
Atteso: tutti superati.

- [ ] **Passo 6: commit**

```powershell
git add -A
git commit -m "Analisi della serie: ripetizioni, modalita dal vivo, collaudo sulla registrazione reale" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 6: Profili carico-velocità e forza-velocità

**File:**
- Creare: `src/ErgoSpeed.Analysis/Profili/Regressione.cs`
- Creare: `src/ErgoSpeed.Analysis/Profili/CalcoloProfili.cs`
- Test: `tests/ErgoSpeed.Tests/CalcoloProfiliTest.cs`

**Interfacce:**
- Usa: `MetricaPrincipale` (Task 5).
- Produce (namespace `ErgoSpeed.Analysis.Profili`):
  - `readonly record struct RisultatoRegressione(double Intercetta, double Pendenza, double R2)`;
  - `Regressione.Lineare(IReadOnlyList<double> x, IReadOnlyList<double> y) : RisultatoRegressione`;
  - `sealed record PuntoCaricoVelocita(double CaricoKg, double VelocitaMs)`;
  - `sealed record ZonaPercentuale(int Percentuale, double CaricoKg, double VelocitaMs)`;
  - `sealed record ProfiloCaricoVelocita(MetricaPrincipale Metrica, double A, double B, double R2, double MvtMs, double UnoRmKg, double CaricoMinKg, double CaricoMaxKg, IReadOnlyList<PuntoCaricoVelocita> Punti)`, con i metodi `VelocitaPrevista(double)`, `Contiene(double)` e `TabellaZone()`;
  - `sealed record PuntoForzaVelocita(double CaricoKg, double ForzaN, double VelocitaMs)`;
  - `sealed record ProfiloForzaVelocita(double F0N, double V0Ms, double PmaxW, double Sfv, double R2, double MassaCorporeaKg, double CaricoOttimaleKg, IReadOnlyList<PuntoForzaVelocita> Punti)`, con `F0NKg` e `PmaxWKg`;
  - `CalcoloProfili.CarichiMinimi = 3`;
  - `CalcoloProfili.CaricoVelocita(IEnumerable<PuntoCaricoVelocita>, double mvtMs, MetricaPrincipale) : ProfiloCaricoVelocita`;
  - `CalcoloProfili.ForzaVelocita(IEnumerable<PuntoForzaVelocita>, double massaCorporeaKg) : ProfiloForzaVelocita`.

- [ ] **Passo 1: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/CalcoloProfiliTest.cs`:

```csharp
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Tests;

public class CalcoloProfiliTest
{
    // v = 1,5 − 0,01·carico; a 40 kg c'è anche una ripetizione più lenta, da ignorare
    private static readonly PuntoCaricoVelocita[] PuntiCV =
    [
        new(20, 1.3), new(40, 1.1), new(40, 0.95), new(60, 0.9), new(80, 0.7),
    ];

    [Fact]
    public void CaricoVelocita_RicostruisceRettaE1RM()
    {
        var profilo = CalcoloProfili.CaricoVelocita(PuntiCV, mvtMs: 0.30, MetricaPrincipale.Mpv);

        Assert.InRange(profilo.A, 1.499, 1.501);
        Assert.InRange(profilo.B, -0.01001, -0.00999);
        Assert.InRange(profilo.R2, 0.9999, 1.0);
        Assert.InRange(profilo.UnoRmKg, 119.9, 120.1);
        Assert.Equal(20, profilo.CaricoMinKg);
        Assert.Equal(80, profilo.CaricoMaxKg);
        Assert.Equal(4, profilo.Punti.Count);
        Assert.Equal(MetricaPrincipale.Mpv, profilo.Metrica);
    }

    [Fact]
    public void CaricoVelocita_TabellaZoneDa40a100()
    {
        var zone = CalcoloProfili.CaricoVelocita(PuntiCV, 0.30, MetricaPrincipale.Mpv).TabellaZone();

        Assert.Equal(13, zone.Count);
        Assert.Equal(40, zone[0].Percentuale);
        Assert.InRange(zone[0].CaricoKg, 47.9, 48.1);
        Assert.InRange(zone[0].VelocitaMs, 1.019, 1.021);
        Assert.Equal(100, zone[^1].Percentuale);
        Assert.InRange(zone[^1].VelocitaMs, 0.299, 0.301);
    }

    [Fact]
    public void CaricoVelocita_MenoDiTreCarichiDiversi_ErroreChiaro()
    {
        PuntoCaricoVelocita[] stessoCarico = [new(60, 0.9), new(60, 0.85), new(60, 0.8)];

        var errore = Assert.Throws<ArgumentException>(() => CalcoloProfili.CaricoVelocita(stessoCarico, 0.3, MetricaPrincipale.Mpv));
        Assert.Contains("almeno 3 carichi", errore.Message);
    }

    [Fact]
    public void CaricoVelocita_VelocitaCheNonScende_ErroreChiaro()
    {
        PuntoCaricoVelocita[] crescente = [new(20, 0.8), new(40, 0.9), new(60, 1.0)];

        var errore = Assert.Throws<ArgumentException>(() => CalcoloProfili.CaricoVelocita(crescente, 0.3, MetricaPrincipale.Mpv));
        Assert.Contains("non diminuisce", errore.Message);
    }

    [Fact]
    public void ForzaVelocita_RicostruisceF0V0Pmax()
    {
        // F = 2000 − 1000·v ; v = 1,8 − 0,01·carico ; massa corporea 80 kg
        PuntoForzaVelocita[] punti = [new(20, 400, 1.6), new(60, 800, 1.2), new(100, 1200, 0.8), new(100, 1100, 0.7)];

        var profilo = CalcoloProfili.ForzaVelocita(punti, massaCorporeaKg: 80);

        Assert.InRange(profilo.F0N, 1999, 2001);
        Assert.InRange(profilo.V0Ms, 1.999, 2.001);
        Assert.InRange(profilo.PmaxW, 999, 1001);
        Assert.InRange(profilo.Sfv, -1000.1, -999.9);
        Assert.InRange(profilo.R2, 0.9999, 1.0);
        Assert.InRange(profilo.CaricoOttimaleKg, 79.9, 80.1);
        Assert.InRange(profilo.F0NKg, 24.99, 25.01);
        Assert.InRange(profilo.PmaxWKg, 12.49, 12.51);
        Assert.Equal(3, profilo.Punti.Count);
    }

    [Fact]
    public void ForzaVelocita_MassaCorporeaNonValida_Errore()
    {
        PuntoForzaVelocita[] punti = [new(20, 400, 1.6), new(60, 800, 1.2), new(100, 1200, 0.8)];

        Assert.Throws<ArgumentOutOfRangeException>(() => CalcoloProfili.ForzaVelocita(punti, 0));
    }

    [Fact]
    public void ForzaVelocita_ForzaCheCresceConLaVelocita_ErroreChiaro()
    {
        PuntoForzaVelocita[] punti = [new(20, 1200, 1.6), new(60, 800, 1.2), new(100, 400, 0.8)];

        Assert.Throws<ArgumentException>(() => CalcoloProfili.ForzaVelocita(punti, 80));
    }

    [Fact]
    public void Regressione_XTuttiUguali_Errore()
    {
        Assert.Throws<ArgumentException>(() => Regressione.Lineare([1, 1, 1], [1, 2, 3]));
    }
}
```

- [ ] **Passo 2: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~CalcoloProfiliTest"`
Atteso: la compilazione fallisce, perché `CalcoloProfili` e `Regressione` non esistono ancora.

- [ ] **Passo 3: scrivere l'implementazione**

`src/ErgoSpeed.Analysis/Profili/Regressione.cs`:

```csharp
namespace ErgoSpeed.Analysis.Profili;

public readonly record struct RisultatoRegressione(double Intercetta, double Pendenza, double R2);

public static class Regressione
{
    /// <summary>Minimi quadrati y = intercetta + pendenza·x.</summary>
    public static RisultatoRegressione Lineare(IReadOnlyList<double> x, IReadOnlyList<double> y)
    {
        if (x.Count != y.Count || x.Count < 2)
            throw new ArgumentException("Servono almeno 2 punti con x e y della stessa lunghezza.");
        double mx = x.Average(), my = y.Average(), sxx = 0, sxy = 0;
        for (int i = 0; i < x.Count; i++)
        {
            sxx += (x[i] - mx) * (x[i] - mx);
            sxy += (x[i] - mx) * (y[i] - my);
        }
        if (sxx == 0) throw new ArgumentException("I valori di x sono tutti uguali: retta non calcolabile.");

        double pendenza = sxy / sxx, intercetta = my - pendenza * mx, ssRes = 0, ssTot = 0;
        for (int i = 0; i < x.Count; i++)
        {
            double previsto = intercetta + pendenza * x[i];
            ssRes += (y[i] - previsto) * (y[i] - previsto);
            ssTot += (y[i] - my) * (y[i] - my);
        }
        return new RisultatoRegressione(intercetta, pendenza, ssTot == 0 ? 1 : 1 - ssRes / ssTot);
    }
}
```

`src/ErgoSpeed.Analysis/Profili/CalcoloProfili.cs`:

```csharp
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Analysis.Profili;

public sealed record PuntoCaricoVelocita(double CaricoKg, double VelocitaMs);

public sealed record ZonaPercentuale(int Percentuale, double CaricoKg, double VelocitaMs);

public sealed record ProfiloCaricoVelocita(MetricaPrincipale Metrica, double A, double B, double R2, double MvtMs,
    double UnoRmKg, double CaricoMinKg, double CaricoMaxKg, IReadOnlyList<PuntoCaricoVelocita> Punti)
{
    public double VelocitaPrevista(double caricoKg) => A + B * caricoKg;

    public bool Contiene(double caricoKg) => caricoKg >= CaricoMinKg && caricoKg <= CaricoMaxKg;

    /// <summary>Dal 40% al 100% dell'1RM a passi del 5%.</summary>
    public IReadOnlyList<ZonaPercentuale> TabellaZone() =>
        Enumerable.Range(0, 13)
            .Select(k => 40 + 5 * k)
            .Select(pct => new ZonaPercentuale(pct, UnoRmKg * pct / 100, VelocitaPrevista(UnoRmKg * pct / 100)))
            .ToList();
}

public sealed record PuntoForzaVelocita(double CaricoKg, double ForzaN, double VelocitaMs);

public sealed record ProfiloForzaVelocita(double F0N, double V0Ms, double PmaxW, double Sfv, double R2,
    double MassaCorporeaKg, double CaricoOttimaleKg, IReadOnlyList<PuntoForzaVelocita> Punti)
{
    public double F0NKg => F0N / MassaCorporeaKg;
    public double PmaxWKg => PmaxW / MassaCorporeaKg;
}

public static class CalcoloProfili
{
    public const int CarichiMinimi = 3;

    public static ProfiloCaricoVelocita CaricoVelocita(IEnumerable<PuntoCaricoVelocita> punti, double mvtMs, MetricaPrincipale metrica)
    {
        var migliori = punti
            .GroupBy(p => Math.Round(p.CaricoKg, 2))
            .Select(g => g.MaxBy(p => p.VelocitaMs)!)
            .OrderBy(p => p.CaricoKg)
            .ToList();
        if (migliori.Count < CarichiMinimi)
            throw new ArgumentException($"Servono almeno {CarichiMinimi} carichi diversi per il profilo.");

        var r = Regressione.Lineare(migliori.Select(p => p.CaricoKg).ToList(), migliori.Select(p => p.VelocitaMs).ToList());
        if (r.Pendenza >= 0)
            throw new ArgumentException("La velocità non diminuisce con il carico: profilo non valido.");

        return new ProfiloCaricoVelocita(metrica, r.Intercetta, r.Pendenza, r.R2, mvtMs,
            (mvtMs - r.Intercetta) / r.Pendenza, migliori[0].CaricoKg, migliori[^1].CaricoKg, migliori);
    }

    public static ProfiloForzaVelocita ForzaVelocita(IEnumerable<PuntoForzaVelocita> punti, double massaCorporeaKg)
    {
        if (massaCorporeaKg <= 0)
            throw new ArgumentOutOfRangeException(nameof(massaCorporeaKg), "La massa corporea deve essere positiva.");

        var migliori = punti
            .GroupBy(p => Math.Round(p.CaricoKg, 2))
            .Select(g => g.MaxBy(p => p.VelocitaMs)!)
            .OrderBy(p => p.CaricoKg)
            .ToList();
        if (migliori.Count < CarichiMinimi)
            throw new ArgumentException($"Servono almeno {CarichiMinimi} carichi diversi per il profilo.");

        var velocita = migliori.Select(p => p.VelocitaMs).ToList();
        var fv = Regressione.Lineare(velocita, migliori.Select(p => p.ForzaN).ToList());
        if (fv.Pendenza >= 0 || fv.Intercetta <= 0)
            throw new ArgumentException("La forza non diminuisce con la velocità: profilo forza-velocità non valido.");

        double f0 = fv.Intercetta, v0 = -f0 / fv.Pendenza;
        var cv = Regressione.Lineare(migliori.Select(p => p.CaricoKg).ToList(), velocita);
        double caricoOttimale = cv.Pendenza < 0 ? (v0 / 2 - cv.Intercetta) / cv.Pendenza : double.NaN;

        return new ProfiloForzaVelocita(f0, v0, f0 * v0 / 4, fv.Pendenza, fv.R2, massaCorporeaKg, caricoOttimale, migliori);
    }
}
```

- [ ] **Passo 4: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~CalcoloProfiliTest"`
Atteso: 8 test superati.

- [ ] **Passo 5: commit**

```powershell
git add -A
git commit -m "Profili carico-velocita (1RM, zone) e forza-velocita (F0, V0, Pmax)" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 7: Perdita di velocità e colori

**File:**
- Creare: `src/ErgoSpeed.Analysis/Profili/PerditaVelocita.cs`
- Test: `tests/ErgoSpeed.Tests/PerditaVelocitaTest.cs`

**Interfacce:**
- Usa: `ProfiloCaricoVelocita`, `PuntoCaricoVelocita`, `CalcoloProfili` (Task 6); `MetricaPrincipale` (Task 5).
- Produce (namespace `ErgoSpeed.Analysis.Profili`):
  - `enum TipoRiferimento { Profilo, Serie }`;
  - `enum ColoreZona { Verde, Giallo, Rosso }`;
  - `sealed record ImpostazioniPerdita(double Soglia = 0.10, double MargineGiallo = 0.03, double R2Minimo = 0.9)`;
  - `sealed record EsitoPerdita(double RiferimentoMs, TipoRiferimento Tipo, double Perdita, ColoreZona Colore)`;
  - `PerditaVelocita.ProfiloUtilizzabile(ProfiloCaricoVelocita?, double caricoKg, MetricaPrincipale, double r2Minimo) : bool`;
  - `PerditaVelocita.Valuta(IReadOnlyList<double> valoriSerie, ProfiloCaricoVelocita? profilo, double caricoKg, MetricaPrincipale metrica, ImpostazioniPerdita impostazioni, (double MinMs, double MaxMs)? zonaObiettivo = null) : EsitoPerdita`. `valoriSerie` contiene i valori della metrica principale delle ripetizioni fatte finora, con l'ultima per ultima.

- [ ] **Passo 1: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/PerditaVelocitaTest.cs`:

```csharp
using ErgoSpeed.Analysis.Profili;
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Tests;

public class PerditaVelocitaTest
{
    private static readonly ImpostazioniPerdita Predefinite = new();

    // v = 1,65 − 0,01·carico tra 40 e 100 kg: a 80 kg prevede 0,85 m/s
    private static ProfiloCaricoVelocita Profilo(MetricaPrincipale metrica = MetricaPrincipale.Mpv) =>
        CalcoloProfili.CaricoVelocita([new(40, 1.25), new(70, 0.95), new(100, 0.65)], 0.30, metrica);

    [Fact]
    public void ConProfiloValido_RiferimentoDalProfilo()
    {
        var esito = PerditaVelocita.Valuta([0.74], Profilo(), 80, MetricaPrincipale.Mpv, Predefinite);

        Assert.Equal(TipoRiferimento.Profilo, esito.Tipo);
        Assert.InRange(esito.RiferimentoMs, 0.8499, 0.8501);
        Assert.InRange(esito.Perdita, 0.129, 0.130);
        Assert.Equal(ColoreZona.Rosso, esito.Colore);
    }

    [Fact]
    public void SenzaProfilo_RiferimentoMiglioreDellaSerie()
    {
        var esito = PerditaVelocita.Valuta([0.80, 0.78, 0.70], null, 80, MetricaPrincipale.Mpv, Predefinite);

        Assert.Equal(TipoRiferimento.Serie, esito.Tipo);
        Assert.Equal(0.80, esito.RiferimentoMs);
        Assert.InRange(esito.Perdita, 0.1249, 0.1251);
        Assert.Equal(ColoreZona.Rosso, esito.Colore);
    }

    [Theory]
    [InlineData(0.75, ColoreZona.Verde)]   // perdita 6,25%
    [InlineData(0.73, ColoreZona.Giallo)]  // perdita 8,75%: entro 3 punti dalla soglia del 10%
    [InlineData(0.70, ColoreZona.Rosso)]   // perdita 12,5%
    public void Colori_SecondoLaSoglia(double ultima, ColoreZona atteso)
    {
        var esito = PerditaVelocita.Valuta([0.80, ultima], null, 80, MetricaPrincipale.Mpv, Predefinite);

        Assert.Equal(atteso, esito.Colore);
    }

    [Fact]
    public void FuoriDallaZonaObiettivo_Giallo()
    {
        var esito = PerditaVelocita.Valuta([0.80, 0.79], null, 80, MetricaPrincipale.Mpv, Predefinite, zonaObiettivo: (0.50, 0.70));

        Assert.Equal(ColoreZona.Giallo, esito.Colore);
    }

    [Fact]
    public void ProfiloInaffidabile_SiUsaLaSerie()
    {
        var inaffidabile = Profilo() with { R2 = 0.85 };

        var esito = PerditaVelocita.Valuta([0.80, 0.78], inaffidabile, 80, MetricaPrincipale.Mpv, Predefinite);

        Assert.Equal(TipoRiferimento.Serie, esito.Tipo);
    }

    [Fact]
    public void CaricoFuoriIntervallo_SiUsaLaSerie()
    {
        var esito = PerditaVelocita.Valuta([0.50], Profilo(), 120, MetricaPrincipale.Mpv, Predefinite);

        Assert.Equal(TipoRiferimento.Serie, esito.Tipo);
    }

    [Fact]
    public void MetricaDiversa_SiUsaLaSerie()
    {
        var esito = PerditaVelocita.Valuta([0.80], Profilo(MetricaPrincipale.VelocitaMedia), 80, MetricaPrincipale.Mpv, Predefinite);

        Assert.Equal(TipoRiferimento.Serie, esito.Tipo);
    }

    [Fact]
    public void PiuVeloceDelProfilo_PerditaNegativaVerde()
    {
        var esito = PerditaVelocita.Valuta([0.90], Profilo(), 80, MetricaPrincipale.Mpv, Predefinite);

        Assert.True(esito.Perdita < 0);
        Assert.Equal(ColoreZona.Verde, esito.Colore);
    }

    [Fact]
    public void SerieVuota_Errore()
    {
        Assert.Throws<ArgumentException>(() => PerditaVelocita.Valuta([], null, 80, MetricaPrincipale.Mpv, Predefinite));
    }
}
```

- [ ] **Passo 2: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~PerditaVelocitaTest"`
Atteso: la compilazione fallisce, perché `PerditaVelocita` non esiste ancora.

- [ ] **Passo 3: scrivere l'implementazione**

`src/ErgoSpeed.Analysis/Profili/PerditaVelocita.cs`:

```csharp
using ErgoSpeed.Analysis.Ripetizioni;

namespace ErgoSpeed.Analysis.Profili;

public enum TipoRiferimento { Profilo, Serie }

public enum ColoreZona { Verde, Giallo, Rosso }

/// <summary>Soglia e margine come frazioni (0,10 = 10%).</summary>
public sealed record ImpostazioniPerdita(double Soglia = 0.10, double MargineGiallo = 0.03, double R2Minimo = 0.9);

public sealed record EsitoPerdita(double RiferimentoMs, TipoRiferimento Tipo, double Perdita, ColoreZona Colore);

public static class PerditaVelocita
{
    public static bool ProfiloUtilizzabile(ProfiloCaricoVelocita? profilo, double caricoKg, MetricaPrincipale metrica, double r2Minimo) =>
        profilo is not null && profilo.Metrica == metrica && profilo.R2 >= r2Minimo && profilo.Contiene(caricoKg);

    public static EsitoPerdita Valuta(IReadOnlyList<double> valoriSerie, ProfiloCaricoVelocita? profilo, double caricoKg,
        MetricaPrincipale metrica, ImpostazioniPerdita impostazioni, (double MinMs, double MaxMs)? zonaObiettivo = null)
    {
        if (valoriSerie.Count == 0) throw new ArgumentException("Nessuna ripetizione da valutare.", nameof(valoriSerie));

        double attuale = valoriSerie[^1];
        double riferimento;
        TipoRiferimento tipo;
        if (ProfiloUtilizzabile(profilo, caricoKg, metrica, impostazioni.R2Minimo))
        {
            riferimento = profilo!.VelocitaPrevista(caricoKg);
            tipo = TipoRiferimento.Profilo;
        }
        else
        {
            riferimento = valoriSerie.Max();
            tipo = TipoRiferimento.Serie;
        }

        double perdita = riferimento > 0 ? (riferimento - attuale) / riferimento : 0;
        bool fuoriZona = zonaObiettivo is { } z && (attuale < z.MinMs || attuale > z.MaxMs);
        var colore = perdita >= impostazioni.Soglia ? ColoreZona.Rosso
            : perdita >= impostazioni.Soglia - impostazioni.MargineGiallo || fuoriZona ? ColoreZona.Giallo
            : ColoreZona.Verde;

        return new EsitoPerdita(riferimento, tipo, perdita, colore);
    }
}
```

- [ ] **Passo 4: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~PerditaVelocitaTest"`
Atteso: 11 test superati (la `Theory` conta come 3).

- [ ] **Passo 5: commit**

```powershell
git add -A
git commit -m "Perdita di velocita rispetto al profilo o alla serie, con colori" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 8: Interfaccia `ISensore` e sensore simulato

**File:**
- Creare: `src/ErgoSpeed.Device/ISensore.cs`
- Creare: `src/ErgoSpeed.Device/SensoreSimulato.cs`
- Test: `tests/ErgoSpeed.Tests/SensoreSimulatoTest.cs`

**Interfacce:**
- Usa: `Campione`, `FormatoErgoSpeed.LeggiFileGrezzo` (Task 1).
- Produce (namespace `ErgoSpeed.Device`):
  - `enum StatoSensore { NonCollegato, Collegato, Acquisizione, Errore }`;
  - `interface ISensore : IAsyncDisposable`, con `Stato`, gli eventi `StatoCambiato` (`EventHandler<StatoSensore>`) e `CampioniRicevuti` (`EventHandler<IReadOnlyList<Campione>>`, tempi relativi all'avvio) e i metodi `Task AvviaAsync(CancellationToken = default)` e `Task FermaAsync()`;
  - `SensoreSimulato(IReadOnlyList<Campione> campioni, double fattoreVelocita = 1.0) : ISensore`, con `Task Completato` e il metodo statico `DaFile(string percorso, double fattoreVelocita = 1.0)`.

- [ ] **Passo 1: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/SensoreSimulatoTest.cs`:

```csharp
using ErgoSpeed.Analysis;
using ErgoSpeed.Device;
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public class SensoreSimulatoTest
{
    private static readonly string File = Percorsi.Dati("registrazione_2024-11-02.csv");

    [Fact]
    public async Task Accelerato_InviaTuttiICampioniInOrdineConTempiRelativi()
    {
        await using var sensore = SensoreSimulato.DaFile(File, fattoreVelocita: 1000);
        var ricevuti = new List<Campione>();
        var stati = new List<StatoSensore>();
        sensore.CampioniRicevuti += (_, lotto) => { lock (ricevuti) ricevuti.AddRange(lotto); };
        sensore.StatoCambiato += (_, s) => { lock (stati) stati.Add(s); };

        await sensore.AvviaAsync();
        await sensore.Completato.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(7526, ricevuti.Count);
        Assert.Equal(0, ricevuti[0].TempoS, 9);
        Assert.Equal(699, ricevuti[0].PosizioneMm);
        Assert.True(ricevuti.Zip(ricevuti.Skip(1)).All(c => c.Second.TempoS > c.First.TempoS));
        Assert.Equal(new[] { StatoSensore.Acquisizione, StatoSensore.Collegato }, stati);
        Assert.Equal(StatoSensore.Collegato, sensore.Stato);
    }

    [Fact]
    public async Task Ferma_InterrompeLaRiproduzione()
    {
        await using var sensore = SensoreSimulato.DaFile(File, fattoreVelocita: 1);
        int quanti = 0;
        sensore.CampioniRicevuti += (_, lotto) => Interlocked.Add(ref quanti, lotto.Count);

        await sensore.AvviaAsync();
        await Task.Delay(200);
        await sensore.FermaAsync();
        int dopoFerma = quanti;
        await Task.Delay(100);

        Assert.InRange(dopoFerma, 1, 7525);
        Assert.Equal(dopoFerma, quanti);
        Assert.Equal(StatoSensore.Collegato, sensore.Stato);
    }

    [Fact]
    public void FattoreVelocitaNonPositivo_Errore()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SensoreSimulato([new Campione(0, 1)], 0));
    }
}
```

- [ ] **Passo 2: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~SensoreSimulatoTest"`
Atteso: la compilazione fallisce, perché `SensoreSimulato` e `StatoSensore` non esistono ancora.

- [ ] **Passo 3: scrivere l'implementazione**

`src/ErgoSpeed.Device/ISensore.cs`:

```csharp
using ErgoSpeed.Analysis;

namespace ErgoSpeed.Device;

public enum StatoSensore { NonCollegato, Collegato, Acquisizione, Errore }

/// <summary>Sorgente di campioni: sensore USB vero o simulato.</summary>
public interface ISensore : IAsyncDisposable
{
    StatoSensore Stato { get; }

    event EventHandler<StatoSensore>? StatoCambiato;

    /// <summary>Lotti di campioni in ordine di tempo; tempi in secondi dall'avvio dell'acquisizione.</summary>
    event EventHandler<IReadOnlyList<Campione>>? CampioniRicevuti;

    Task AvviaAsync(CancellationToken ct = default);

    Task FermaAsync();
}
```

`src/ErgoSpeed.Device/SensoreSimulato.cs`:

```csharp
using System.Diagnostics;
using ErgoSpeed.Analysis;
using ErgoSpeed.Analysis.Formati;

namespace ErgoSpeed.Device;

/// <summary>Rilegge una registrazione rispettando i tempi (moltiplicati per fattoreVelocita), a lotti ogni 10 ms.</summary>
public sealed class SensoreSimulato : ISensore
{
    private readonly IReadOnlyList<Campione> _campioni;
    private readonly double _fattore;
    private CancellationTokenSource? _cts;
    private Task? _lavoro;

    public SensoreSimulato(IReadOnlyList<Campione> campioni, double fattoreVelocita = 1.0)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fattoreVelocita);
        _campioni = campioni;
        _fattore = fattoreVelocita;
    }

    public static SensoreSimulato DaFile(string percorso, double fattoreVelocita = 1.0) =>
        new(FormatoErgoSpeed.LeggiFileGrezzo(percorso), fattoreVelocita);

    public StatoSensore Stato { get; private set; } = StatoSensore.Collegato;

    public event EventHandler<StatoSensore>? StatoCambiato;
    public event EventHandler<IReadOnlyList<Campione>>? CampioniRicevuti;

    /// <summary>Completata quando la riproduzione finisce o viene fermata.</summary>
    public Task Completato => _lavoro ?? Task.CompletedTask;

    public Task AvviaAsync(CancellationToken ct = default)
    {
        if (_lavoro is { IsCompleted: false }) return Task.CompletedTask;
        _cts?.Dispose();
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        CambiaStato(StatoSensore.Acquisizione);
        var token = _cts.Token;
        _lavoro = Task.Run(() => RiproduciAsync(token));
        return Task.CompletedTask;
    }

    public async Task FermaAsync()
    {
        _cts?.Cancel();
        if (_lavoro is not null) await _lavoro;
    }

    public async ValueTask DisposeAsync()
    {
        await FermaAsync();
        _cts?.Dispose();
    }

    private async Task RiproduciAsync(CancellationToken ct)
    {
        try
        {
            var orologio = Stopwatch.StartNew();
            double t0 = _campioni.Count > 0 ? _campioni[0].TempoS : 0;
            int i = 0;
            while (i < _campioni.Count && !ct.IsCancellationRequested)
            {
                double adesso = orologio.Elapsed.TotalSeconds * _fattore;
                var lotto = new List<Campione>();
                while (i < _campioni.Count && _campioni[i].TempoS - t0 <= adesso)
                {
                    lotto.Add(_campioni[i] with { TempoS = _campioni[i].TempoS - t0 });
                    i++;
                }
                if (lotto.Count > 0 && !ct.IsCancellationRequested) CampioniRicevuti?.Invoke(this, lotto);
                if (i < _campioni.Count) await Task.Delay(10, ct);
            }
        }
        catch (OperationCanceledException)
        {
            // fermato dall'utente
        }
        finally
        {
            CambiaStato(StatoSensore.Collegato);
        }
    }

    private void CambiaStato(StatoSensore nuovo)
    {
        Stato = nuovo;
        StatoCambiato?.Invoke(this, nuovo);
    }
}
```

- [ ] **Passo 4: eseguire i test e verificare che passino**

Comando: `dotnet test --filter "FullyQualifiedName~SensoreSimulatoTest"`
Atteso: 3 test superati.

- [ ] **Passo 5: commit**

```powershell
git add -A
git commit -m "Interfaccia ISensore e sensore simulato che rilegge le registrazioni" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 9: ProtocolProbe e sessione con il sensore vero

**File:**
- Creare: `src/ErgoSpeed.Device/Diagnostica/Esadecimale.cs`
- Modificare: `src/ErgoSpeed.ProtocolProbe/Program.cs` (sostituire tutto il contenuto)
- Creare: `docs/protocollo/note-protocollo.md` (dopo la sessione con il sensore)
- Test: `tests/ErgoSpeed.Tests/EsadecimaleTest.cs`

**Interfacce:**
- Usa: HidSharp (aggiunto a `ErgoSpeed.Device` nel Task 1). Il progetto ProtocolProbe lo riceve attraverso il riferimento a `ErgoSpeed.Device`.
- Produce (namespace `ErgoSpeed.Device.Diagnostica`):
  - `Esadecimale.Formatta(ReadOnlySpan<byte>) : string`, nel formato `"0A FF 00"`;
  - `Esadecimale.Analizza(string) : byte[]`, che accetta spazi, `-` e `:` come separatori.
- Produce anche il comando `ErgoSpeed.ProtocolProbe elenca | ascolta [secondi] [--invia HEX]`, che scrive i log in `probe-log\probe_AAAAMMGG_hhmmss.log`.

- [ ] **Passo 1: scrivere i test che devono fallire**

`tests/ErgoSpeed.Tests/EsadecimaleTest.cs`:

```csharp
using ErgoSpeed.Device.Diagnostica;

namespace ErgoSpeed.Tests;

public class EsadecimaleTest
{
    [Fact]
    public void Formatta_ByteSeparatiDaSpazi()
    {
        Assert.Equal("00 0A FF", Esadecimale.Formatta([0x00, 0x0A, 0xFF]));
        Assert.Equal("", Esadecimale.Formatta([]));
    }

    [Theory]
    [InlineData("00 0a ff")]
    [InlineData("00-0A-FF")]
    [InlineData("00:0A:FF")]
    [InlineData("000AFF")]
    public void Analizza_AccettaSeparatoriComuni(string testo)
    {
        Assert.Equal(new byte[] { 0x00, 0x0A, 0xFF }, Esadecimale.Analizza(testo));
    }

    [Theory]
    [InlineData("0A F")]
    [InlineData("ZZ")]
    public void Analizza_TestoNonValido_Errore(string testo)
    {
        Assert.Throws<FormatException>(() => Esadecimale.Analizza(testo));
    }
}
```

- [ ] **Passo 2: eseguire i test e verificare che falliscano**

Comando: `dotnet test --filter "FullyQualifiedName~EsadecimaleTest"`
Atteso: la compilazione fallisce, perché `Esadecimale` non esiste ancora.

- [ ] **Passo 3: scrivere l'implementazione e il probe**

`src/ErgoSpeed.Device/Diagnostica/Esadecimale.cs`:

```csharp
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
```

`src/ErgoSpeed.ProtocolProbe/Program.cs`:

```csharp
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
```

Aggiungere `probe-log/` al file `.gitignore`. I log grezzi restano locali; i risultati vanno riassunti in `docs/protocollo/note-protocollo.md`.

- [ ] **Passo 4: eseguire test e compilazione**

Comandi: `dotnet test --filter "FullyQualifiedName~EsadecimaleTest"`, poi `dotnet build`.
Atteso: 7 test superati; compilazione con 0 avvisi.

- [ ] **Passo 5: commit**

```powershell
git add -A
git commit -m "ProtocolProbe: elenco e ascolto dei report HID del sensore" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

- [ ] **Passo 6: sessione con il sensore vero (con l'utente presente)**

Serve che l'utente colleghi il sensore e muova il filo. Lanciare il probe con `dotnet run --project src/ErgoSpeed.ProtocolProbe -- <comando>`.

1. **Vecchio ErgoSpeed chiuso, comando `elenca`.** Annotare le lunghezze dei report in ingresso, in uscita e feature del dispositivo 0461:0020.
2. **Vecchio ErgoSpeed chiuso, comando `ascolta 15`,** mentre l'utente estrae e riavvolge lentamente il filo due volte. Annotare se arrivano report senza comandi, e con che frequenza.
3. **Se al punto 2 non arriva nulla:** l'utente apre il vecchio ErgoSpeed e preme AVVIA; poi si lancia `ascolta 15` mentre muove il filo. Windows consegna i report HID in ingresso a tutti i programmi che hanno aperto il dispositivo, quindi così si cattura il flusso dei dati anche senza conoscere il comando di avvio.
4. **Cattura del comando di avvio.** Se al punto 3 si vedono dati, proporre all'utente di installare USBPcap con Wireshark: è un driver, quindi serve il suo consenso esplicito. Poi catturare cosa invia il vecchio programma alla pressione di AVVIA e provare a reinviarlo con `ascolta 15 --invia "<byte>"` a vecchio programma chiuso.
5. **Scrivere `docs/protocollo/note-protocollo.md`** con:
   - lunghezze dei report;
   - esempi di report con il movimento corrispondente;
   - ipotesi di decodifica (quali byte sono posizione, contatore e tempo);
   - comando di avvio, se trovato;
   - cosa resta da chiarire.

   Queste note sono l'ingresso del piano 2.

**Punto di decisione** (specifica §5.2): se dopo i punti 1–4 non si riesce né a ricevere dati né a ricavare il comando di avvio, fermarsi e decidere con l'utente come procedere. Non partire con il piano 2 senza questi dati.

- [ ] **Passo 7: commit delle note**

```powershell
git add docs/protocollo/note-protocollo.md
git commit -m "Note sul protocollo USB del sensore dalla sessione con il probe" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

## Cosa copre questo piano rispetto alla specifica

| Specifica | Dove |
|---|---|
| §2 vincoli (originale intatto, .NET 10, nessun ActiveX/COM) | Vincoli globali, Task 1 |
| §5.1–5.2 protocollo: probe e sessione con il sensore | Task 9 (la decodifica è nel piano 2) |
| §5.3 sensore simulato | Task 8 (ricollegamento e log nel piano 2) |
| §6 elaborazione del segnale | Task 2 |
| §7 rilevamento delle ripetizioni (esclusione manuale nel piano 3) | Task 3, Task 5 |
| §8 misure, fase propulsiva, metrica principale | Task 4, Task 5 |
| §9 perdita di velocità | Task 7 |
| §10 profilo carico-velocità, 1RM, zone, colori | Task 6, Task 7 |
| §11 profilo forza-velocità | Task 6 |
| §14 importazione dei vecchi CSV grezzi (il riepilogo nel piano 4) | Task 1 |
| §15 test automatici di segnale, ripetizioni, profili, perdita | Task 2–7 |
| §12 dati, §13 interfaccia, §14 report, installer | piani 3 e 4 |
