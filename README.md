<p align="center">
  <img src="docs/icon.png" width="96" alt="MinScreenGrabber icon">
</p>

<h1 align="center">MinScreenGrabber</h1>

<p align="center">
  Mark an area of the screen &rarr; save it as a <b>PNG screenshot</b> or an <b>MP4 video with sound</b>.<br>
  Small Windows tool built with C# / .NET 10 and WinForms.
</p>

---

## Features

- **Screenshot of a marked area** – the screen freezes, you drag a rectangle, it is saved as a lossless PNG (and copied to the clipboard)
- **Screen video of a marked area** – MP4 (H.264) with **computer sound** and/or **microphone**
- **Recording bar** – `● REC 00:12` timer and a **Stop** button, only visible while recording (hidden from the video)
- **Floating camera button** at the screen edge – click for screenshot, drag to move, right-click for menu
- **Taskbar buttons** – screenshot and record/stop right from the taskbar thumbnail
- **Saved popup** – *Open* the file or *Show in folder* right after saving
- **FFmpeg check** – offers to install FFmpeg if it is missing, checks for updates (max once per 20 min)
- Runs quietly in the background; start it again from the Start menu to show the window

## Hotkeys

| Action | Key | Alternative |
|---|---|---|
| Screenshot | **PrtSc** | **F9**, or click the camera button |
| Start video | **Shift + PrtSc** | **F10**, or right-click the camera button &rarr; *Take video* |
| Stop video | **Esc** | **■ Stop** on the recording bar, or ⏹ on the taskbar |
| Cancel selection | **Esc** or right-click | |

> On laptops where F-keys control volume/brightness (e.g. Lenovo Yoga), use **Fn + F9/F10** or turn on FnLock with **Fn + Esc**.

## How it works

### Overview

```mermaid
flowchart LR
    User((User))

    subgraph Input["Ways to start"]
        Keys["Hotkeys<br/>PrtSc / Shift+PrtSc"]
        Launcher["Floating camera button<br/>FloatingLauncher"]
        Taskbar["Taskbar buttons<br/>TaskbarButtons"]
    end

    User --> Keys & Launcher & Taskbar
    Keys & Launcher & Taskbar --> Main["MainForm"]

    Main --> Selector["RegionSelector<br/>drag an area"]

    Selector -->|screenshot| Capture["ScreenCapture"]
    Capture -->|PNG| Pictures[("Skjermbilder folder")]

    Selector -->|video| Recorder["Recorder"]
    Recorder --> FFmpeg[["ffmpeg.exe"]]
    Recorder --> Audio["AudioTrack<br/>computer sound / mic"]
    FFmpeg -->|MP4| Videos[("Skjermopptak folder")]

    Pictures & Videos --> Toast["SavedToast<br/>Open / Show in folder"]
```

### Recording a video, step by step

```mermaid
sequenceDiagram
    actor U as User
    participant M as MainForm
    participant S as RegionSelector
    participant F as FFmpeg
    participant A as AudioTrack

    U->>M: Shift + PrtSc
    M->>S: Freeze screen
    U->>S: Drag an area
    S-->>M: Selected rectangle
    M->>F: Start capture (gdigrab) to temp .mkv
    F-->>M: Capture is running
    M->>A: Start computer sound / mic to .wav
    M->>U: Show red frame + recording bar (REC 00:00)
    U->>M: Esc or Stop
    M->>F: Send "q" (stop cleanly)
    M->>A: Stop sound
    M->>F: Combine video + sound into .mp4
    M->>U: Saved popup (Open / Show in folder)
```

**Why record to `.mkv` first?** If something crashes during recording, an MKV file is still readable.
When you stop, the video is copied into an MP4 without re-encoding, so no quality is lost.

**Why is silence added to the sound?** Windows only sends computer sound while something is playing.
The gaps are filled with silence so the sound stays in sync with the video.

## Requirements

- Windows 10 (version 2004 or newer) or Windows 11
- [.NET 10 SDK](https://dotnet.microsoft.com/) to build from source
- [FFmpeg](https://www.gyan.dev/ffmpeg/builds/) for video – the app offers to install it (`winget install Gyan.FFmpeg`). Screenshots work without it.

## Install

Clone and install with a Start menu shortcut:

```powershell
git clone https://github.com/ronhr0626/MinScreenGrabber.git
cd MinScreenGrabber
powershell -ExecutionPolicy Bypass -File .\Install.ps1
```

| Command | What it does |
|---|---|
| `Install.ps1` | Builds a Release version to `%LOCALAPPDATA%\MinScreenGrabber\app` and adds a Start menu shortcut |
| `Install.ps1 -Autostart` | Same, and starts the app when Windows starts |
| `Uninstall.ps1` | Removes the app and shortcuts (your pictures and videos are kept) |
| `dotnet run` | Runs from source for testing (stop with Ctrl+C) |

## Where files are saved

| Type | Folder |
|---|---|
| Screenshots | `D:\Skjermbilder`, or `Pictures\Skjermbilder` if there is no D: drive |
| Videos | `D:\Skjermopptak`, or `Videos\Skjermopptak` if there is no D: drive |
| Error log | `%LOCALAPPDATA%\MinScreenGrabber\error.log` |

Both folders can be changed with **Browse...** in the window.

## Project structure

| File | Purpose |
|---|---|
| `Program.cs` | Start-up, single instance, error logging |
| `MainForm.cs` | Main window, hotkeys, screenshot and video flow |
| `RegionSelector.cs` | Frozen, dimmed screen where you drag an area |
| `ScreenCapture.cs` | Grabs the desktop and saves PNG |
| `Recorder.cs` | Starts/stops FFmpeg and combines video + sound |
| `AudioTrack.cs` | Records computer sound / microphone to WAV (NAudio) |
| `FloatingLauncher.cs` | Camera button at the screen edge |
| `RecordingBar.cs` | `REC 00:00` timer and Stop button |
| `FrameOverlay.cs` | Red frame around the recorded area |
| `SavedToast.cs` | Popup after saving |
| `TaskbarButtons.cs` | Taskbar thumbnail buttons and red recording badge |
| `CaptureExclusion.cs` | Hides the app's own small windows from recordings |
| `FfmpegLocator.cs` / `FfmpegInstaller.cs` / `UpdateChecker.cs` | Find, install, update and uninstall FFmpeg |
| `Install.ps1` / `Uninstall.ps1` | Install to / remove from the Start menu |

## Troubleshooting

| Problem | Fix |
|---|---|
| **PrtSc opens the Windows Snipping Tool** | Click *Let MinScreenGrabber use PrtSc...* in the window and turn off *"Use the Print screen key to open screen capture"* |
| **No sound in the video** | Check that *Record computer sound* / *Record microphone* is ticked |
| **"FFmpeg is needed"** | Click *Yes* to install it, or run `winget install Gyan.FFmpeg` |
| **App seems gone** | It runs in the background – open it from the Start menu, or look for the camera button at the screen edge |

## Third-party software

- **FFmpeg** is a separate program and is **not** included. It is downloaded from [gyan.dev](https://www.gyan.dev/ffmpeg/builds/) (official Windows builds, linked from [ffmpeg.org](https://ffmpeg.org/download.html)) and is licensed under LGPL/GPL.
- **[NAudio](https://github.com/naudio/NAudio)** (MIT license) is used for audio capture.