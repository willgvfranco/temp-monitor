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
Sem testes automatizados: rodar e conferir que os valores batem com o `nvidia-smi` (GPU).

## Convenções
- .NET 10, WinForms, tudo em `Program.cs` enquanto for pequeno.
- Sensores ficam na lista `_metrics` (nome do sensor do LHM + limites de alerta/quente).
