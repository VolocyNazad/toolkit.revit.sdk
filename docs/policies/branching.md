# Branching policy

Paths mentioned in this policy are relative to the repository root unless a Markdown link specifies otherwise.

Read when: creating a branch, choosing its base branch or merging.

The repository follows [Git Flow](https://nvie.com/posts/a-successful-git-branching-model/). `main`
always shows a released state, `dev` collects the changes for the next release, and every other branch
is short-lived. Branch names, base branches and merge targets are a contract: the publish workflows,
the tag-based versioning and the changelog policy depend on them.

Where a repository still calls its main branch `master`, read `main` as that branch. The integration
branch is always `dev`.

## Branches

| Branch | Created from | Merged into | Lifetime | Purpose |
| --- | --- | --- | --- | --- |
| `main` | - | - | permanent | Released state; every commit is a release and carries a version tag. |
| `dev` | `main` | - | permanent | Integration branch: the state of the next release. |
| `feature/<ticket>-<slug>` | `dev` | `dev` | days | New behaviour. |
| `fix/<ticket>-<slug>` | `dev` | `dev` | days | Defect that is not urgent in production. |
| `chore/<slug>` | `dev` | `dev` | days | Repository maintenance: ignore files, tooling, scripts and configuration. |
| `release/<version>` | `dev` | `main` and `dev` | hours | Release preparation: changelog, final fixes. |
| `hotfix/<version>` | `main` | `main` and `dev` | hours | Urgent production defect. |

`<ticket>` is the issue number when the repository has an issue tracker, and is omitted otherwise.
`<slug>` is a short lowercase kebab-case description, for example
`feature/123-addin-manifest-description` or `fix/207-define-constant-boundary`. A `chore/` branch has
no ticket, so its name is only `chore/<slug>`, such as `chore/policy-profile-alignment`. Do not use
other prefixes (`bugfix/`, `topic/`, `wip/`): review and tooling expect the kinds above.

A documentation-only change (`README.md`, a policy or guide under `docs/`, a workflow or a script) is
repository maintenance. It uses a `chore/<slug>` branch, targets `dev`, and its commits use the `docs`
type ([commit message policy](commits.md)). There is no separate `docs/` branch prefix.

`main` and `dev` are permanent. Delete every other branch after the merge, locally and on the remote.

## Rules

- Never commit to `main` or `dev` directly. Both branches are protected: a change arrives only through
  a pull request that passes review and CI.
- Merge with a merge commit (`--no-ff`), not with squash or rebase. The merge commit keeps the branch
  as one unit, so `git revert -m 1 <merge>` reverts the whole change. In the GitHub interface choose
  **Create a merge commit**.
- Keep one topic per branch. Split a branch that grows into a second unrelated change before review.
- Update a branch by merging its target branch into it. Do not rebase a branch that has been pushed and
  reviewed, and never force-push `main` or `dev`.
- Commit messages follow Conventional Commits, as the [commit message policy](commits.md) describes.
- `dev` stays buildable. Fix or revert a change that breaks the build or the tests immediately, not at
  the end of the release.
- Add the changelog fragment under `changelog.d/` in the same branch as the change, as the
  [changelog policy](changelog.md) requires.

## Feature and fix branches

```powershell
git switch dev
git pull --ff-only
git switch -c feature/123-addin-manifest-description
# work and commit
git push -u origin feature/123-addin-manifest-description
```

Open a pull request into `dev` and merge it with a merge commit. Then delete the branch:

```powershell
git branch -d feature/123-addin-manifest-description
git push origin --delete feature/123-addin-manifest-description
```

`fix/` branches work the same way and differ only in intent. `chore/` branches use the same flow for
repository maintenance; the commit type is `chore` or `docs`, as the
[commit message policy](commits.md) defines.

## Release branches

A release branch starts when `dev` holds everything that should ship.

1. Create `release/<version>` from `dev`.
2. Prepare the release there: compose the changelog section and commit it, as the
   [changelog policy](changelog.md) describes. Only fixes belong here; new features wait for the next
   release.
3. Open a pull request into `main` and merge it with a merge commit.
4. Tag the merge commit on `main` with the release version and push the tag. The publish workflow needs
   exactly one stable tag on the selected commit and refuses to run without it; use the tag format the
   repository already uses.
5. Merge `release/<version>` back into `dev`, so the release fixes are not lost, then delete the
   branch.

## Hotfix branches

A hotfix is the only way to change `main` outside a release. The branch lives minutes, but it keeps the
fix traceable, revertable and present in the next release.

1. Create `hotfix/<version>` from `main`.
2. Fix the defect and compose the changelog entry.
3. Open a pull request into `main`, merge it, tag the merge commit and publish.
4. Merge the branch into `dev` as well. Without this step the next release silently drops the fix, or
   brings the defect back when `dev` is merged into `main`.
5. Delete the branch.

If a release branch is still open, merge the hotfix into it instead of `dev`; the fix reaches `dev`
when the release is finished.

## Protected branches

`main` and `dev` are protected in the repository settings:

- no direct pushes, no force-push, no deletion;
- a pull request with at least one approval is required;
- the `build-and-test` and `repository-policy` workflows must pass;
- only maintainers merge into `main`.

A release or hotfix pull request needs the same checks but may use a single reviewer, so the urgent
path stays short.

## Adopting the policy

A repository that has only `main` creates its integration branch once:

```powershell
git switch main
git pull --ff-only
git switch -c dev
git push -u origin dev
```

Then protect both branches as described above.
