---
name: edition-management
description: "See which editions of the engineering standards (ECSS) Standards Sage has installed on this machine, find out whether ECSS offers a newer one, download and install one, switch between them, remove one, or see which standards differ between two. Use when the user asks which standards or editions are installed, wants to install, download, update, switch, compare or remove an edition, or when another tool reports that no edition is installed."
---

# Edition management

Standards Sage ships no standards text. The user accepts the licence of the standards, and installs them on
this machine, from the website of ECSS or from a file. Every AI client whose server uses the same home folder then answers from the
same editions. An **edition** is one
published export of all standards of a body, named by its date, such as `ecss-2026-02-03`. The tools of
the **standardssage** MCP server are named here without the prefix a client adds.

## What is installed

Call `standardssage_status`. For each edition it gives whether it `isDefault`, the file it came from and
whether that is `verified` (known as published), which artifacts are generated, and in `totals` how many
rows were read and how many records they gave.

## What is offered

When the user asks for updates, or which editions there are, call `standardssage_editions`. It asks the website of
ECSS, so not for any other question.

- `newer` is the newest edition offered, when it is newer than every installed one. Name it, and offer to install it.
- `offered` lists the editions. One that is not `verified` came out after this version of Standards Sage, which
  cannot tell whether its file is the published one. Say so before the user installs it.
- With `warnings` the website could not be read or understood. Say that there can be newer editions, and give the
  user https://ecss.nl/earm/ to look at.

## Installing an edition

1. **The edition.** Without a file, the edition is downloaded from ecss.nl: the newest one that can be verified, or
   the one the user names. Without access to the internet, or when a download fails, the user downloads the EARM
   workbook (`.xlsx`) from https://ecss.nl/earm/ with a browser: ask for its full path.
2. **The licence.** Ask the user whether they accept the ECSS licence agreement, at
   https://ecss.nl/license-agreement-disclaimer/. Ask at every install, also when they accepted it before,
   and wait for the answer. A request to install is not an acceptance.
3. **The install.** Call `standardssage_install` with `acceptLicence`, and with `edition` for another than the newest
   one or `file` for a file. Set `makeDefault` to false when the user wants to keep answering from another edition.
4. **The result.** Say which edition it is, whether it is the default, and whether the file was verified.

When the file is not recognised, the error says so: ask the user which edition it is, and give that as
`edition`. Never guess the date.

## Several editions

Editions stand side by side, and each answers when a tool is given its `edition`. Keep an older one when a
project still works to it.

- **Another default.** When the user asks to switch, call `standardssage_use` with `edition`. It changes the
  answers of every client that uses the same home folder. For one question, give that tool the `edition` instead.
- **What differs.** Call `standardssage_compare` with `fromEdition`, the older one, and `edition` when the newer
  one is not the default. It gives the standards that were `added`, `removed` or superseded, and those whose
  `requirements` differ, without text. A new revision is usually what matters: offer to compare it with the one
  before, which the `requirement-lookup` skill explains.
- **Removing one.** First say which edition it is and that its files are deleted without a way back, and wait for
  the user to confirm. Then call `standardssage_remove` with `edition`. It refuses the default edition while there
  are others. Give `force` only when it is the last one and the user knows that nothing can answer after that.

## Adding the Word files

The titles of clauses, the tables and the definitions come from the Word files of the standards. There is no
tool to import them: give the user the command to run. With the option `--accept-licence` they say that they accept
the licence, so tell them that. The server of the local plugin keeps its editions in the checkout it runs from, so
they run it in the root of that checkout:

```sh
dotnet run --project tools/sage-cli/StandardsSage.Tools -p:UseAppHost=false -- list
dotnet run --project tools/sage-cli/StandardsSage.Tools -p:UseAppHost=false -- import-word --file standards.zip --edition ecss-2026-02-03 --accept-licence
```

A `standards-sage` that is installed separately uses another home folder, unless `STANDARDS_SAGE_HOME` is set to
the same one for both. Have the user run `list` first: when it does not show the editions of
`standardssage_status`, it is the wrong folder.
