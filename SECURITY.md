# Security Policy

## Supported versions

Only the latest release (and the `main` branch) receives security fixes.

## Reporting a vulnerability

Please **do not open a public issue** for security problems.

Report it privately through GitHub: go to the repository's **Security** tab →
**Report a vulnerability** (GitHub private vulnerability reporting). Include:

- what you found and its impact,
- steps to reproduce (Windows version, CPU/GPU, app version or commit),
- any proof of concept, if you have one.

You should get a first answer within 7 days. Once a fix is released, you will be credited
in the changelog unless you prefer to stay anonymous.

## Why the app asks for administrator rights

`app.manifest` sets `requestedExecutionLevel="requireAdministrator"`, so Windows shows a UAC
prompt on every start. This is required because CPU temperature, power and per-core sensors
are read from model-specific registers (MSRs), which only kernel code can access.
[LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) talks
to that kernel code through a driver, and opening the driver needs admin rights.

GPU sensors (NVIDIA through NVAPI, AMD/Intel through their libraries) work without admin. If the
app is started without the required rights, or the driver is missing, it keeps running and shows
only the sensors it can read.

Running elevated means a bug in this app runs with admin rights too, so the app is kept small on
purpose:

- it makes **no network connections** and collects no telemetry;
- it reads no configuration files, environment variables or command-line input;
- the only file it writes is the optional CSV log, created in the current user's
  `Documents\TempMonitor\` folder with a new, timestamped name (an existing file is never
  overwritten).

## The PawnIO driver

CPU sensors need the **PawnIO** kernel driver (`winget install --id namazso.PawnIO -e`).
PawnIO is a signed driver that exposes hardware access through small, purpose-built modules, and it
replaces the older WinRing0 driver, which is flagged by Microsoft Defender and anti-cheat tools
because any program could use it to read and write arbitrary physical memory (CVE-2020-14979).

- Install PawnIO only from its official source (winget package `namazso.PawnIO` or
  <https://pawnio.eu>).
- Like any kernel driver, it runs with full system privileges: install it only if you need
  CPU readings. The GPU part of the app works without it.
- To remove it, uninstall **PawnIO** from *Settings → Apps*.

## Dependencies

- NuGet versions are pinned in `TempMonitor.csproj` and locked in `packages.lock.json`.
- `NuGetAudit` checks every restore/build against the GitHub Advisory Database.
- Dependabot (`.github/dependabot.yml`) opens weekly update PRs.
- Manual check: `dotnet list package --vulnerable --include-transitive`.
