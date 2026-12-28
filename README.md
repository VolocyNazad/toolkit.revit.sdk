# Revit.Sdk

[![Revit 2021-2027](https://img.shields.io/badge/Revit-2021–2027-green.svg)](https://www.autodesk.com/products/revit/overview)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE.md)
[![VolocyNazad](https://img.shields.io/badge/VolocyNazad-blue.svg)](https://github.com/VolocyNazad)

An MSBuild SDK for Autodesk Revit add-ins. It sets up the project, picks the target framework from the
Revit version in the build configuration, and runs the build steps an add-in needs.

## Features

- Revit 2021–2027.
- The build configuration name sets the Revit version.
- The Revit version sets the target framework: `net48` for 2021–2024, `net8.0-windows` for 2025–2026
  and `net10.0-windows` for 2027.
- Version constants for conditional compilation: `VERSION_2025`, `IS2025`, `BEFORE2026`, `AFTER2024`
  and others.
- `RevitAPI.dll` and `RevitAPIUI.dll` stay out of the output directory.
- Debugging launches the installed Revit.
- The build writes the `.addin` manifest.
- ILRepack merges dependencies when you enable it.
- A development certificate signs the add-in assembly, so Revit stops asking for permission on every
  start.

## Usage

Reference the package in the project file:

```xml
<Project Sdk="VolocyNazad.Revit.Sdk/VERSION">
  <PropertyGroup>
    <Configurations>Debug_2026;Debug_2027;Release_2026;Release_2027</Configurations>
  </PropertyGroup>
</Project>
```

Replace `VERSION` with the package version you need. A configuration name has the form
`<Debug|Release>_<year>`, for example `Debug_2027`: the SDK takes the year after `_` as the Revit
version. Add one configuration per Revit year you target. A year outside 2021–2027 fails the build.

## Manifest generation

Set `GenerateAddinOnBuild` and describe the extension classes to generate the `.addin` manifest on
build:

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

`Authors` becomes `VendorId` and `VendorDescription` in the generated manifest.

The build writes the manifest to:

```text
<AddinOutputDirectory>/addins/<RevitVersion>/<AssemblyName>.addin
```

`AddinOutputDirectory` points to the project directory by default.

## Debugging in Revit

Set `LaunchRevit` to start Revit together with the debugger:

```xml
<PropertyGroup>
  <LaunchRevit>true</LaunchRevit>
</PropertyGroup>
```

The SDK starts `C:\Program Files\Autodesk\Revit <year>\Revit.exe` with `/language ENG` by default. Use
`StartProgram` and `StartArguments` to change the program and its arguments.

## Dependency merging

Add the ILRepack package and turn repacking on to merge libraries into the add-in assembly:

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

Revit asks for permission to load an unsigned add-in on every start. A signed add-in with a trusted
certificate skips that prompt.

1. Install the development certificate once per machine. Run this in the add-in project:

   ```powershell
   dotnet msbuild -t:InstallCodeSigningCertificate
   ```

   The target creates a self-signed code signing certificate with the subject
   `CN=Revit Add-in Development` in the current user's personal store and trusts it in the `Root` and
   `TrustedPublisher` stores. Windows may ask once to confirm adding the certificate to the trusted
   root store.

2. Turn signing on in the project:

   ```xml
   <PropertyGroup>
     <SignAddinAssembly>true</SignAddinAssembly>
   </PropertyGroup>
   ```

Signing runs after `RepackAddinFiles`, so the signature covers the merged assembly, and every rebuild
signs again. The SDK signs the assembly and creates the certificate in its own MSBuild tasks through
Windows CryptoAPI: the build needs no PowerShell and no Windows SDK, and a policy that blocks scripts
does not stop it. Only Debug configurations sign. A `Release_*` build stays unsigned even with the
property set, so a released assembly never carries a development signature.

| Property | Meaning |
| --- | --- |
| `SignAddinAssembly` | Signs the output assembly when `true`. Off by default. |
| `CodeSigningCertificateSubject` | Subject used to find the certificate. Default `CN=Revit Add-in Development`. |
| `CodeSigningCertificateThumbprint` | Signs with exactly this certificate. The build fails when the store does not hold it. |

When no certificate has the subject, the build writes a warning and leaves the assembly unsigned, so CI
and a fresh machine need no setup. When the certificate exists but Windows does not trust its chain,
the build signs the assembly and warns about the missing trust step. To remove the certificate, run
`dotnet msbuild -t:RemoveCodeSigningCertificate`; the next build leaves the add-in unsigned and Revit
asks again.

## Building the SDK

```powershell
dotnet build Toolkit.Revit.Sdk.slnx -p:Platform=x64
```

The build creates the NuGet package in `artifacts/`.

## License

The project is distributed under the [MIT](LICENSE.md) license.

## Development documentation

- [Repository policy index](docs/policies/README.md)
- [Repository guide and technology stack](docs/repository.md)

## Contributing

Read [CONTRIBUTING.md](CONTRIBUTING.md) before submitting changes.
