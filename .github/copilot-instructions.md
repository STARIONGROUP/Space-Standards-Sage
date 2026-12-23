# Copilot instructions

Read [`CLAUDE.md`](../CLAUDE.md) in the repository root: it holds the build and test commands, the project structure and the conventions, and applies to every AI assistant. The points that matter most:

- **Never put text of a standard in the repository**, tests and comments included. Invented requirements use a made-up word (`frobnicator`, `gizmo`, `wibble`); CI runs `.github/scripts/check_no_standards_text.py`.
- Build and test with `dotnet build standards-sage.slnx` and `dotnet test standards-sage.slnx`.
- C# has block-scoped namespaces with the `using`s inside, one public type per file, and NUnit tests.
- Every C# and Python file opens with the two SPDX header lines.
- Prose, comments and commit messages use no en or em dash as punctuation.
- Branch `GH<issue-number>` off `development`; commit subject `[Verb] <summary>; fixes #<n>`.
