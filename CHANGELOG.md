# Changelog

All notable changes to this project are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

## [1.3.1] - 2026-12-28

### Changed

- Update the build and test toolchain to .NET SDK 11, Microsoft.Build 18.13.1, PolySharp 1.17.1 and xUnit v3 4.0.4, pinning System.Text.Json 11.0.1 to avoid vulnerable transitive dependencies.

### Fixed

- Remove leftover unmerged dependency assemblies and symbols from the output directory after repacking, so the build output keeps only the merged add-in assembly and the files listed in `RepackBinariesExcludes`.
- Repack the add-in from the fresh unmerged compilation output and pass ILRepack arguments through a response file, so incremental builds and large dependency graphs repack reliably.

## [1.3.0] - 2026-12-07

### Changed

- Sign and install the development certificate through compiled MSBuild tasks built on CryptoAPI instead of PowerShell scripts, so the build works without PowerShell and without the Windows SDK.

### Removed

- The `CodeSigningPowerShell` property is removed; the signing and certificate tasks no longer start PowerShell.

## [1.2.0] - 2026-12-07

### Added

- Sign the add-in assembly with a development code signing certificate when a project enables `SignAddinAssembly`, so Revit loads a Debug build without asking for permission at every start. Release configurations stay unsigned, a machine without the certificate builds with a warning, and the `InstallCodeSigningCertificate` and `RemoveCodeSigningCertificate` targets create and remove the certificate in the current user's stores.

## [1.1.0] - 2026-10-07

### Added

- Support Revit 2027 on `net10.0-windows` (`net48` for 2021–2024, `net8.0-windows` for 2025–2026), with the `IsNet10` property and the `AFTER2027` conditional-compilation constant.
- Validate that the target Revit version encoded in the build configuration name is within 2021–2027 and fail the build otherwise.

### Fixed

- Report configuration names without a version suffix (e.g. plain `Debug`) through the same version validation error instead of failing MSBuild evaluation.

## [1.0.45] - 2026-09-14

### Added

- Validate required repository files, navigation links, and Solution Items in CI.

### Fixed

- Configure the xUnit v3 test project as a Microsoft.Testing.Platform executable, use the current parallelization API, and document intentional MSBuild task packaging.

### Changed

- Update MSBuild dependencies, MinVer, and the test toolchain.
- Run SDK tests through xUnit v3 and Microsoft.Testing.Platform in CI and before publishing.
- Translate API and test documentation comments into English.
- Clean package output before validating and publishing the NuGet package.
- Standardize GitHub Actions workflow filenames and display names by responsibility.
- Establish a shared EditorConfig baseline and use the repository-policy validator as the single structural CI check.
- Complete solution items for repository documents, configuration, workflows and maintenance scripts; document the shared layout.
- Standardize local and CI SDK selection on stable .NET 10.0 through global.json, restrict roll-forward to that major/minor line, and configure setup-dotnet to read the file.
- Show documentation in Visual Studio Solution Explorer under a `docs` solution folder with matching subfolders.
- Move development policies and repository guidance from `AGENTS.md` to `docs/policies/development.md` and `docs/repository.md`; keep required reading links in `AGENTS.md` and add README navigation.
