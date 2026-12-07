# AGENTS.md

This repository keeps its rules and facts in documents. Do not load them all: the table says what to
read for your change, and each document says what it owns.

| Your change touches | Read first | Then, when the change crosses that area |
| --- | --- | --- |
| Anything | [Development policy](docs/policies/development.md): the asking rule, the stack priority, code basics | The [policy index](docs/policies/README.md): pick the policy that covers the area |
| Project structure, dependencies, technology stack, build, Revit versions | [Repository guide](docs/repository.md) | [Build and toolchain policy](docs/policies/build.md) when the SDK, a project, a package, a Revit version or a warning rule changes |
| A public task type, an MSBuild property or an item | [Documentation policy](docs/policies/documentation.md) | [Release policy](docs/policies/releases.md) when it ships, and the [changelog policy](docs/policies/changelog.md) for its fragment |
| Release, version, NuGet package, `CHANGELOG.md` | [Release policy](docs/policies/releases.md) and [changelog policy](docs/policies/changelog.md) | [Build and toolchain policy](docs/policies/build.md) |
| A pull request | [Pull request policy](docs/policies/pull-requests.md) | [Commit message policy](docs/policies/commits.md) and [branching policy](docs/policies/branching.md) |

## How to load context

- Open sections, not whole files. The [repository guide](docs/repository.md) is a reference for the
  area you touch; you do not need to read it end to end.
- Files under [docs/policies/](docs/policies/) are binding rules. The [policy index](docs/policies/README.md)
  says what each one owns. Read the policy for your area and the
  [development policy](docs/policies/development.md), not all of them.
- `CHANGELOG.md` keeps `## [Unreleased]` empty; a change carries its entry as a fragment in
  `changelog.d/`, which the release preparation composes.
- Do not read `changelog.d/` for context. Open it to add a fragment or to compose the release section.
- Do not read generated or ignored directories for context: `artifacts/`, `bin/`, `obj/`, `.vs/`,
  `.idea/`, `TestResults/`.
- Verify before you finish. [scripts/Validate-Repository.ps1](scripts/Validate-Repository.ps1) checks
  links, anchors, required files, solution items and action pins.
  [scripts/Update-Changelog.ps1](scripts/Update-Changelog.ps1) checks the pending changelog fragments.
  [scripts/Verify-Release.ps1](scripts/Verify-Release.ps1) checks the `CHANGELOG.md` structure.
