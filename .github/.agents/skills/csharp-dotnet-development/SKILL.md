---
name: csharp-dotnet-development
description: Develop DualWave's C# and .NET 10 code, project structure, configuration and APIs with compatible, maintainable patterns. Use when editing C# or project configuration, designing Core/Windows/App boundaries, or reviewing framework/API compatibility.
---

# C# and .NET Development

## Project defaults

DualWave uses nullable reference types, implicit usings and warnings-as-errors from `Directory.Build.props`. Core and command-line tools target `net10.0`; WPF and Windows adapters target `net10.0-windows10.0.19041.0`. Check each project file before selecting an API or package.

## Workflow

1. Place portable policies, DSP and routing contracts in `DualWave.Core`; put Windows interop and devices in `DualWave.Windows`; put presentation and app orchestration in `DualWave.App`.
2. Prefer existing abstractions and BCL APIs. Avoid a new package for a small local need; justify license, maintenance, footprint, security and runtime compatibility for every new dependency.
3. Use nullable annotations and explicit error results at system/device boundaries. Keep exceptions for exceptional failures and preserve useful causal context.
4. Respect asynchronous cancellation and ownership. Make resource ownership clear with `using`, `Dispose` or `IAsyncDisposable` as appropriate.
5. Keep public contracts and persisted JSON compatible. Add migration/default behavior before changing serialized shapes.
6. Verify API behavior against Microsoft Learn and Context7 for the exact framework/package version. Build with the repository SDK and warnings-as-errors.

## Common mistakes

- Using Windows-only APIs in Core.
- Assuming an API from a newer .NET target exists in the pinned SDK/framework.
- Adding package references to a shipping project for diagnostics/benchmarks.
- Converting device errors into silent success or swallowing exceptions without diagnostics.
- Hiding compiler/analyzer warnings instead of fixing or narrowly documenting a justified suppression.

## Validation

Run `dotnet format DualWave.sln --verify-no-changes --no-restore`, `dotnet build DualWave.sln -c Release`, and focused tests for behavior changes. Run `scripts/build/quality-check.ps1` for the full local gate.

