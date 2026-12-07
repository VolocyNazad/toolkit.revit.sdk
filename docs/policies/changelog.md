# Changelog policy

Paths mentioned in this policy are relative to the repository root unless a Markdown link specifies otherwise.

Read when: adding a changelog entry, composing the release section or finalizing a release.

`CHANGELOG.md` follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/): the newest release
comes first, `## [Unreleased]` stays on top, and every release has one
`## [VERSION] - YYYY-MM-DD` section. Empty category headings under `Unreleased` are allowed.

## Fragments

A change brings its entry as one fragment file in `changelog.d/`, committed in the same branch as the
change. Two parallel changes never edit the same lines, so they cannot lose each other's entry or
conflict over `CHANGELOG.md`.

- The subdirectory is the category: `added/`, `changed/`, `deprecated/`, `removed/`, `fixed/` or
  `security`, which match the `CHANGELOG.md` headings.
- The file name is a lowercase kebab-case slug that describes the change, such as
  `addin-manifest-description.md`. Do not use the ticket or pull request number: it does not exist yet
  when you write the fragment.
- The file holds one line with the entry text. Do not add the `- ` marker or a heading; the composer
  adds both. A change that spans several files is still one fragment. A change with two unrelated
  outcomes has two fragments, one per category.
- No file lives outside a category directory.
- Repository documentation (`README.md`, the policies and guides under `docs/`, the workflows and the
  scripts) brings no fragment: it does not change what a consumer of the package observes. A product
  change still brings its own fragment when its documentation changes with it.

One fragment per change. Write for the consumer of the release, keep what a consumer can observe, and
leave out fixes for behaviour that was never released. Regular development leaves `CHANGELOG.md` and
`## [Unreleased]` untouched.

## Tool

`./scripts/Update-Changelog.ps1` keeps the fragments valid and turns them into a release section.

| Command | Does |
| --- | --- |
| `./scripts/Update-Changelog.ps1 -Verify` | checks the category directories, the file names and the content; writes nothing |
| `./scripts/Update-Changelog.ps1 -Compose` | writes the fragments into `## [Unreleased]` under their category headings, in category order and then file-name order; refuses when `Unreleased` already has an entry |
| `./scripts/Update-Changelog.ps1 -Finalize VERSION [-Date YYYY-MM-DD]` | turns the composed entries into `## [VERSION] - YYYY-MM-DD`, leaves a new empty `## [Unreleased]` above it and deletes the fragments |

`VERSION` is the release version without the tag's `v` prefix: `-Finalize 1.2.0` for the tag
`v1.2.0`.

Composing and editing are two steps. After `-Compose`, a human reads the collected text as one story:
merge related entries, drop what a consumer cannot observe and fix the wording. A fix that lands after
the compose step goes into the composed section by hand; the fragments are the input, not a second
source of truth.

## Release

Before you create a release tag:

1. Compose the fragments on the release branch with `./scripts/Update-Changelog.ps1 -Compose` and edit
   the collected entries under `## [Unreleased]`. Commit the composed entries.
2. Close the section with `./scripts/Update-Changelog.ps1 -Finalize VERSION`, where `VERSION` is the tag
   without its `v`, and commit the result together with the deleted fragments.
3. Check that `## [Unreleased]` is empty and `changelog.d/` holds no fragment, then create the tag on
   that commit. The changelog at the tagged commit then names the released version and carries no
   unreleased entries.

Delete the fragments on the release or hotfix branch; merging that branch back into `dev` carries the
deletion. A fragment created on `dev` after the release branch was cut is not in the release branch and
survives that merge: it belongs to the next release.

`./scripts/Verify-Release.ps1` enforces the structure. `repository-policy` runs its structural checks
on every push and pull request, and `publish-nuget.yml` runs its tag checks before building. Both stop
when a release heading has no valid date, when versions are duplicated or out of order, or when the
changelog has no section for the tagged version; the tag check also stops on a non-empty
`## [Unreleased]`. The structural check accepts composed entries only on a `release/` or `hotfix/`
branch, through `-AllowUnreleased`; `main` and `dev` always carry an empty `Unreleased`.

Tests, the build and the message format are in the [testing policy](testing.md),
[build and toolchain policy](build.md) and [commit message policy](commits.md). Release branches and
tags are in the [branching policy](branching.md), and the publishing steps in the
[release policy](releases.md).

The rest of the contributor workflow is defined by the [development policy](development.md).
