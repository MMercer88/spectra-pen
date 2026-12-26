# Spectra Pen

Draw, highlight and present on top of anything on your Windows screen.

## Install

Download [SpectraPen-Setup.msi](SpectraPen-Setup.msi) and open it. It installs for your account only, with no administrator access needed. [SpectraPen.exe](SpectraPen.exe) is the same app without an installer.

The files aren't code-signed, so Windows may show a warning the first time.

## What it does

- **Draw:** pen, highlighter, lines, arrows, boxes, ellipses, text, numbered markers and a laser pointer
- **Any color:** full spectrum picker, hex and RGB entry, a screen color picker and 24 quick colors
- **Erase:** only what is under the cursor, or whole marks
- **Present:** whiteboard and blackboard with pages, spotlight, highlighted cursor, fading ink and ghost mode
- **Capture:** screenshots of an area or a whole monitor
- **Pen tablets:** pressure, plus an action of your choice for each stylus button
- **Hotkeys:** one for every tool and action, all changeable

Settings are kept in `%APPDATA%\SpectraPen`.

## Build

Needs 64-bit Windows, the .NET SDK (7 or later) and [WiX Toolset](https://wixtoolset.org) 6 for the installer.

```powershell
powershell -ExecutionPolicy Bypass -File installer\build.ps1
```

This creates `SpectraPen.exe` and `SpectraPen-Setup.msi` in the main folder. To build only the app, run `dotnet build src -c Release`.

| Folder | Contents |
|---|---|
| `src` | The app (C#, WPF) |
| `installer` | Installer definition, helper and build script |

## License

Copyright (C) 2026 MMercer88

Spectra Pen is free software under the [GNU General Public License, version 3](LICENSE). You can use, change and share it, but if you share a version of it, you must make its source code available under the same license. It comes with no warranty.
