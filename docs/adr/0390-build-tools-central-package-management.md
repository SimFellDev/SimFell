# 0390. NuGet package versions are central, in Directory.Packages.props

Status: Accepted

## Context

Several projects reference the same packages. `Directory.Packages.props` at the repository root applies to every project
and to every single-file `.cs` script, and a version on a reference is then an error (NU1008). `MauiVersion` is a
property of the MAUI workload, and a project's own value replaces it. A compiler loads a source generator built
against its own Roslyn version or an earlier one. .NET SDK 10.0.4xx has Roslyn 5.9. The ASP.NET Core 11 packages need a
net11.0 project.

## Decision

- `Directory.Packages.props` sets `ManagePackageVersionsCentrally` and has one `PackageVersion` for each package. A
  `PackageReference` or a script's `#:package` names the package alone.
- `Directory.Packages.props` sets `MauiVersion`, the version of every MAUI package.
- Microsoft.CodeAnalysis.CSharp is at the Roslyn version of the SDK in `global.json`, for the source generators.
  `tools/comments.cs` sets `ManagePackageVersionsCentrally` to `false` and has its own, later version.
- The ASP.NET Core and Microsoft.Extensions packages of the .NET release are at the 10.0 version of the projects'
  `net10.0`.
- The Aspire SDK's version is in `FellowshipSim.AppHost.csproj`'s `Sdk` attribute, and `aspire.config.json` has the same
  version.

## Code

- `Directory.Packages.props`
- `global.json`
- `aspire.config.json`
- `tools/comments.cs`
- `src/FellowshipSim.AppHost/FellowshipSim.AppHost.csproj`
