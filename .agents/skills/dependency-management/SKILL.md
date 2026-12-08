---
name: dependency-management
description: Select, pin, audit and reduce DualWave dependencies while preserving .NET 8 compatibility and keeping development tools out of shipping artifacts. Use when adding/removing/updating NuGet packages, SDK tools or third-party binaries.
---

# Dependency Management

## Before changing dependencies

1. Check `git status`, project/package references, transitive dependencies and `dotnet list DualWave.sln package --outdated` / `--vulnerable` results.
2. Verify the package identity, owner, source, license, maintenance, target frameworks, dependency tree and whether it introduces runtime files or network behavior.
3. State the problem the dependency solves and compare it with BCL, existing packages and tools already installed.
4. Keep development dependencies in test/benchmark projects or a local tool manifest. Use `PrivateAssets="all"` and an explicit asset set for test-only analyzers/collectors where appropriate.
5. Pin versions reproducibly. Do not bulk-upgrade transitive or direct dependencies. Make compatibility changes in a separate, reviewed step.

## DualWave-specific checks

- The shipping graph is `DualWave.App` → `DualWave.Windows` → `DualWave.Core`. A package in those projects can affect the self-contained single-file app.
- Tools, BenchmarkDotNet and Coverlet must not be project references of the app or be included in installer payloads.
- Audit license and privacy/network behavior. Never introduce telemetry, update checks, driver downloads or network clients into DualWave.
- Verify trimming/AOT annotations and native assets before considering them for publishing.

## Commands

```powershell
dotnet list DualWave.sln package --include-transitive
dotnet list DualWave.sln package --outdated
dotnet list DualWave.sln package --vulnerable --include-transitive
dotnet tool list --local
dotnet tool restore
```

## References

- [.NET tool security guidance](https://learn.microsoft.com/dotnet/core/scripts/tools/global-tools)
- [NuGet package reference guidance](https://learn.microsoft.com/nuget/consume-packages/package-references-in-project-files)

## Offline security and privacy

- Keep application behavior free of network clients, accounts, telemetry, remote configuration, auto-update and driver downloads. Explicit vendor/release links are user initiated.
- Trace settings, endpoint IDs, audio buffers, logs and diagnostics to storage, clipboard and child processes. Minimize retention and redact personal paths/serials.
- Avoid unsafe deserialization, broad registry edits, unnecessary elevation and hidden persistence. Make permissions clear and narrowly scoped.
- Inspect dependency licenses and provenance before release; distinguish app dependencies from compiler, installer and test tooling.
