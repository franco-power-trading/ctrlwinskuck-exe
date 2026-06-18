# CtrlWinSkuk

Una sola scorciatoia, una sola funzione:

- tieni premuto `Ctrl + Win`
- **click sinistro** → desktop precedente (`Win+Ctrl+Freccia sinistra`)
- **click destro** → desktop successivo (`Win+Ctrl+Freccia destra`)

L'app resta nel system tray e si chiude con click destro sull'icona -> `Esci`.

## File pronto

L'eseguibile compilato e portable e' qui:

- `dist/CtrlWinSkuk.exe`

## Caratteristiche

- Portable (nessuna installazione)
- Hook globale mouse: funziona in tutte le app
- Zero configurazioni
- Avvio automatico con Windows (registro utente `HKCU\...\Run`)
- Nessuna telemetria

## Build locale

Compilazione usata in questa cartella (senza SDK .NET):

```powershell
& "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" `
  /nologo `
  /target:winexe `
  /platform:anycpu `
  /out:"dist\CtrlWinSkuk.exe" `
  /reference:"System.Windows.Forms.dll" `
  /reference:"System.Drawing.dll" `
  "Program.cs"
```
