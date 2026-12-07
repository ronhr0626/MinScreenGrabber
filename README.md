# MinScreenGrabber

Skjermbilde (PNG) og skjermopptak (MP4) av et område du markerer.

## Installere (Start-menyen)
I VS Code-terminalen, i prosjektmappen:
```
powershell -ExecutionPolicy Bypass -File .\Install.ps1
```
Starte automatisk med Windows også:
```
powershell -ExecutionPolicy Bypass -File .\Install.ps1 -Autostart
```
Etter endringer i koden: kjør Install.ps1 på nytt.

Fjerne igjen (bildene og videoene dine blir liggende):
```
powershell -ExecutionPolicy Bypass -File .\Uninstall.ps1
```

## Teste under utvikling
`dotnet run` – stopp med Ctrl+C.

## Bruk
| Hva | Tast | Ellers |
|---|---|---|
| Skjermbilde | **PrtSc** (eller F9) | klikk kameraknappen |
| Start video | **Shift+PrtSc** (eller F10) | høyreklikk kameraknappen → Take video |
| Stopp video | **Esc** | **■ Stop** på opptakslinja |

- Under opptak vises en linje ved området: ● REC 00:12 og ■ Stop. Den kommer ikke med i videoen.
- Etter lagring dukker en boks opp nede til høyre: **Open** (åpne filen) eller **Show in folder**.
- På Yoga: F-tastene trenger Fn, eller slå på FnLock med Fn+Esc.

### PrtSc virker ikke?
Windows bruker PrtSc til Utklippsverktøyet. Trykk **"Let MinScreenGrabber use PrtSc..."** i vinduet,
og slå AV "Use the Print screen key to open screen capture". Programmet tar over PrtSc innen 30 sekunder.

## Lyd
- **Record computer sound**: det du hører (spill, YouTube osv.) – på som standard
- **Record microphone**: standard-mikrofonen i Windows – av som standard
- Begge kan være på samtidig; de mikses til ett lydspor i MP4-en

## Mapper
- Skjermbilder: `D:\Skjermbilder` (eller Bilder\Skjermbilder)
- Video: `D:\Skjermopptak` (eller Videoer\Skjermopptak)

## FFmpeg (for video)
Programmet sjekker ved oppstart og tilbyr å installere fra gyan.dev (offisielle Windows-bygg, lenket fra ffmpeg.org).
Knappene **Check FFmpeg update** (maks hvert 20. min) og **Uninstall FFmpeg** finnes i vinduet.

## Hvis noe krasjer
Feil lagres i `%LOCALAPPDATA%\MinScreenGrabber\error.log`.
