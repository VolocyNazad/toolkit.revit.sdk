# Repository guide

Paths in this document are relative to the repository root.
Read the [development policy](policies/development.md) alongside this guide.

## About

This repository builds `VolocyNazad.Revit.Sdk`, a custom MSBuild SDK for Autodesk Revit add-in
projects, published under the `VolocyNazad` organization. It supports Revit 2021–2027.

The Revit year in the build configuration name selects the target framework: `net48` for 2021–2024,
`net8.0-windows` for 2025–2026 and `net10.0-windows` for 2027. The SDK also defines the version
constants (`VERSION_2025`, `IS2025`, `BEFORE2026`, `AFTER2024`, up to `AFTER2027`), checks that the year
is within 2021–2027, keeps `RevitAPI.dll` and `RevitAPIUI.dll` out of the output, generates the
`.addin` manifest, merges dependencies with ILRepack, and signs the add-in assembly with a development
certificate so Revit stops asking for permission to load it.

`impact.revitaddinapi/revit` and every `toolkit.revit.*` repository build against it with
`<Project Sdk="VolocyNazad.Revit.Sdk/...">`.

## Repository structure

```
.
├── Directory.Packages.props           central package versions
├── docs/                              this guide and the policies
├── scripts/                           repository validator, changelog tool, release check
├── src/
│   └── Toolkit.Revit.Sdk/             the SDK itself (MSBuild tasks and targets)
│       ├── CodeSigning/               certificate creation, Authenticode signing and removal in C#
│       └── Sdk/                       .props and .targets a consuming project imports
└── tests/
    ├── Directory.Packages.props       test-only package versions
    └── Toolkit.Revit.Sdk.Tests/       xunit tests for the task logic (e.g. GenerateAddinManifest)
```

## Tech stack

- .NET, multi-targets `net48;net10.0`.
- `Microsoft.Build.Utilities.Core` for the MSBuild task API.
- MinVer, which derives the version from git tags.
- PolySharp, which supplies the C# language polyfills.
- Central package management: versions live in `Directory.Packages.props`, and
  `ManagePackageVersionsCentrally=true` keeps them out of the projects. Test-only versions live in
  `tests/Directory.Packages.props`, which imports the root file.
- xUnit v3 through Microsoft.Testing.Platform. The tests are in `tests/Toolkit.Revit.Sdk.Tests`, target
  `net10.0`, and come in two styles:
  - Task logic (`GenerateAddinManifest`) is tested by creating the task directly with
    `Microsoft.Build.Utilities.TaskItem` inputs and checking the generated `.addin` XML.
  - `.props`/`.targets` logic (version parsing, `DefineConstants`, `RemoveRevitAPICopyLocal`,
    `ValidateMajorRevitVersion`) is tested by importing the real files into a throwaway project and
    evaluating or building it through `Microsoft.Build.Evaluation`/`Microsoft.Build.Execution`. The
    test bootstraps `Microsoft.Build.Locator` with `MSBuildLocator.RegisterDefaults()` in a
    `[ModuleInitializer]`, so the SDK import chain (`Sdk="Microsoft.NET.Sdk"`) resolves against the
    installed .NET SDK. No C# compile and no Revit is involved.

## Documentation layout

- `AGENTS.md` routes a change to the document that owns it.
- `docs/policies/` holds the rules a change must follow. The [policy index](policies/README.md) says
  what each policy covers.
- `docs/repository.md` describes the project, the repository structure and the technology stack.
- `changelog.d/` holds the pending changelog fragments: a consumer-visible change adds one, and the
  release preparation composes them into `CHANGELOG.md`. The rules are in the
  [changelog policy](policies/changelog.md). Git does not track empty directories, so the folder exists
  only while a fragment is pending.
- `scripts/` holds the repository validator, the changelog tool and the release check.

The root solution shows the documentation files under a `docs` solution folder in Visual Studio and
keeps their subfolder structure. Add a new documentation file as a solution item too: a solution folder
does not pick up files by itself.

