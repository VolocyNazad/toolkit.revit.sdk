# Commit message policy

Paths mentioned in this policy are relative to the repository root unless a Markdown link specifies otherwise.

Read when: writing a commit message.

Every commit message follows [Conventional Commits](https://www.conventionalcommits.org/en/v1.0.0/):
`<type>(<scope>): <description>`. People and tooling read the message: the type tells a reader what
changed and how it affects a consumer of the release. The format is a convention, not an automated
input: the version comes from the tag, and someone composes the changelog section by hand.

## Types

| Type | Use for |
| --- | --- |
| `feat` | New behaviour visible to a consumer of the library or add-in. |
| `fix` | A defect fix. |
| `docs` | Documentation only. |
| `style` | Formatting, whitespace, unused usings: no change in behaviour. |
| `refactor` | Code reshaped without new behaviour and without a defect fix. |
| `perf` | A change that makes the code faster or lighter. |
| `test` | Adding or updating tests. |
| `build` | Build system, dependencies, package versions. |
| `ci` | Continuous integration and delivery configuration. |
| `chore` | Routine work outside source and tests: configs, ignore files, release scripts. |
| `revert` | Rolling back an earlier commit. |

## Rules

- `<scope>` is optional, but use it when it clarifies what changed. Keep it lowercase kebab-case
  (`feat(manifest): ...`, `fix(list): ...`).
- Write the description in the imperative mood, lowercase, without a trailing period:
  `fix(list): keep the selected row after a refresh`.
- Keep the subject within 72 characters and put the reasoning in the body.
- Mark a breaking change with `!` after the type or the scope, and describe it in a
  `BREAKING CHANGE:` footer.
- Write messages in English.
- A revert names the commit it reverts and puts the hash in the body:
  `revert: keep the selected row after a refresh`.
- GitHub creates merge commits itself; no rule applies to them and you do not rewrite them.
- Keep one logical change per commit. Do not mix a refactor with a behaviour change.

## Examples

```
feat(manifest): read the vendor from the .addin file
fix(list): keep the selected row after a refresh
docs(policy): describe the release changelog
refactor(launcher): move the splitter handler into the observable block
feat(sdk)!: drop the Revit 2021 target

BREAKING CHANGE: the SDK no longer builds for Revit 2021.
```

The changelog rules are in the [changelog policy](changelog.md). Tests and the build are in the
[development policy](development.md), and branches and merge rules in the
[branching policy](branching.md).
