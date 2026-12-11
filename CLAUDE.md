# temp-monitor

Monitor de temperatura leve para Windows (CPU/GPU), alternativa ao Alienware Command Center.

## Contexto
- Funciona em qualquer PC Windows: CPU Intel/AMD, GPU NVIDIA/AMD/Intel (dedicada tem prioridade).
- Testado em: Alienware, i7-12700H + RTX 3070 Ti Laptop.
- Lê sensores via [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) (NuGet).
- Temperatura do CPU precisa de admin + driver **PawnIO** instalado. GPU NVIDIA funciona sem isso.
- Repo: https://github.com/willgvfranco/temp-monitor

## Como rodar
```powershell
dotnet run
```
O app pede admin (UAC) por causa do `app.manifest`.

## Build (exe único)
```powershell
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```

## Como testar
```powershell
dotnet build TempMonitor.csproj -c Release -warnaserror
dotnet test tests/TempMonitor.Tests
dotnet format TempMonitor.csproj --verify-no-changes
```
Testes xUnit em `tests/TempMonitor.Tests` (seleção de sensores, formatação/CSV, localização). CI em
`.github/workflows/ci.yml`. Valores de hardware continuam manuais: rodar e comparar com o `nvidia-smi` (GPU).

## Convenções
- .NET 10, WinForms. UI (`MainForm`, `SensorTable`, `Notice`, `Theme`) em `Program.cs`; lógica testável
  em `SensorPicker.cs` e `Formatting.cs`; idiomas em `L10n.cs` + `Resources/Strings*.resx`.
- Sensores ficam em `MainForm.CreateMetrics()` (nome do sensor do LHM + limites de alerta/quente).
- Estilo de código no `.editorconfig` (checado no build). Versão no `TempMonitor.csproj`, histórico no `CHANGELOG.md`.