The root `global.json` selects stable .NET SDK 10.0 (minimum `10.0.103`, `rollForward: latestFeature`).
CI and publishing install the SDK from this file. Other SDK installations on the machine may provide
older test runtimes. See the [SDK selection policy](policies/build.md#sdk-selection).

## Solution items

The root solution lists the repository-level documents and configuration under `solutionItems`, the
GitHub files and maintenance scripts in matching subfolders, and the documentation under `docs/`. The
list is explicit, not a filesystem glob, so update it when files change. See the
[solution items policy](policies/repository-maintenance.md#solution-items).

## Code signing in local builds

Revit asks for permission to load an unsigned add-in on every start. When a project sets
`SignAddinAssembly=true`, the SDK signs the add-in assembly with a development code signing
certificate, and Revit trusts the publisher instead of the file. It stops asking after a rebuild.

1. `InstallCodeSigningCertificate` creates a self-signed certificate with the subject
   `CN=Revit Add-in Development` in the current user's personal store and trusts it in the `Root` and
   `TrustedPublisher` stores. The private key stays in the current user's certificate store, cannot be
   exported, and never becomes a repository or package file. Each machine creates its own certificate.
2. The `SignAddinAssembly` target signs the assembly after `RepackAddinFiles`, so the signature covers
   the merged assembly, and every rebuild signs again. Only Debug configurations sign: a `Release_*`
   build stays unsigned even with the flag. The task signs through `SignerSign` from `mssign32.dll`
   and creates the certificate through `CertCreateSelfSignCertificate` from `crypt32.dll`, so the build
   needs no PowerShell and no Windows SDK.
3. Without a certificate for the subject, the target writes a warning and the build continues
   unsigned, so a fresh clone and CI need no setup. When the certificate exists but Windows does not
   trust its chain, the assembly is signed and the target warns about the missing trust step. A
   thumbprint named by `CodeSigningCertificateThumbprint` must exist, otherwise the build fails.
4. `RemoveCodeSigningCertificate` removes the certificate from the stores, and the next build leaves
   the add-in unsigned.

The signing code lives in `src/Toolkit.Revit.Sdk/CodeSigning/` and compiles into
`Toolkit.Revit.Sdk.dll`. `Sdk/SignAddinAssembly.targets` is the surface a consuming project sees: the
properties, the targets and the task names. The reference is in
[README.md](../README.md#code-signing-for-local-builds).

## Repository validation

`scripts/Validate-Repository.ps1` checks the required repository documents, their navigation links,
the complete and valid solution items, and the workflow action pins. The
`.github/workflows/repository-policy.yml` workflow runs it, the pending fragment check
(`Update-Changelog.ps1 -Verify`) and the release structure check (`Verify-Release.ps1`) for pushes and
pull requests. See the
[repository maintenance policy](policies/repository-maintenance.md#repository-validation).

## Formatting

The root `.editorconfig` defines the portable formatting baseline. A repository may add stricter C# or
analyzer settings. See the [formatting baseline](policies/repository-maintenance.md#formatting-baseline).

## Continuous integration

`build-and-test` builds the solution in `Release` with `-p:Platform=x64`, warnings as errors and
documentation warnings promoted to errors, then runs the headless tests and uploads the package.
`repository-policy` runs the validator, the pending fragment check and the release structure check.
`publish-nuget` is manual: it refuses a commit without a single stable tag and a matching changelog
section.

## Versioning and release tags

The SDK package uses MinVer 8 with stable tags in the `vMAJOR.MINOR.PATCH` format. The tag without its
`v` prefix is the NuGet package version. The package version is not rewritten per Revit year, unlike
the runtime Revit libraries. `scripts/Verify-Release.ps1 -FromHeadTag` accepts exactly one matching tag
at `HEAD`, and the publish workflow checks the package ID and version before it pushes to NuGet.

The tagged commit must already contain the release section in `CHANGELOG.md`, with an empty
`Unreleased` section above it and no pending fragment. Otherwise the publish workflow stops. See the
[release policy](policies/releases.md) and the [changelog policy](policies/changelog.md#release).
