# Revit.Sdk

[![Revit 2021-2027](https://img.shields.io/badge/Revit-2021–2027-green.svg)](https://www.autodesk.com/products/revit/overview)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE.md)
[![VolocyNazad](https://img.shields.io/badge/VolocyNazad-blue.svg)](https://github.com/VolocyNazad)

An MSBuild SDK for developing Autodesk Revit extensions. It streamlines plugin project setup, selects the target platform for a given Revit version, and automates common build operations.

## Features

- support for Revit 2021–2027;
- selecting the target Revit version via the build configuration name;
- automatic selection of `net48` for Revit 2021–2024, `net8.0-windows` for Revit 2025–2026 and `net10.0-windows` for Revit 2027;
- conditional compilation constants for different API versions: `VERSION_2025`, `IS2025`, `BEFORE2026`, `AFTER2024`, and others;
- excluding `RevitAPI.dll` and `RevitAPIUI.dll` from the output directory;
- launching the installed Revit during debugging;
- generating an `.addin` manifest for external applications and commands;
- optional dependency merging via ILRepack;
- optional code signing of the add-in assembly with a development certificate, so Revit stops asking for permission to load the add-in on every start.

## Usage

Specify the SDK package and its version in the project file:

```xml
<Project Sdk="VolocyNazad.Revit.Sdk/VERSION">
  <PropertyGroup>
    <Configurations>Debug_2026;Debug_2027;Release_2026;Release_2027</Configurations>
  </PropertyGroup>
</Project>
```

Replace `VERSION` with the package version you need. The configuration name must follow the `<Debug|Release>_<year>` format, e.g. `Debug_2027`. The SDK extracts the year after the `_` character and uses it as the target Revit version. Add one configuration per Revit year you target (supported years: 2021–2027); any other year fails the build with an error.

## Manifest generation

To generate `.addin` on build, enable `GenerateAddinOnBuild` and declare the extension classes:

```xml
<PropertyGroup>
  <GenerateAddinOnBuild>true</GenerateAddinOnBuild>
  <AddinOutputDirectory>$(MSBuildProjectDirectory)\output</AddinOutputDirectory>
  <Authors>YOUR_VENDOR_ID</Authors>
</PropertyGroup>

<ItemGroup>
  <ExternalApplication Include="My application">
    <Name>My application</Name>
    <FullClassName>MyPlugin.Application</FullClassName>
  </ExternalApplication>

  <ExternalCommand Include="My command">
    <Name>My command</Name>
    <FullClassName>MyPlugin.Commands.MyCommand</FullClassName>
    <Text>Run command</Text>
    <VisibilityMode>AlwaysVisible</VisibilityMode>
  </ExternalCommand>
</ItemGroup>
```

The `Authors` value is used as `VendorId` and `VendorDescription` in the generated manifest.

After the build, the manifest will be created at:

```text
<AddinOutputDirectory>/addins/<RevitVersion>/<AssemblyName>.addin
```

By default, `AddinOutputDirectory` points to the project directory.

## Debugging in Revit

Add the `LaunchRevit` property to launch Revit together with the debugger:

```xml
<PropertyGroup>
  <LaunchRevit>true</LaunchRevit>
</PropertyGroup>
```

By default, the SDK launches `C:\Program Files\Autodesk\Revit <year>\Revit.exe` with the `/language ENG` argument. The path and arguments can be overridden via the `StartProgram` and `StartArguments` properties.

## Dependency merging

To merge libraries into the plugin assembly, add the ILRepack package and enable repacking:

```xml
<PropertyGroup>
  <IsRepackable>true</IsRepackable>
  <RepackBinariesExcludes>RevitAPI.dll;RevitAPIUI.dll</RepackBinariesExcludes>
</PropertyGroup>

<ItemGroup>
  <PackageReference Include="ILRepack" Version="VERSION" PrivateAssets="all" />
</ItemGroup>
```

After merging, the SDK removes unmerged dependency assemblies and symbols from the output directory,
keeping the merged add-in assembly and files listed in `RepackBinariesExcludes`.

## Code signing for local builds

Revit asks for permission to load an unsigned add-in on every start. A signed add-in whose certificate is trusted skips that prompt.

1. Install the development certificate once per machine. Run this in the add-in project:

   ```powershell
   dotnet msbuild -t:InstallCodeSigningCertificate
   ```

   The target creates a self-signed code signing certificate with the subject `CN=Revit Add-in Development` in the current user's personal store and trusts it in the `Root` and `TrustedPublisher` stores. Windows may ask once to confirm adding the certificate to the trusted root store.

2. Enable signing in the project:

   ```xml
   <PropertyGroup>
     <SignAddinAssembly>true</SignAddinAssembly>
   </PropertyGroup>
   ```

The target runs after `RepackAddinFiles`, so the signature covers the merged assembly, and every rebuild signs the assembly again. The SDK signs the assembly and creates the certificate in its task through Windows CryptoAPI, so the build needs no PowerShell and no Windows SDK, and an execution policy that blocks scripts does not stop it. The SDK signs Debug configurations only: a `Release_*` build stays unsigned even when the property is `true`, so a released assembly never carries a signature from the development certificate.

| Property | Meaning |
| --- | --- |
| `SignAddinAssembly` | Signs the output assembly when `true`. Off by default. |
| `CodeSigningCertificateSubject` | Subject used to find the certificate. Default `CN=Revit Add-in Development`. |
| `CodeSigningCertificateThumbprint` | Signs with exactly this certificate. The build fails when the store does not hold it. |

When no certificate matches the subject, the build writes a warning and leaves the assembly unsigned, so CI and a fresh machine need no setup. When the certificate exists but Windows does not trust its chain, the build signs the assembly and writes a warning that names the trust step. To remove the certificate, run `dotnet msbuild -t:RemoveCodeSigningCertificate`; the next build leaves the add-in unsigned and Revit asks again.

## Building the SDK

```powershell
dotnet build Toolkit.Revit.Sdk.slnx -p:Platform=x64
```

The NuGet package is created automatically in the `artifacts` directory.

## License

The project is distributed under the [MIT](LICENSE.md) license.

## Development documentation

- [Repository policy index](docs/policies/README.md)
- [Repository guide and technology stack](docs/repository.md)

## Contributing

Read [CONTRIBUTING.md](CONTRIBUTING.md) before submitting changes.
