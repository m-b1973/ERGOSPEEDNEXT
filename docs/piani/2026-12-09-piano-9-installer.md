# Piano 9 — Installer — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Un unico file `ErgoSpeedNext-1.0.0-setup.exe` che installa ErgoSpeed Next per l'utente corrente, senza diritti di amministratore e senza installare .NET, con icona, collegamenti e disinstallazione che lascia intatto l'archivio.

**Architecture:** L'app viene pubblicata con il runtime .NET incluso (`dotnet publish -r win-x64 --self-contained`) in `artifacts\pubblicazione`; lo script Inno Setup `installer\ErgoSpeedNext.iss` ne fa un setup per utente in `artifacts\installer`. Lo script `strumenti\crea-installer.ps1` fa tutto in un comando: test, pubblicazione, Inno Setup. La versione (1.0.0) e l'editore (Spinitalia) stanno in `Directory.Build.props`, così valgono per tutti gli assembly e lo script li legge da lì. L'icona è disegnata da uno script Python (Pillow) e salvata nel repo.

**Tech Stack:** .NET 10 (publish self-contained win-x64), WPF, Inno Setup 6.7.3 (`%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe`, installato con winget), Python 3 + Pillow 13 (solo per disegnare l'icona), xUnit.

**Spec:** `docs/specifiche/2026-12-07-ergospeed-next-design.md` — §2 Piattaforma ("distribuita con il runtime incluso, quindi sul PC non va installato nulla oltre al programma"), criteri di accettazione ("il programma si installa e parte su Windows 11 senza passaggi manuali"), piano 9 ("pubblicazione con runtime incluso e Inno Setup, installazione per utente senza diritti di amministratore se possibile").

## Global Constraints

- Mai scrivere, spostare o cancellare nulla in `C:\Users\matte\Desktop\Spinitalia\ergospeed_2023`.
- Lavoro sul branch `piano-9`, nella worktree `C:\Users\matte\Desktop\Spinitalia\ErgoSpeedNext-piano9` (la cartella principale resta su `main`, dove lavora un'altra sessione).
- `TreatWarningsAsErrors` è attivo: la build deve dare 0 avvisi.
- File `.cs` di test: fine riga LF. File dell'App (`.cs`, `.xaml`, `.csproj`): CRLF.
- Scelte dell'utente: editore "Spinitalia", versione 1.0.0; icona semplice disegnata da noi nei colori dell'app (azzurro `#2D9CDB` su scuro `#15171A`); alla disinstallazione l'archivio in `%LOCALAPPDATA%\ErgoSpeedNext` resta sempre.
- Installazione per utente: `PrivilegesRequired=lowest`, nessuna richiesta di amministratore.
- Windows 10 e 11 a 64 bit: `MinVersion=10.0`, `ArchitecturesAllowed=x64compatible`.
- I file generati (pubblicazione e setup) vanno in `artifacts\`, già ignorata da git.
- Commit con `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

- Disinstallazione: atleti, sessioni, profili, backup e log in `%LOCALAPPDATA%\ErgoSpeedNext` restano dopo la disinstallazione (test sul testo dello script in Task 3, prova reale in Task 4).
- Aggiornamento con l'app aperta: l'installer chiede di chiuderla (`CloseApplications`) invece di fallire su file in uso (verifica in Task 4).
- PC senza .NET: l'app pubblicata non deve dipendere da un runtime installato (`--self-contained`, e `ErgoSpeedNext.exe` accanto a `coreclr.dll` nella pubblicazione; verifica in Task 4).
- Versione mostrata in "App installate" uguale a quella dell'exe (lo script passa la versione letta da `Directory.Build.props`; test in Task 1 e verifica del registro in Task 4).
- Installer creato senza Inno Setup sul PC: lo script si ferma con un messaggio che dice come installarlo, non con un errore oscuro (Task 3).

---

### Task 1: Versione 1.0.0 ed editore Spinitalia

**Files:**
- Modify: `Directory.Build.props`
- Test: `tests/ErgoSpeed.Tests/VersioneTest.cs`

**Interfaces:**
- Produces: `<Version>1.0.0</Version>` in `Directory.Build.props`, letto dallo script del Task 3 con `[xml]`.

- [ ] **Step 1: Test (che fallisce)**

```csharp
using System.Reflection;
using ErgoSpeed.Data;

namespace ErgoSpeed.Tests;

public sealed class VersioneTest
{
    private static readonly Assembly Programma = typeof(Archivio).Assembly;

    [Fact]
    public void Versione_1_0_0() => Assert.Equal(new Version(1, 0, 0, 0), Programma.GetName().Version);

    [Fact]
    public void Editore_Spinitalia() =>
        Assert.Equal("Spinitalia", Programma.GetCustomAttribute<AssemblyCompanyAttribute>()?.Company);

    [Fact]
    public void Prodotto_ErgoSpeedNext() =>
        Assert.Equal("ErgoSpeed Next", Programma.GetCustomAttribute<AssemblyProductAttribute>()?.Product);

    [Fact]
    public void VersioneInformativa_SenzaCodiceDelCommit() =>
        Assert.Equal("1.0.0", Programma.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
}
```

- [ ] **Step 2: Eseguire**

Run: `dotnet test --filter VersioneTest`
Expected: FAIL (versione 1.0.0.0 già predefinita forse uguale, ma editore e prodotto diversi; almeno 3 test rossi)

- [ ] **Step 3: Implementare**

In `Directory.Build.props`, nel `PropertyGroup` esistente:

```xml
    <!-- Versione ed editore di tutto il programma: lo script dell'installer legge Version da qui -->
    <Version>1.0.0</Version>
    <Company>Spinitalia</Company>
    <Product>ErgoSpeed Next</Product>
    <Copyright>© 2026 Spinitalia</Copyright>
    <!-- senza questo la versione informativa diventa "1.0.0+<commit>" -->
    <IncludeSourceRevisionInInformationalVersion>false</IncludeSourceRevisionInInformationalVersion>
```

- [ ] **Step 4: Eseguire**

Run: `dotnet test --filter VersioneTest`
Expected: PASS (4 test)

- [ ] **Step 5: Commit**

```bash
git add Directory.Build.props tests/ErgoSpeed.Tests/VersioneTest.cs
git commit -m "Versione 1.0.0, editore Spinitalia"
```

### Task 2: Icona del programma

**Files:**
- Create: `strumenti/disegna-icona.py`, `src/ErgoSpeed.App/Risorse/ErgoSpeedNext.ico` (generato e salvato nel repo)
- Modify: `src/ErgoSpeed.App/ErgoSpeed.App.csproj` (CRLF), `src/ErgoSpeed.App/MainWindow.xaml`, `src/ErgoSpeed.App/Views/ConfrontoWindow.xaml`, `src/ErgoSpeed.App/Views/ImportaWindow.xaml` (CRLF)
- Test: `tests/ErgoSpeed.Tests/IconaTest.cs`, `tests/ErgoSpeed.Tests/Supporto/Repository.cs`

**Interfaces:**
- Produces: `src/ErgoSpeed.App/Risorse/ErgoSpeedNext.ico` (usato anche dall'installer, Task 3, come `SetupIconFile`); `Repository.Radice` (cartella che contiene `ErgoSpeed.slnx`) per i test che leggono file del repo.

- [ ] **Step 1: Test (che fallisce)**

`tests/ErgoSpeed.Tests/Supporto/Repository.cs`:

```csharp
namespace ErgoSpeed.Tests.Supporto;

/// <summary>Cartella principale del repository (quella con ErgoSpeed.slnx), per i test che leggono file del progetto.</summary>
public static class Repository
{
    public static string Radice { get; } = Trova();

    private static string Trova()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "ErgoSpeed.slnx"))) return d.FullName;
        throw new DirectoryNotFoundException("ErgoSpeed.slnx non trovato sopra " + AppContext.BaseDirectory);
    }
}
```

`tests/ErgoSpeed.Tests/IconaTest.cs`:

```csharp
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

public sealed class IconaTest
{
    private static readonly string Percorso = Path.Combine(Repository.Radice, "src", "ErgoSpeed.App", "Risorse", "ErgoSpeedNext.ico");

    /// <summary>Lati delle immagini nel file .ico (0 nell'intestazione vuol dire 256).</summary>
    private static List<int> Lati()
    {
        using var r = new BinaryReader(File.OpenRead(Percorso));
        Assert.Equal(0, r.ReadUInt16()); // riservato
        Assert.Equal(1, r.ReadUInt16()); // 1 = icona
        int quante = r.ReadUInt16();
        var lati = new List<int>();
        for (int i = 0; i < quante; i++)
        {
            int larghezza = r.ReadByte(), altezza = r.ReadByte();
            Assert.Equal(larghezza, altezza);
            lati.Add(larghezza == 0 ? 256 : larghezza);
            r.ReadBytes(14); // resto della voce
        }
        return lati;
    }

    [Fact]
    public void Icona_HaTutteLeDimensioniDiWindows() =>
        Assert.Equal([16, 24, 32, 48, 64, 128, 256], Lati().Order());
}
```

- [ ] **Step 2: Eseguire**

Run: `dotnet test --filter IconaTest`
Expected: FAIL con `FileNotFoundException` (o `DirectoryNotFoundException`) su `ErgoSpeedNext.ico`

- [ ] **Step 3: Disegnare l'icona**

`strumenti/disegna-icona.py` (LF):

```python
"""Disegna l'icona di ErgoSpeed Next: un tachimetro azzurro su fondo scuro, nei colori del tema dell'app.

Uso: python strumenti/disegna-icona.py  (scrive src/ErgoSpeed.App/Risorse/ErgoSpeedNext.ico)
"""
import math
from pathlib import Path

from PIL import Image, ImageDraw

SFONDO = (0x15, 0x17, 0x1A, 255)
ACCENTO = (0x2D, 0x9C, 0xDB, 255)
TESTO = (0xE8, 0xEA, 0xED, 255)
LATI = [16, 24, 32, 48, 64, 128, 256]
GRANDE = 1024  # si disegna in grande e si rimpicciolisce, così i bordi restano morbidi


def disegna() -> Image.Image:
    img = Image.new("RGBA", (GRANDE, GRANDE), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([0, 0, GRANDE - 1, GRANDE - 1], radius=GRANDE * 0.22, fill=SFONDO)
    cx, cy, r = GRANDE / 2, GRANDE * 0.58, GRANDE * 0.36
    spessore = int(GRANDE * 0.09)
    # arco del tachimetro, da sinistra in basso a destra in basso passando per l'alto
    d.arc([cx - r, cy - r, cx + r, cy + r], start=150, end=390, fill=ACCENTO, width=spessore)
    # lancetta verso l'alto a destra: velocità alta
    angolo = math.radians(-50)
    lunghezza = r * 0.85
    punta = (cx + lunghezza * math.cos(angolo), cy + lunghezza * math.sin(angolo))
    d.line([(cx, cy), punta], fill=TESTO, width=int(GRANDE * 0.065))
    perno = GRANDE * 0.07
    d.ellipse([cx - perno, cy - perno, cx + perno, cy + perno], fill=TESTO)
    return img


def main() -> None:
    uscita = Path(__file__).resolve().parent.parent / "src" / "ErgoSpeed.App" / "Risorse" / "ErgoSpeedNext.ico"
    uscita.parent.mkdir(parents=True, exist_ok=True)
    grande = disegna()
    immagini = [grande.resize((l, l), Image.LANCZOS) for l in LATI]
    immagini[-1].save(uscita, format="ICO", sizes=[(l, l) for l in LATI], append_images=immagini[:-1])
    print(uscita)


if __name__ == "__main__":
    main()
```

Run: `python strumenti/disegna-icona.py`
Expected: stampa il percorso dell'icona; aprire un PNG a 256 e uno a 32 (salvati di prova nello scratchpad) per vedere che il tachimetro si legge anche in piccolo.

- [ ] **Step 4: Eseguire il test**

Run: `dotnet test --filter IconaTest`
Expected: PASS

- [ ] **Step 5: Icona nell'exe e nelle finestre**

In `ErgoSpeed.App.csproj` (CRLF), nel `PropertyGroup`:

```xml
    <ApplicationIcon>Risorse\ErgoSpeedNext.ico</ApplicationIcon>
```

e un `ItemGroup`:

```xml
  <ItemGroup>
    <Resource Include="Risorse\ErgoSpeedNext.ico" />
  </ItemGroup>
```

In `MainWindow.xaml`, `ConfrontoWindow.xaml` e `ImportaWindow.xaml` aggiungere all'elemento `Window`:

```xml
        Icon="pack://application:,,,/Risorse/ErgoSpeedNext.ico"
```

- [ ] **Step 6: Build, test e verifica visiva**

Run: `dotnet build` poi `dotnet test`
Expected: 0 avvisi; suite verde.
Avviare l'app (build nello scratchpad se quella in `bin` è aperta) e guardare l'icona nella barra del titolo e nella barra delle applicazioni.

- [ ] **Step 7: Commit**

```bash
git add strumenti/disegna-icona.py src tests
git commit -m "Icona di ErgoSpeed Next nell'exe e nelle finestre"
```

### Task 3: Script di Inno Setup e creazione dell'installer

**Files:**
- Create: `installer/ErgoSpeedNext.iss` (UTF-8 con BOM, CRLF), `strumenti/crea-installer.ps1` (UTF-8 con BOM, CRLF)
- Test: `tests/ErgoSpeed.Tests/InstallerTest.cs`

**Interfaces:**
- Consumes: `Version` da `Directory.Build.props` (Task 1); `src/ErgoSpeed.App/Risorse/ErgoSpeedNext.ico` (Task 2); `Repository.Radice` (Task 2).
- Produces: `artifacts\installer\ErgoSpeedNext-1.0.0-setup.exe`; voce "App installate" con chiave `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\{7E3B9C21-5D4A-4F6B-9A2E-1C8D0F3B6A55}_is1`.

- [ ] **Step 1: Test (che fallisce)**

```csharp
using ErgoSpeed.Tests.Supporto;

namespace ErgoSpeed.Tests;

/// <summary>Le scelte dell'installer che non si possono provare senza installare: le fissa il testo dello script.</summary>
public sealed class InstallerTest
{
    private static readonly string Script = File.ReadAllText(Path.Combine(Repository.Radice, "installer", "ErgoSpeedNext.iss"));

    [Theory]
    [InlineData("PrivilegesRequired=lowest")]
    [InlineData("ArchitecturesAllowed=x64compatible")]
    [InlineData("ArchitecturesInstallIn64BitMode=x64compatible")]
    [InlineData("MinVersion=10.0")]
    [InlineData("AppPublisher=Spinitalia")]
    [InlineData("CloseApplications=yes")]
    [InlineData("AppId={{7E3B9C21-5D4A-4F6B-9A2E-1C8D0F3B6A55}")]
    public void Script_ContieneLaScelta(string riga) =>
        Assert.Contains(riga, Script.Split('\n').Select(l => l.Trim()));

    [Fact]
    public void Disinstallazione_NonToccaLArchivio()
    {
        Assert.DoesNotContain("localappdata", Script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("[UninstallDelete]", Script, StringComparison.OrdinalIgnoreCase);
    }
}
```

- [ ] **Step 2: Eseguire**

Run: `dotnet test --filter InstallerTest`
Expected: FAIL con `DirectoryNotFoundException`/`FileNotFoundException` su `ErgoSpeedNext.iss`

- [ ] **Step 3: Script di Inno Setup**

`installer/ErgoSpeedNext.iss`:

```
; Installer di ErgoSpeed Next (Inno Setup 6). Non lanciarlo a mano: usare strumenti\crea-installer.ps1,
; che pubblica l'app e passa la versione letta da Directory.Build.props.
; L'archivio (%LOCALAPPDATA%\ErgoSpeedNext) non viene mai toccato: resta anche dopo la disinstallazione.

#ifndef Versione
  #error Versione mancante: creare l'installer con strumenti\crea-installer.ps1
#endif
#define Pubblicazione "..\artifacts\pubblicazione"

[Setup]
AppId={{7E3B9C21-5D4A-4F6B-9A2E-1C8D0F3B6A55}
AppName=ErgoSpeed Next
AppVersion={#Versione}
AppVerName=ErgoSpeed Next {#Versione}
AppPublisher=Spinitalia
VersionInfoVersion={#Versione}
VersionInfoCompany=Spinitalia
VersionInfoProductName=ErgoSpeed Next
DefaultDirName={autopf}\ErgoSpeed Next
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
CloseApplications=yes
RestartApplications=no
SetupIconFile=..\src\ErgoSpeed.App\Risorse\ErgoSpeedNext.ico
UninstallDisplayIcon={app}\ErgoSpeedNext.exe
UninstallDisplayName=ErgoSpeed Next
OutputDir=..\artifacts\installer
OutputBaseFilename=ErgoSpeedNext-{#Versione}-setup
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "italiano"; MessagesFile: "compiler:Languages\Italian.isl"

[Tasks]
Name: "desktop"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#Pubblicazione}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\ErgoSpeed Next"; Filename: "{app}\ErgoSpeedNext.exe"
Name: "{autodesktop}\ErgoSpeed Next"; Filename: "{app}\ErgoSpeedNext.exe"; Tasks: desktop

[Run]
Filename: "{app}\ErgoSpeedNext.exe"; Description: "{cm:LaunchProgram,ErgoSpeed Next}"; Flags: nowait postinstall skipifsilent
```

Con `PrivilegesRequired=lowest`, `{autopf}` è `%LOCALAPPDATA%\Programs` e `{autoprograms}`/`{autodesktop}` sono quelli dell'utente: nessuna richiesta di amministratore.

- [ ] **Step 4: Eseguire il test**

Run: `dotnet test --filter InstallerTest`
Expected: PASS (8 test)

- [ ] **Step 5: Script che crea l'installer**

`strumenti/crea-installer.ps1`:

```powershell
<#
.SYNOPSIS
  Crea l'installer di ErgoSpeed Next: test, pubblicazione con .NET incluso, Inno Setup.
.DESCRIPTION
  Risultato in artifacts\installer\ErgoSpeedNext-<versione>-setup.exe. La versione è quella di Directory.Build.props.
  Serve Inno Setup 6 (winget install JRSoftware.InnoSetup).
.PARAMETER SenzaTest
  Salta i test (solo per prove ripetute dell'installer).
#>
param([switch]$SenzaTest)
$ErrorActionPreference = 'Stop'

$radice = Split-Path $PSScriptRoot -Parent
[xml]$props = Get-Content (Join-Path $radice 'Directory.Build.props')
$versione = @($props.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ })[0]
if (-not $versione) { throw "Version non trovata in Directory.Build.props" }

$iscc = @(
    (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
    (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Inno Setup 6 non trovato. Installarlo con: winget install JRSoftware.InnoSetup" }

if (-not $SenzaTest) {
    dotnet test (Join-Path $radice 'ErgoSpeed.slnx')
    if ($LASTEXITCODE -ne 0) { throw "Test non superati: installer non creato" }
}

$pubblicazione = Join-Path $radice 'artifacts\pubblicazione'
if (Test-Path $pubblicazione) { Remove-Item -Recurse -Force $pubblicazione }
dotnet publish (Join-Path $radice 'src\ErgoSpeed.App') -c Release -r win-x64 --self-contained -o $pubblicazione
if ($LASTEXITCODE -ne 0) { throw "Pubblicazione non riuscita" }
if (-not (Test-Path (Join-Path $pubblicazione 'coreclr.dll'))) { throw "La pubblicazione non contiene il runtime .NET" }

& $iscc "/DVersione=$versione" (Join-Path $radice 'installer\ErgoSpeedNext.iss')
if ($LASTEXITCODE -ne 0) { throw "Inno Setup non riuscito" }

$setup = Join-Path $radice "artifacts\installer\ErgoSpeedNext-$versione-setup.exe"
Write-Host "Installer creato: $setup ($([math]::Round((Get-Item $setup).Length / 1MB)) MB)"
```

- [ ] **Step 6: Creare l'installer**

Run (PowerShell): `.\strumenti\crea-installer.ps1`
Expected: test verdi, pubblicazione, compilazione Inno Setup senza errori, riga "Installer creato: …\artifacts\installer\ErgoSpeedNext-1.0.0-setup.exe (… MB)".
Provare anche lo script con Inno Setup "nascosto" non serve: il messaggio è nel codice; basta leggerlo.

- [ ] **Step 7: Commit**

```bash
git add installer strumenti/crea-installer.ps1 tests
git commit -m "Installer per utente con Inno Setup e script crea-installer"
```

### Task 4: Prova di installazione, avvio e disinstallazione

**Files:**
- Create: `docs/collaudi/2026-12-collaudo-piano-9.md`

**Interfaces:**
- Consumes: `artifacts\installer\ErgoSpeedNext-1.0.0-setup.exe` (Task 3).

- [ ] **Step 1: Impronta dell'archivio prima della prova**

Run (PowerShell): elenco dei file in `%LOCALAPPDATA%\ErgoSpeedNext` con dimensione e hash SHA-256, salvato nello scratchpad.

- [ ] **Step 2: Installazione silenziosa in una cartella di prova**

Run: `ErgoSpeedNext-1.0.0-setup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /DIR="<scratchpad>\installato" /LOG="<scratchpad>\installazione.log"`
Expected: codice di uscita 0, nessuna richiesta UAC; nel log "Installation process succeeded"; `installato\ErgoSpeedNext.exe` e `installato\coreclr.dll` presenti; collegamento "ErgoSpeed Next" nel menu Start dell'utente; chiave `HKCU\…\Uninstall\{7E3B9C21-…}_is1` con `DisplayVersion` 1.0.0 e `Publisher` Spinitalia.

- [ ] **Step 3: Avvio dall'installazione**

Avviare `installato\ErgoSpeedNext.exe`, attendere la finestra "ErgoSpeed Next", fare uno screenshot (icona nella barra del titolo), chiudere.
Expected: la finestra si apre e mostra l'archivio dell'utente (le stesse sessioni di prima).

- [ ] **Step 4: Aggiornamento con l'app aperta**

Con `installato\ErgoSpeedNext.exe` aperto, rilanciare il setup con `/SILENT` (non `/VERYSILENT`, per vedere la richiesta) e `/CLOSEAPPLICATIONS`.
Expected: l'installer chiude l'app e completa; codice di uscita 0.

- [ ] **Step 5: Disinstallazione**

Run: `installato\unins000.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART`
Expected: cartella `installato` vuota o assente, collegamento del menu Start e chiave del registro tolti; in `%LOCALAPPDATA%\ErgoSpeedNext` gli stessi file di prima (l'archivio può essere cambiato solo per l'avvio del passo 3, per esempio un backup del giorno: confrontare l'elenco, non solo gli hash).

- [ ] **Step 6: Collaudo scritto**

`docs/collaudi/2026-12-collaudo-piano-9.md` con: comando usato, dimensione del setup, esito di ogni passo, e cosa resta da provare a mano su un PC pulito (questo PC ha già .NET 10: la prova vera "senza .NET" va fatta sul PC dell'allenatore o in una macchina virtuale).

- [ ] **Step 7: Commit**

```bash
git add docs/collaudi/2026-12-collaudo-piano-9.md
git commit -m "Collaudo del piano 9: installazione, avvio, aggiornamento e disinstallazione"
```
