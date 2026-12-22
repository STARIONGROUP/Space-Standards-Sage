# How to contribute

Thank you for wanting to contribute to Standards Sage. A few guidelines keep contributions easy to review and merge.

## No standards text

The standards that Standards Sage works with are copyrighted and may not be redistributed. **Do not put their text in a commit, an issue or a pull request**, and do not attach a standard, an EARM export or a project baseline. To point at a requirement, cite its standard and number.

A test fixture uses invented requirements, each with a made-up word (`frobnicator`, `gizmo`, `wibble`). CI runs a check that fails on text shaped like a requirement; `.github/scripts/no_standards_text_exceptions.toml` holds the words and the few excepted files.

## Making changes

1. [Fork](https://docs.github.com/en/pull-requests/collaborating-with-pull-requests/working-with-forks/fork-a-repo) the repository and clone your fork.
1. Add the upstream repository: `git remote add upstream https://github.com/STARIONGROUP/Space-Standards-Sage.git`
1. Create a branch named after the issue it addresses, from an up-to-date `development`: `git checkout -b GH<issue-number>`
1. Work on your change, with tests.
1. Bring your branch up to date by rebasing, not merging: `git fetch upstream`, then `git rebase upstream/development`
1. Push the branch and open a pull request into `development`.

Never work on, or send a pull request from, `development` or `main`.

Commit subjects follow `[Verb] <summary>; fixes #<n>`, for example `[Add] import of a project baseline; fixes #12`.

## Building and testing

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download), and Python 3.12 or later for the repository's checks. From the repository root:

```sh
dotnet build standards-sage.slnx
dotnet test standards-sage.slnx

python .github/scripts/check_no_standards_text.py

pip install pytest ruff "reuse[charset-normalizer]"
pytest .github/scripts
ruff check .github/scripts
reuse lint
```

A normal test run never reaches the network and leaves the working tree clean.

## Style guidelines

- **C#:** block-scoped namespaces with `using`s inside the namespace, one public type per file, NUnit tests.
- **License header:** every C# and Python file opens with two SPDX comment lines, `SPDX-FileCopyrightText: 2026 Starion Group S.A.` and `SPDX-License-Identifier: Apache-2.0`. The root `.editorconfig` makes Visual Studio and Rider write it into new C# files. A file that cannot carry a header is covered by `REUSE.toml`; a third-party file needs an entry there with its upstream copyright and license, the license text in `LICENSES/`, and an entry in `NOTICE`.
- **Python:** ruff-clean, standard library only.
- **Generated files** are byte-stable: ordinal sorting, LF line endings, and no timestamps, machine paths or culture-sensitive formatting.
- **Prose and docs** use no dash as punctuation, neither the en dash nor the em dash. Hyphens in compound words stay.
