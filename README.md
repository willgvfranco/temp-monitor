**English** · [Português (Brasil)](README.pt-BR.md) · [Русский](README.ru.md)

# <img src="docs/icon.png" alt="" width="32" height="32"> Temp Monitor

[![CI](https://github.com/willgvfranco/temp-monitor/actions/workflows/ci.yml/badge.svg)](https://github.com/willgvfranco/temp-monitor/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

Lightweight Windows CPU and GPU temperature monitor with tray icon, min/max tracking and CSV logging.

## Screenshots

| Light | Dark | Without the PawnIO driver |
| --- | --- | --- |
| ![Temp Monitor, light theme](docs/screenshot.png) | ![Temp Monitor, dark theme](docs/screenshot-dark.png) | ![Notice shown when CPU sensors are unavailable](docs/screenshot-no-pawnio.png) |

## Features

- CPU and GPU temperature, load and power draw, with current, minimum and maximum values.
- Works on any Windows PC: Intel or AMD CPUs; NVIDIA, AMD or Intel GPUs (a dedicated GPU is
  preferred over integrated graphics). Unknown sensor names fall back to the hottest reading.
- Tray icon that shows the current CPU temperature, colored green (ok), orange (warm) or red (hot).
- Optional CSV logging, one line per second, with column names that stay the same in every language.
- Follows the Windows light/dark theme live; per-monitor DPI aware.
- Friendly notice when CPU sensors are unavailable, with a one-click copy of the PawnIO install command.
- Interface in Português (Brasil), English and Русский, switchable at runtime.
- Keeps running when a sensor or the CSV file fails (the error is shown instead of crashing).

## Tech stack

- C# / .NET 10, Windows Forms
- [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) for sensor access
- `.resx` resources for localization
- xUnit + NSubstitute for tests, GitHub Actions for CI

## Getting started

### Prerequisites

- Windows 10/11
- [.NET 10 SDK](https://dotnet.microsoft.com/download) to build (the .NET 10 Desktop Runtime is enough to run a published exe)
- **PawnIO driver** for CPU sensors (one-time install, needs admin):
  ```powershell
  winget install --id namazso.PawnIO -e
  ```
  Without it the GPU still works, but CPU readings show `—`. Only install PawnIO from its official
  source; see [SECURITY.md](SECURITY.md) for why the driver and admin rights are needed.

### Environment variables

None. The app has no configuration file and no `.env`; the language choice is stored in
`HKCU\Software\TempMonitor`.

### Install

```powershell
git clone https://github.com/willgvfranco/temp-monitor.git
cd temp-monitor
dotnet restore TempMonitor.csproj
```

### Run

```powershell
dotnet run --project TempMonitor.csproj
```

The app asks for administrator rights (UAC), needed to read CPU sensors.

### Test

```powershell
dotnet test tests/TempMonitor.Tests
```

The tests cover sensor selection, formatting/CSV output and localization. Hardware readings
are checked manually: run the app and compare the GPU values with `nvidia-smi`.

### Build a single exe

```powershell
dotnet publish TempMonitor.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```

Then run `publish\TempMonitor.exe`.

## Usage

- Minimize: the window goes to the tray. Double-click the tray icon to reopen it; right-click → **Exit** to quit.
- **Reset min/max** clears the tracked extremes; **Always on top** keeps the window above others.
- **Log to CSV** writes one line per second to `Documents\TempMonitor\temps-<timestamp>.csv`.
- **Language** (bottom of the window) switches the interface language. On first run it follows the
  Windows display language, falling back to Português (Brasil). The choice is remembered.

## Project structure

```
.
├── Program.cs             # Entry point, main window, sensor table, notice and theme tokens
├── SensorPicker.cs        # Sensor selection rules (CPU/GPU, name priority, fallbacks)
├── Formatting.cs          # Value formatting and CSV header/rows
├── L10n.cs                # Localization helper (active language, saved choice)
├── Resources/             # Strings.resx (pt-BR), Strings.en.resx, Strings.ru.resx
├── app.manifest           # Requests admin rights, per-monitor DPI
├── app.ico                # App icon
├── docs/                  # Screenshots and icon preview
├── tests/TempMonitor.Tests/  # xUnit tests
└── .github/               # CI workflow and Dependabot
```

## Commands

| Command | What it does |
| --- | --- |
| `dotnet run --project TempMonitor.csproj` | Run the app |
| `dotnet build TempMonitor.csproj -c Release -warnaserror` | Build (same as CI) |
| `dotnet test tests/TempMonitor.Tests` | Run the tests |
| `dotnet format TempMonitor.csproj --verify-no-changes` | Check formatting and code style (`.editorconfig`) |
| `dotnet publish ...` | Build the single exe (see above) |

## Roadmap

- Configurable alert thresholds and update interval.
- Optional notifications when a sensor stays hot.
- More languages (adding one is a new `Resources/Strings.<lang>.resx` plus an entry in `L10n.Languages`).
- Signed release builds attached to GitHub Releases.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). Security issues: see [SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE) © 2026 William Franco
