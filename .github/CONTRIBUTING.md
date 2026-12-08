# Contributing to DualWave

Thank you for contributing. DualWave routes Windows audio to two compatible
playback devices and operates offline.

## How to contribute

1. Fork the repository and create a branch from `main`.
2. Build and test: `dotnet build DualWave.sln -c Release` then
   `dotnet test DualWave.sln -c Release`.
3. Make your change, add or update tests, and keep the build at 0 warnings/errors.
4. Update `docs/development/PROGRESS.md` and `docs/development/V3_PLAN.md` if your change affects milestones.
5. Submit a pull request with local test results. Actions templates are included;
   hosted source CI is enabled for pushes and pull requests.

## Coding style

- Follow the existing file layout under `src/` and `tests/`.
- Keep Core free of Windows-specific types; put Windows API code in `DualWave.Windows`.
- Never claim audibility or compatibility you did not measure or test.
- Keep the UI readable at 100–200% scaling; add screenshots for visual changes.

## Reporting issues

Use the GitHub issue template (`.github/ISSUE_TEMPLATE/bug_report.yml`).
Review diagnostics from Settings → Advanced → Copy diagnostics before attaching
them. Report vulnerabilities privately using [the security policy](SECURITY.md).
