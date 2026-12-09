# Collaudo del piano 9 — Installer

Data: 9 dicembre 2026. PC di sviluppo, Windows 11 Home, utente senza elevazione.

## Creazione

Comando (PowerShell, dalla cartella del progetto):

```powershell
.\strumenti\crea-installer.ps1
```

- Test: 339 superati, 0 falliti.
- Pubblicazione con .NET incluso (`win-x64`, `--self-contained`): presente `coreclr.dll` accanto a `ErgoSpeedNext.exe`.
- Inno Setup 6.7.3: compilazione riuscita in circa 87 s.
- Risultato: `artifacts\installer\ErgoSpeedNext-1.0.0-setup.exe`, 59 MB.

## Prove

| Passo | Come | Esito |
|---|---|---|
| Installazione | `/VERYSILENT /DIR=<cartella di prova>` | Uscita 0, "Administrative install mode: No", nessuna richiesta di amministratore. `ErgoSpeedNext.exe` e `coreclr.dll` installati. |
| "App installate" | Chiave `HKCU\…\Uninstall\{7E3B9C21-5D4A-4F6B-9A2E-1C8D0F3B6A55}_is1` | Nome "ErgoSpeed Next", versione 1.0.0, editore Spinitalia. |
| Collegamenti | Menu Start dell'utente, desktop | Menu Start presente. Desktop assente, come previsto: è una casella da spuntare, spenta di partenza. |
| Avvio | `ErgoSpeedNext.exe` dalla cartella installata | Finestra "ErgoSpeed Next" aperta sull'archivio dell'utente. |
| Aggiornamento con l'app aperta | Setup rilanciato con `/CLOSEAPPLICATIONS` mentre l'app era aperta | Il Restart Manager ha trovato ErgoSpeedNext e l'installer l'ha chiusa, poi ha completato. Uscita 0. |
| Disinstallazione | `unins000.exe /VERYSILENT` | Uscita 0. Cartella del programma, voce del registro e collegamento del menu Start rimossi. |
| Archivio dopo la disinstallazione | Elenco dei file in `%LOCALAPPDATA%\ErgoSpeedNext`, prima e dopo | Stessi 8 file. `ergospeed.db` presente. |

Icona: corretta nell'exe, nella barra del titolo e nell'installer. È leggibile da 16 a 256 pixel.

## Da provare a mano

- **PC senza .NET.** Questo PC ha già .NET 10, quindi la prova "su un Windows 11 pulito" (criterio della spec) va fatta sul PC dell'allenatore o in una macchina virtuale. La pubblicazione contiene il runtime, quindi non dovrebbe servire nulla.
- **SmartScreen.** Il setup non è firmato. Al primo avvio scaricato da internet Windows può mostrare "Windows ha protetto il PC": si sceglie "Ulteriori informazioni" e poi "Esegui comunque". Una chiavetta USB o una cartella condivisa di solito non danno questo avviso.
- **Sensore.** Collegare il sensore sul PC dell'allenatore e controllare che sia riconosciuto ("Sensore collegato (scheda tipo 3)").
