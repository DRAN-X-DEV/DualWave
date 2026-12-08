# DualWave application size comparison

Measurement date: 2026-12-07 for the variant comparisons below. Windows 11 x64, .NET SDK 8.0.428. All variants were
published from the same Release source tree for win-x64; PDBs were disabled. Sizes
below are publish-folder or archive bytes converted to MiB (1 MiB = 1,048,576 bytes).
These measurements are specific to this checkout and machine.

## Tested publish variants

| Publish mode | Executable / folder | Runtime bundled | Compatibility and trade-off |
| --- | ---: | --- | --- |
| Self-contained, single-file, ReadyToRun + bundle compression (2026-12-07 baseline) | DualWave.exe 96,592,130 B (92.12 MiB); portable ZIP 90,393,421 B (86.23 MiB); installer 90,182,293 B (85.96 MiB) | Yes | No separate .NET installation required. Largest tested compressed self-contained form; ReadyToRun may improve startup but its time impact has not been measured. |
| Self-contained, single-file, no ReadyToRun + bundle compression | DualWave.exe 79,331,888 B (75.66 MiB) | Yes | Same self-contained runtime and target support; 17.9% smaller than the current executable. Startup impact is unmeasured, so this is not yet selected for release. |
| Framework-dependent, single-file, no bundle compression | DualWave.exe 28,614,206 B (27.29 MiB) | No | Below 30 MiB, but requires a compatible .NET 8 Windows Desktop Runtime installed on the machine. Lower download size trades away standalone operation and adds a runtime prerequisite. SDK bundle compression is unsupported for this framework-dependent publish. |
| Framework-dependent, multi-file | 28,593,148 B (27.27 MiB), 19 files | No | Essentially the same payload size as framework-dependent single-file, with more files to manage and the same runtime prerequisite. |
| Self-contained, multi-file, no ReadyToRun | 196,217,583 B (187.13 MiB), 478 files | Yes | Uncompressed file layout; useful for identifying payload components, not a candidate release package. |

The official release profile remains self-contained until startup, runtime availability,
and support trade-offs are evaluated. No publishing configuration was changed based on
size alone.

## Final audit package (2026-12-08)

The release profile was rebuilt from the audited working tree on the same Windows x64
machine: DualWave.exe 96,592,145 bytes (92.12 MiB), portable ZIP 90,397,578 bytes
(86.23 MiB), and installer 90,180,745 bytes (85.96 MiB). The publish directory and
portable archive contain five files: the app, tuning defaults, SVG icon, third-party
notices, and Inter font license. The installer compiled successfully; install/uninstall
was not repeated because this user profile already has the app installed.

## Framework-dependent payload breakdown

The multi-file framework-dependent variant gives the clearest component split:

| Component | Bytes | MiB |
| --- | ---: | ---: |
| DualWave app assemblies and apphost (DualWave.dll, DualWave.Core.dll, DualWave.Windows.dll, DualWave.exe) | 2,432,000 | 2.32 |
| NAudio assemblies | 547,328 | 0.52 |
| Serilog assemblies | 194,048 | 0.19 |
| Microsoft.Windows.SDK.NET.dll + WinRT.Runtime.dll | 25,406,544 | 24.23 |
| tuning.default.json, Assets/dualwave.svg, runtime/dependency manifests | 13,228 | 0.01 |
| **Total framework-dependent folder** | **28,593,148** | **27.27** |

The app assemblies include the WPF XAML and embedded fonts. The largest individual
framework-dependent payload is Microsoft.Windows.SDK.NET.dll (24,877,600 bytes /
23.70 MiB), pulled in by the Bluetooth device monitor's Windows.Devices.Bluetooth and
Windows.Devices.Enumeration APIs. WinRT.Runtime.dll is 528,944 bytes. The published
framework-dependent folder does not include the .NET Desktop Runtime.

The current self-contained single-file executable bundles the framework-dependent
application payload plus the .NET Core and WPF runtimes. This measurement supports that
runtime bundling is the main reason its size is above 30 MiB; it does not isolate every
runtime component in the compressed bundle.

## Architectural limits and options

- A self-contained WPF publish below 30 MiB is not realistic with the tested .NET 8
  publishing model. The smallest tested self-contained single-file result is 75.66 MiB.
- Microsoft documents WPF trimming as unsupported because WPF depends heavily on
  reflection and runtime inspection. Native AOT is also not compatible with WPF.
  Enabling trimming or AOT would risk removing XAML-bound or dynamically discovered
  components and is not recommended for this app.
- C++ or Rust with direct Windows APIs could produce a smaller native application, but
  would require replacing or reimplementing the WPF UI, audio capture/render lifecycle,
  Bluetooth endpoint monitoring, synchronization, persistence, recovery, installer
  integration, and accessibility behavior. That migration has not been prototyped or
  measured and is outside the current authorization.
- Replacing the Bluetooth monitor's WinRT API with lower-level Windows APIs might reduce
  the 24.23 MiB WinRT payload, but could change device notification, battery, pairing, or
  recovery behavior. It is a component migration and requires a separate design and
  compatibility test before approval.
- Removing ReadyToRun is the only measured size reduction that preserves self-contained
  deployment without changing source architecture. It saves 16.46 MiB on this build;
  launch time and real audio behavior must be compared before adopting it.

## Package inspection

The release publish directory contains DualWave.exe, tuning.default.json,
Assets/dualwave.svg, THIRD_PARTY_NOTICES.md, and Inter-LICENSE.txt. No PDBs, test
assemblies, benchmark tools, or developer utilities are packaged. The portable archive
contains the same five entries; the installer copies those files. VB-CABLE files are
excluded by default and were not present in the staged package.

For DSP microbenchmark evidence and the physical performance measurements still
required, see [docs/development/PERFORMANCE_BASELINE.md](../development/PERFORMANCE_BASELINE.md).

## Documentation

- [Single-file deployment](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/)
- [Known trimming incompatibilities](https://learn.microsoft.com/en-us/dotnet/core/deploying/trimming/incompatibilities)
- [Windows app publish options](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/publish-first-app)
