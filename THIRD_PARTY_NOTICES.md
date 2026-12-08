# Third-party notices

The portable package and installer include the project license, Inter license,
and a Licenses directory containing license material from the resolved packages.
DualWave.cdx.json lists the NuGet and runtime components selected by the Windows
app dependency manifest. Build, test, and installer tooling is described below.

| Component | License and use |
| --- | --- |
| .NET and Windows Desktop runtime packs | MIT package metadata. The package includes Microsoft's runtime license and applicable third-party notices supplied by the restored packs. |
| Microsoft Windows SDK .NET projection and WinRT runtime | `Microsoft.Windows.SDK.NET.dll` and `WinRT.Runtime.dll` are distributed unmodified from `Microsoft.Windows.SDK.NET.Ref` to enable Bluetooth WinRT calls. See [Microsoft's terms](https://aka.ms/WinSDKLicenseURL) and the [explicit SDK redistribution list](https://learn.microsoft.com/en-us/legal/windows-sdk/redist#microsoftwindowssdknetref). |
| NAudio 2.2.1 and its component packages | MIT. Based on the license in the exact NuGet package and the component package metadata. Copyright Mark Heath and contributors. |
| Serilog 4.3.0 and Serilog.Sinks.File 6.0.0 | Apache 2.0. Copyright Serilog contributors. Apache license text included. |
| Inter | SIL Open Font License 1.1. The bundled font files and their license contain the attribution to The Inter Project Authors. |
| Inno Setup | The setup executable uses Inno Setup's installer engine. Copyright Jordan Russell and Martijn Laan. See [Inno Setup](https://jrsoftware.org/) and the terms supplied with the compiler in use. |
| xUnit, its VS runner, Microsoft.NET.Test.Sdk and Coverlet | Test tooling only. See the exact package metadata in the development dependency inventory. |
| FluentAssertions 8.8.0 | Xceed Community License. Used by tests. The publisher states that open-source and non-commercial use is free and commercial use requires a license. |
| BenchmarkDotNet and local dotnet tools | Development tooling only. Resolved independently of the app release graph. |

VB-CABLE is a separately obtained virtual cable. DualWave neither packages nor
installs it. The application can open the vendor's site on request. Dolby and
other proprietary audio products mentioned in research notes are references.
The source implements stereo processing, including filters, delay, mixing and
resampling. It does not include a Dolby decoder.

The repository supplies DualWave branding art and demonstration screenshots.
See the release audit for the limits of provenance verification.
