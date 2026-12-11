# Contributing

Thanks for helping improve Temp Monitor!

## Setup

1. Install Windows 10/11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download).
2. Clone the repository and run `dotnet run --project TempMonitor.csproj` (accept the UAC prompt).
3. For CPU sensors, install the PawnIO driver: `winget install --id namazso.PawnIO -e`.

## Before opening a pull request

```powershell
dotnet build TempMonitor.csproj -c Release -warnaserror
dotnet test tests/TempMonitor.Tests
dotnet format TempMonitor.csproj --verify-no-changes
```

- Keep changes small and focused; add or update tests for sensor selection, formatting or localization.
- New UI text goes into `Resources/Strings.resx` (pt-BR) and every `Strings.<lang>.resx` with the same keys.
- Keep CSV column names stable: they are part of the file format.
- Use [Conventional Commits](https://www.conventionalcommits.org/) (`feat: ...`, `fix: ...`, `docs: ...`).
- Add a line to the `Unreleased` section of [CHANGELOG.md](CHANGELOG.md).

## Reporting issues

Open an issue with your CPU/GPU model, Windows version and, if possible, a screenshot.
Security problems: follow [SECURITY.md](SECURITY.md) instead of opening a public issue.
