# Contributing

Before you change anything, read the [development policy](docs/policies/development.md) and open the
[repository policy index](docs/policies/README.md) for the policy that covers your area. The
[repository guide](docs/repository.md) is a reference: read the section you need, not the whole file.

Create branches as the [branching policy](docs/policies/branching.md) describes. `main` holds the
released state, `dev` integrates the next release, and every change arrives through a short-lived
`feature/`, `fix/`, `chore/`, `release/` or `hotfix/` branch and a pull request. The
[pull request policy](docs/policies/pull-requests.md) says what a pull request contains.

Write commit messages as the [commit message policy](docs/policies/commits.md) describes.

Tests follow the [testing policy](docs/policies/testing.md): `*.Tests` projects run in CI, and MSBuild
and SDK logic is tested on a temporary project instead of an installed Revit.

Keep changes focused. A consumer-visible change brings its changelog entry as one fragment in
`changelog.d/`, in the same branch as the change. Regular development leaves `## [Unreleased]` in
[CHANGELOG.md](CHANGELOG.md) empty; the release section is composed when a release is prepared. See the
[changelog policy](docs/policies/changelog.md).

Before you open a pull request, check the items that apply:

- Decide whether the change needs tests, then add or update them. The development policy holds the
  test approval rule.
- Build the affected projects and Revit configurations, and fix new compiler and analyzer warnings in
  the code you touched.
- Check the supported Revit versions when the change touches the version resolution, the constants,
  the target framework selection or the manifest generation.
- Update the XML documentation and the package [README](README.md) when a public task type, an MSBuild
  property or an item changes.
- Add the changelog fragment when a consumer of the package can observe the change.
- Run the repository checks after you change repository-level files, documentation or the solution:

```powershell
./scripts/Validate-Repository.ps1
./scripts/Update-Changelog.ps1 -Verify
./scripts/Verify-Release.ps1
```

## Before publishing a release

The [release policy](docs/policies/releases.md) defines the release channels, tags and metadata.

- Check the release tag and version against the release commit.
- Compose the new `vMAJOR.MINOR.PATCH` section from the pending fragments and leave `Unreleased`
  empty, as the [changelog policy](docs/policies/changelog.md) describes.
- Confirm that CI passes before you run the publish workflow, then inspect the package on nuget.org
  when it completes.
