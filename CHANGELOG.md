# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.0] - 2026-12-10

First public release.

### Added

- CPU and GPU temperature, load and power draw with current, minimum and maximum values.
- Support for Intel and AMD CPUs and NVIDIA, AMD and Intel GPUs, preferring a dedicated GPU
  over integrated graphics; unknown sensor names fall back to the hottest reading.
- Tray icon showing the current CPU temperature, colored by state (ok, warm, hot).
- Optional CSV logging to `Documents\TempMonitor\`, with column names that are stable across languages.
- Hand-painted sensor table with CPU/GPU sections, detected hardware names and state dots.
- Inline notice when CPU sensors or all sensors are unavailable, with a button that copies the
  PawnIO install command.
- Automatic light/dark theme that follows Windows live, using design tokens that meet WCAG 2.2 AA contrast.
- Per-monitor DPI support (PerMonitorV2) and a new app icon.
- Accessibility: the sensor table exposes its values to screen readers; the notice is announced as an alert.
- Localization with `.resx` resources: Português (Brasil), English and Русский, with a language
  selector that applies immediately and is remembered between runs.
- English, Brazilian Portuguese and Russian READMEs, screenshots of both themes and of the PawnIO notice.
- xUnit test suite (42 tests) for sensor selection, formatting/CSV output and localization
  (key parity and format placeholders across locales).
- GitHub Actions CI: build with warnings as errors and run the tests on `windows-latest`.
- Dependabot for NuGet and GitHub Actions; NuGet audit and a `packages.lock.json` with pinned versions.
- `SECURITY.md` with private reporting instructions and why admin rights and PawnIO are needed.
- `.editorconfig` with code style enforced at build time, `LICENSE` (MIT), `CONTRIBUTING.md` and this changelog.

### Changed

- Sensor selection and formatting moved out of the main form into `SensorPicker` and `Formatting`.
- The status line keeps showing the CSV file path while logging instead of disappearing after one second.
- `.gitignore` replaced with one for .NET and Visual Studio.

### Fixed

- The app no longer crashes when the sensors fail to open (no admin rights, missing or blocked driver);
  it keeps running with the sensors it can read and shows the reason.
- A failing sensor update no longer stops the refresh timer.
- CSV logging errors (missing Documents folder, access denied, disk full) stop logging with a
  warning instead of crashing; the log file is never overwritten.
- Labels were clipped at 150% display scaling because the window and columns did not scale with the fonts.
- Tray icon handles, the context menu, fonts and the timer are now released properly on exit.

[Unreleased]: https://github.com/willgvfranco/temp-monitor/compare/v1.0.0...HEAD
[1.0.0]: https://github.com/willgvfranco/temp-monitor/releases/tag/v1.0.0
