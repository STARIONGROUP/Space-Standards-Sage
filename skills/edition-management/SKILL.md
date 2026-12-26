---
name: edition-management
description: "See which editions of the engineering standards (ECSS) Standards Sage has installed on this machine, and install one from a file the user downloaded. Use when the user asks which standards or editions are installed, wants to install, update, switch or remove an edition, or when another tool reports that no edition is installed."
---

# Edition management

Standards Sage ships no standards text. The user downloads the standards, accepts their licence, and
installs them on this machine. Every AI client whose server uses the same home folder then answers from the
same editions. An **edition** is one
published export of all standards of a body, named by its date, such as `ecss-2026-02-03`. The tools of
the **standardssage** MCP server are named here without the prefix a client adds.

## What is installed

Call `standardssage_status`. For each edition it gives whether it `isDefault`, the file it came from and
whether that is `verified` (known as published), which artifacts are generated, and in `totals` how many
rows were read and how many records they gave.

## Installing an edition

1. **The file.** For ECSS it is the EARM workbook (`.xlsx`), which the user downloads from
   https://ecss.nl/earm/. Ask for its full path. Do not download it yourself.
2. **The licence.** Ask the user whether they accept the ECSS licence agreement, at
   https://ecss.nl/license-agreement-disclaimer/. Ask at every install, also when they accepted it before,
   and wait for the answer. A request to install is not an acceptance.
3. **The install.** Call `standardssage_install` with `file` and `acceptLicence`. Set `makeDefault` to
   false when the user wants to keep answering from another edition.
4. **The result.** Say which edition it is, whether it is the default, and whether the file was verified.

When the file is not recognised, the error says so: ask the user which edition it is, and give that as
`edition`. Never guess the date.

## Switching and removing

There is no tool for these yet. Give the user the command to run, and ask them to confirm a removal, since
it deletes the edition's files. The server of the local plugin keeps its editions in the checkout it runs
from, so the user runs the command in the root of that checkout:

```sh
dotnet run --project tools/sage-cli/StandardsSage.Tools -p:UseAppHost=false -- list
dotnet run --project tools/sage-cli/StandardsSage.Tools -p:UseAppHost=false -- use --edition ecss-2026-02-03
dotnet run --project tools/sage-cli/StandardsSage.Tools -p:UseAppHost=false -- remove --edition ecss-2025-11-01
```

A `standards-sage` that is installed separately uses another home folder, unless `STANDARDS_SAGE_HOME` is set to
the same one for both. Have the user run `list` first: when it does not show the editions of
`standardssage_status`, it is the wrong folder, and nothing may be removed there.
