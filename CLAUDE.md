# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this repo is

**Standards Sage** helps people apply engineering standards, starting with ECSS, to content of any kind: documents, models, plans. It builds a local knowledge base from the standards a user obtained and serves it to AI clients over MCP (stdio). What it does and why is in [`docs/design.md`](docs/design.md); the order of work is in [`docs/implementation-plan.md`](docs/implementation-plan.md).

The architecture follows [Mycelium Hypha](https://github.com/mycelium-cmbse/mycelium-hypha).

| Project | Folder | Holds | References |
|---|---|---|---|
| `StandardsSage.Knowledge` | `tools/knowledge-gen` | layout, sources, generators, queries | none of the others |
| `StandardsSage.Mcp` | `tools/sage-mcp` | the MCP server and its tools | Knowledge |
| `StandardsSage.Tools` | `tools/sage-cli` | the `standards-sage` command | Knowledge, Mcp |

## Build & test

.NET 10, from the repository root:

```sh
dotnet build standards-sage.slnx
dotnet test standards-sage.slnx
dotnet test standards-sage.slnx --filter "FullyQualifiedName~ProgramTests"   # one fixture or test
```

The skills (`skills/`) and the local plugin (`.claude-plugin/plugin.json`) run in Claude Code from this checkout with `claude --plugin-dir .`, which builds the server into `artifacts/` when it starts. A build that fails, or a running server that holds the files of an older build, keeps it from starting: end the other sessions and start again. It keeps its editions in the checkout, unless `STANDARDS_SAGE_HOME` is set. `PluginTests` checks the tools and arguments the skills name, and `CommandLineTests` the commands.

The repository's own checks, Python 3.12 or later, from the repository root:

```sh
python .github/scripts/check_no_standards_text.py   # standard library only
pytest .github/scripts
ruff check .github/scripts
reuse lint
```

CI (`.github/workflows/build-test-sonar.yml`) runs all of these, and fails when a build or a test changes the working tree. It also has SonarQube Cloud analyse the code and the test coverage, when the run has a `SONAR_TOKEN`. The .NET tools it uses are pinned in `.config/dotnet-tools.json`.

## No standards text in the repository

The standards are copyrighted and may not be redistributed. **Never commit, package or upload their text**: not in a fixture, a test, a document, a comment, an issue or a pull request.

- A fixture is synthetic: a workbook or document the test builds, with invented requirements. Each invented requirement uses a made-up word from `.github/scripts/no_standards_text_exceptions.toml` (`frobnicator`, `gizmo`, `wibble`), which tells the check that it is not real.
- `check_no_standards_text.py` fails on a sentence shaped like a requirement, on known phrases, and on any workbook, Word or PDF file. It is a safety net, not a proof: it does not recognise a heading, a definition or a table.
- A finding is fixed by removing the text. A new exception in the TOML file is for text that is certainly not from a standard, and states its reason.

## Committed vs git-ignored

| Path | |
|---|---|
| `sources/README.md`, `knowledge/README.md`, `knowledge/*.schema.json` | committed |
| `sources/<body>/`, `knowledge/<body>/`, `knowledge/editions.json` | ignored: standards text, and what is installed on this machine |
| `baselines/` | ignored: a project's tailoring, which can be confidential |
| `toolchain/`, `.edition-operation.lock*` | ignored: local state |
| `*.xlsx`, `*.docx`, `*.pdf` | ignored everywhere |

The ignored folders appear in the working tree when the repository root is used as the home folder (`STANDARDS_SAGE_HOME`). Never force-add one.

## Conventions

- **Git workflow:** never work directly on `development` or `main`. Branch `GH<issue-number>` off `development`, and open the pull request back into `development` (see `.github/CONTRIBUTING.md`). Ask before committing or pushing. Commit subject: `[Verb] <summary>; fixes #<n>`.
- **C#:** block-scoped namespaces with `using`s *inside* the namespace, one public type per file, NUnit, the `standards-sage.slnx` solution. Package versions are central, in `Directory.Packages.props`.
- **XML docs:** every member has its documentation written out, also one that implements an interface or overrides a member. No `<inheritdoc/>`: say what this implementation does, where that is more than the interface says.
- **Dependencies and DI:** prefer a maintained NuGet package over hand-rolled infrastructure. Services are registered through `Microsoft.Extensions.DependencyInjection` and resolved rather than constructed; constructors are injectable and free of hidden statics. Anything a caller might want to watch goes through `ILogger`, not `Console`.
- **The CLI generates, the tests verify:** no test writes into `knowledge/` or `sources/`, and a test that changes the working tree is a bug. A test that needs the network is `[Explicit]`, category `Live`, and never runs in CI.
- **Determinism:** generated output is byte-stable: ordinal sorting, LF line endings, and no timestamps, machine paths or culture-sensitive formatting.
- **License header:** every C# and Python file opens with two SPDX comment lines, `SPDX-FileCopyrightText: 2026 Starion Group S.A.` and `SPDX-License-Identifier: Apache-2.0`. Every other file is covered by `REUSE.toml`; a third-party file needs an entry there and in `NOTICE`, and its license text in `LICENSES/`.
- **Python:** standard library only in the checks, ruff-clean, tests beside the script.
- **Prose, comments, XML docs, issues, pull requests and commit messages** use no dash as punctuation, neither the en dash nor the em dash. Use a comma, a colon, parentheses, a semicolon or a full stop. Hyphens in compound words are fine.
