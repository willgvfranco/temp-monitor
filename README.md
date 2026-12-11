# temp-monitor

Small Windows app that shows CPU and GPU temperature, load and power draw, with min/max
tracking, a tray icon showing the current CPU temperature, and optional CSV logging.

Works on any Windows PC: Intel or AMD CPUs, NVIDIA, AMD or Intel GPUs (a dedicated GPU is
preferred over integrated graphics). Unknown sensor names fall back to the hottest reading.

## Requirements
- Windows 10/11, .NET 10 (SDK to build, Desktop Runtime to run)
- **PawnIO driver** for CPU sensors (one-time, needs admin):
  ```powershell
  winget install --id namazso.PawnIO -e
  ```
  Without it the GPU still works but CPU temperature shows `—`.

## Run
```powershell
dotnet run
```
The app asks for administrator rights (needed to read CPU sensors).

## Build a single exe
```powershell
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```
Then run `publish\TempMonitor.exe`.

## Usage
- Minimize → goes to the tray. Double-click the tray icon to reopen; right-click → Sair to quit.
- Tray icon color: green = ok, orange = warm, red = hot.
- "Gravar CSV" writes one line per second to `Documents\TempMonitor\`.
