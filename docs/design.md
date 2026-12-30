# Standards Sage: design

This design describes the architecture of Standards Sage. It follows Mycelium Hypha (`mycelium-hypha`) closely and uses the same technology stack. The work is ordered in [implementation-plan.md](implementation-plan.md).

## 1. Goals and boundaries

Sage helps engineers use engineering standards and apply them to their own content, with cited answers from a knowledge base built on the user's own machine, to any AI client over MCP on standard input and output. It starts with the space domain and ECSS, and leaves room for NASA, CCSDS and standards of other domains, preferably ones that are free to obtain.

In scope:

1. **Support a conformance review** of content, a document or an MBSE model of any kind, against the requirements of a standard: Sage supplies the complete checklist and checks the finished review; the AI client reads the content and judges (section 7).
2. **Look up** a requirement by standard, issue, revision and number, with its exact text.
3. **Search** by topic, filtered by standard, branch, discipline, kind or status.
4. **Tailor a standard to a project**: start from reusable profiles, such as one for a kind of product or a project phase, settle what they leave open, check the result and export it (section 6.7); and answer from a project's own tailored baseline whether a requirement applies (section 6.3).
5. **Compare** two revisions of a standard, or the same revision in two editions.

Out of scope, by design:

- **Rules and reading the model or document.** Sage has no rule engine and never opens the thing under review. The AI client reads it and judges it against the requirements Sage supplies, as it does with Hypha for validation. Section 7 gives the reasons.
- **Distributing standards text.** No ECSS text and no ready-made index is committed, packaged or uploaded by the project.
- **Explaining in plain language** is the AI client's job. Sage keeps quoted text and everything else in separate fields, so the client can keep them apart in its answer.

## 2. Technology stack: the same as Hypha

| Concern | Choice | Same as Hypha |
|---|---|---|
| Language and runtime | C#, `net10.0`, nullable enabled | Yes |
| Solution | `standards-sage.slnx`, central package versions in `Directory.Packages.props` | Yes |
| Tests | NUnit, Moq, coverlet | Yes |
| Command line | System.CommandLine, Spectre.Console for progress | Yes |
| Logging | `ILogger`, Serilog console sink on standard error | Yes |
| Composition | Microsoft.Extensions.DependencyInjection, options on one options class | Yes |
| MCP server | `ModelContextProtocol` SDK, stdio transport | Yes |
| JSON | System.Text.Json with a source-generated `JsonSerializerContext` per artifact | Yes |
| HTTP | Microsoft.Extensions.Http.Resilience | Yes |
| Launcher | NativeAOT, no project references, committed per platform in `bin/` | Yes |
| VS Code extension | TypeScript, registers the bundled CLI as an MCP server for Copilot | Yes |
| PDF text (only if a body that publishes PDFs is added; not planned) | Python `spec-extract` run through a provisioned `uv` | Yes |
| Excel and Word input | `DocumentFormat.OpenXml` (MIT, Microsoft) | **New** |
| Word stems for the search | `libstemmer.net` (MIT), the Snowball stemmer | **New** |
| Word files in the older `.doc` format | `Quillwright.Doc` (Apache-2.0), which converts them to `.docx` | **New** |
| Container of a `.doc` file, to repair symbols before the conversion | `OpenMcdf` (MPL-2.0), unchanged | **New** |

Those are the only new dependencies. `DocumentFormat.OpenXml` reads both the EARM workbook and the Word versions of the standards, so one library covers both ECSS sources.

Hypha's conventions carry over unchanged: block-scoped namespaces with `using` inside, one public type per file, SPDX headers and REUSE, deterministic output, no dashes as punctuation in prose, and the `GH<issue>` branch workflow into `development`.

## 3. Architecture

```
            tools: standards-sage (CLI, MCP server, knowledge generation)
           /                                                  \
 plugin: downloads it on first start            extension: bundles it in its VSIX
 (launcher, skills, manifests)                  (registers it for Copilot)
           \                                                  /
     one shared STANDARDS_SAGE_HOME: an edition installed once answers in every client
```

### 3.1 Repository layout

```
standards-sage/
├── manifest.source.json   the one source of every client manifest below
├── plugin.json, mcp.json, gemini-extension.json     rendered from it, for Agent Plugins and Gemini CLI
├── .claude-plugin/        plugin.json and marketplace.json, rendered from it, for Claude Code
├── packaging/mcpb/        manifest.json, rendered from it, for the Claude Desktop bundle
├── bin/                   the launcher, committed:
│   ├── standards-sage-launch.exe      Windows
│   ├── standards-sage-launch          dispatch script that starts the binary of the platform
│   ├── <rid>/standards-sage-launch    linux-x64, linux-arm64, osx-x64, osx-arm64
│   └── standards-sage-launch.json     version and SHA-256 pins of the tools it downloads
├── skills/<name>/SKILL.md requirement-lookup, conformance-review, tailoring, edition-management
├── commands/overview.md   a slash command that explains the plugin
├── knowledge/             README and JSON schemas; everything per edition is git-ignored
├── sources/               README; everything per edition is git-ignored
├── extensions/vscode/     the Copilot extension
├── docs/                  this design, the plan (with the EARM structure as its appendix), the trial write-ups,
│                          other-clients.md, security-profile/
├── .github/
│   ├── workflows/         build-test-sonar, release, launcher-binaries, desktop-bundle, first-start, publish-vscode
│   └── scripts/           CI checks in Python with their tests, among them the no-standards-text check
├── standards-sage.slnx, Directory.Packages.props, NuGet.config, .editorconfig, .gitattributes, .gitignore
├── LICENSE, LICENSES/, NOTICE, REUSE.toml
├── README.md, CLAUDE.md, CHANGELOG.md, RELEASING.md, CITATION.cff, CODE_OF_CONDUCT.md
└── tools/
    ├── README.md
    ├── sage-cli/          StandardsSage.Tools: the `standards-sage` command (+ StandardsSage.Tools.Tests, README)
    ├── sage-mcp/          StandardsSage.Mcp: the MCP server `standards-sage serve` hosts (+ tests)
    ├── knowledge-gen/     StandardsSage.Knowledge: layout, sources, generators, query (+ tests)
    ├── sage-launcher/     StandardsSage.Launcher: NativeAOT launcher (+ tests, README)
    └── spec-extract/      Python PDF extraction, added only when a PDF source needs it
```

The layout is Hypha's, folder for folder, without `tools/metamodel-gen` (section 3.2). Git-ignored in the repository root, because the root can serve as the home folder during development: `/sources/*/`, `/knowledge/*/`, `/knowledge/editions.json`, `/baselines/`, `/profiles/`, `/toolchain/` and the operation lock files. `*.xlsx`, `*.docx` and `*.pdf` are ignored everywhere, as a second guard against committing a standard or a project baseline.

### 3.2 Projects and dependency direction

| Project | Role | References |
|---|---|---|
| `StandardsSage.Knowledge` | Layout and manifests, source catalog and fetching, readers, generators, query API, baselines and profiles | none in the repository |
| `StandardsSage.Mcp` | Tools, instructions, resources and prompts over `StandardsSage.Knowledge.Query` | `StandardsSage.Knowledge` |
| `StandardsSage.Tools` | The `standards-sage` command; composes the services in one place; hosts `standards-sage serve` | both |
| `StandardsSage.Launcher` | Provisions the pinned `standards-sage` into `STANDARDS_SAGE_HOME` and hands the client over to it | none (NativeAOT) |

There is no counterpart of `Hypha.Knowledge.Metamodel`: Sage has no uml4net or Handlebars, so one knowledge library is enough. If a heavy dependency arrives later, it gets its own project that references `StandardsSage.Knowledge`, never the reverse.

### 3.3 What is reused from Hypha

Copy first; extract a shared library only once Sage works.

| Reuse | Hypha source | Change |
|---|---|---|
| Mostly as is | `Hypha.Launcher` (bootstrap server, provisioning, fallback server) | rename, `STANDARDS_SAGE_HOME`, `STANDARDS_SAGE_BIN`, `standardssage_status` |
| Mostly as is | `ReaderSafeFile`, `HyphaHome`, `ReleaseOperationLock`, `KnowledgeProgress`, `DocumentCache` | rename |
| Mostly as is | CLI skeleton: `Program`, `GlobalOptions`, `JsonOutput`, `ProgressDisplay`, `ServeCommand` | rename, new verbs |
| Mostly as is | MCP plumbing: `Answer`, `ToolRefusals`, `ProgressForwarder`, `ServiceCollectionExtensions` | rename |
| Mostly as is | `manifest.source.json` rendering and `PackageManifestTests`, the workflows, REUSE setup, the VS Code extension | rename, new identifiers |
| As a pattern | `IKnowledgeGenerator` and `KnowledgeBuilder`, `QueryResult<T>` with `Grounding`, version manifest, install / use / remove operations, `hypha://` addresses, the citation skill | new content |
| Not at all | Metamodel, grammar, keyword, model library and API generators; migration of legacy installs | |

### 3.4 Names

"Sage" alone is a family name, not a product name: UmlSage is a sibling, and `sage` is also the command of a mathematics system. The product is therefore **Standards Sage**, with the short handle **`standardssage`**. Neither says "space", so standards of other bodies and other domains can be added later without renaming anything.

| Thing | Name | Why |
|---|---|---|
| Plugin name, MCP server name | `standardssage` | A client builds each tool name from the plugin name, the server name and the tool name, so both stay short |
| MCP tool prefix | `standardssage_` | Tells the tools apart in a client that shows bare tool names |
| Address scheme | `standardssage://` | |
| Repository, solution | `standards-sage` | |
| NuGet package | `StandardsSage.Tools` | NuGet identifiers follow the namespace, in Pascal case, as `Hypha.Tools` does |
| Namespaces and assemblies | `StandardsSage.Knowledge`, `.Mcp`, `.Tools`, `.Launcher` | |
| Command | `standards-sage` | Lower case with hyphens, the convention for a command on every platform; Linux is case-sensitive |
| Launcher | `standards-sage-launch` | |
| Home folder and its variable | `standards-sage` in the per-user application data folder; `STANDARDS_SAGE_HOME` | Machine-wide, so it must not collide |
| Variable naming another executable | `STANDARDS_SAGE_BIN` | |
| In prose | Sage | Within these documents only |

**Tool names are kept short.** In Claude Code a tool appears as `mcp__plugin_standardssage_standardssage__<tool>`, which is 41 characters before the tool's own name, and several clients limit the full name to 64 characters or fewer. Each tool is therefore `standardssage_` plus one word of at most nine letters (`standardssage_checklist`), in the manner of `hypha_spec` and `hypha_search`. The longest, `standardssage_checklist`, then comes to exactly 64 in Claude Code, whose own limit is 128, and to 41 in Gemini CLI, whose limit is 63. The rule kept is the stricter one: no tool name, with the Claude Code prefix, exceeds 64 characters. The server name holds no underscore, which Gemini CLI asks for. The check and its sources are in step 0.4 of the implementation plan.

Type names inside the namespaces keep the short form (`ISageQuery`, `SageAddress`), since the namespace already qualifies them.

## 4. Sources and editions

### 4.1 The edition is the version axis

Hypha's axis is a release tag (`2026-05`). Sage's is an **edition**: one published snapshot of one standardisation body's corpus. For ECSS that is one EARM export, which holds every ECSS standard, active and superseded, in one workbook.

- Edition identifier: `<body>-<date>`, such as `ecss-2026-02-03` for the EARM export of the DOORS database v1.0 dated 3 February 2026.
- Several editions can be installed side by side. There is one default **per body**.
- A standard's own issue, revision and corrigendum (`ECSS-E-ST-10-02C Rev.1`, `ECSS-Q-ST-70-38C Rev.1 Corr.1`) live inside an edition. Comparing revisions therefore usually needs one edition, and comparing how a text changed between exports needs two (section 6.4).

**Which edition answers.** With more than one body installed, a call is resolved like this:

- A call that names a standard takes the body from the standard's identifier (`ECSS-…`, `NASA-STD-…`). Each source declares the identifier patterns it owns, so adding a body adds its pattern and nothing else. It answers from that body's default edition.
- A call that names no standard (search, finding standards by topic) covers the default edition of every installed body. The result is grouped by body, each group ranked on its own and naming its edition: scores from two indexes are not comparable, so the groups are not merged into one list. An optional `body` argument narrows the call to one.
- An `edition` argument overrides the default of that edition's body only.
- An identifier that no installed source claims gives no value and names the installed bodies.

### 4.2 Sources behind an interface

```csharp
public interface IStandardsSource
{
    string Body { get; }                                        // "ecss"
    string Copyright { get; }                                   // the notice that goes with every text
    bool Owns(string standardIdentifier);                       // "ECSS-E-ST-10-02" is one of mine
    Task<EditionOffers> DiscoverAsync(...);                     // what is offered upstream, and why that can be incomplete
    Task<InstalledEdition> FetchAsync(FetchRequest request, ...);    // into sources/<body>/<edition>/
    Task<InstalledEdition> ImportAsync(ImportRequest request, ...);  // a copy the user supplies
}
```

Registered as a collection, like Hypha's generators, so adding NASA or CCSDS adds a source and its readers without touching the CLI or the MCP tools.

**ECSS, first source: the EARM.** Facts checked on ecss.nl on 19 December 2026:

- The EARM is an Excel workbook exported from the ECSS DOORS database, holding all requirements, recommendations and permissions of every standard, active and superseded. It has no figures or tables.
- The current file is `EARM_ECSS_export(DOORS-v1.0_3Feb2026).xlsx`, a direct public link under `ecss.nl/wp-content/uploads/`. Older exports are listed on the same page.
- No login is needed. The page states that downloading means accepting the ECSS licence agreement.

The workbook itself was inspected on 21 December 2026; the full findings are in the appendix of the [implementation plan](implementation-plan.md). What shapes the design:

- **Two data sheets with the same twelve columns**, one for current and one for superseded standards, with the header on the second row. The export of 3 February 2026 has 31,912 rows for 140 current standards and 19,348 rows for 77 superseded revisions. No standard is in both. The names of the sheets differ per export, and the export of February 2023 has one data sheet for both, so a data sheet is recognised by its header, and a standard's status is read from the row ("DOORS Project").
- **Per row:** the standard with its revision and corrigendum, the requirement number, the type (requirement, recommendation or permission), ECSS's own identifier (the IE PUID), a change status, the text, and the notes in a column of their own.
- **Annexes are included**, also those that define the content of deliverable documents, and the rows are in document order. A checklist and a document review therefore need nothing but the EARM.
- **Deleted requirements are present as placeholders.**
- **The last three columns are empty tailoring columns** (applicability, modified or new requirement, justification): the EARM is itself the template a project tailors (section 6.3).
- **Not in it:** titles of standards and clauses, definitions, tables and figures, and any document that is not a standard or an adoption notice (handbooks and technical memoranda, ECSS-E-TM-10-25 among them).
- **It is not clean.** A requirement number is not always unique within a standard, some rows have no number or no text, one standard's rows appear twice, and the text holds invisible characters. Section 5.2 says how each is handled, and section 5.3 how the generator accounts for every row.
- **Older exports.** Those of November 2025, December 2024 and February 2023 have the same columns and can be read. Any other export is installed only when the reader's check of sheets and headers passes; otherwise the import is refused with a message that says why.

Discovery has no API to ask, unlike GitHub. `EcssCatalog` therefore carries the known editions (URL and SHA-256) in code, and `DiscoverAsync` also reads the EARM page for links newer than the catalog. A newer link is offered as unverified, since there is no pinned hash for it. `standards-sage import` always works without the network, for a locked-down machine or a copy the user already has.

- **The date comes from the file name**, since the page gives no other. Names such as `Dec2024` have no day: that edition is of the first of the month. A link whose name has no date is not offered.
- **A page that cannot be read is no failure.** The known editions are still offered, with a warning that there can be newer ones. The same holds when the page lists no export that is recognised.
- **What is downloaded:** without a name, the newest known edition, so what comes in can be verified; a newer one has to be named. A known edition with another hash is refused. An unknown one is installed when the reader accepts it, and is recorded as not verified.
- **Only links to `ecss.nl` over HTTPS** are followed from the page, and a redirect to another site is refused.
- **What is not offered but can be newer is told.** A warning gives the address of a link that looks like an export, but has another site, another kind of name, no date, or a date in the month of the newest known edition. It is never downloaded.

**ECSS, second source: the Word versions**, for the titles, tables, figures and definitions the EARM leaves out. They are read with the same OpenXml library into files of their own, and tied to the requirement records by the source identifier when the file prints it, and otherwise by the text and the order, which are the same in both. The requirement number is of no use for that: Word counts it while it shows the document. The same holds for the number of a clause, so Sage counts the headings as Word does and checks each number with the requirements below the heading. A title whose number stays uncertain is left out. About half of the current standards are published only in the older `.doc` format; `standards-sage import-word` converts those on the way in. It takes one file or the package of ECSS, and `word-report.json` says which requirements were not found, which clauses have no title, and which requirements lack a symbol that the Word file has.

**Other bodies are not planned for now.** The interface keeps room for them. NASA and CCSDS both publish PDFs, so they would reuse Hypha's `spec-extract` chain through `uv`. Their documents are clause-based rather than requirement-based; section 5 allows for that.

### 4.3 Licence acceptance before any download

The ECSS licence text says that no ECSS document may be reproduced without ESA's consent, and that this consent is granted to ECSS members, their contractors and subcontractors. Sage therefore:

- refuses to fetch or import an ECSS edition until the user has confirmed the licence (`--accept-licence` on the CLI, an `acceptLicence` argument the MCP tool requires and the skill tells the client to ask the user for). The licence binds the use of the text, not the download, so a copy the user supplies needs the same confirmation. The acceptance is recorded in the edition manifest with its date;
- never commits, packages or uploads standards text. A script in CI fails the build when text of a real standard is found in the repository (in a fixture, a test or a document), by looking for requirement-shaped sentences and known phrases, with a short list of allowed exceptions;
- acknowledges ECSS copyright in every answer that carries text (section 8).

## 5. Knowledge base

### 5.1 Layout

Everything per edition is git-ignored and lives in `STANDARDS_SAGE_HOME` (the per-user application data folder `standards-sage`, unless `STANDARDS_SAGE_HOME` or `--repository-root` says otherwise), resolved as Hypha does.

```
STANDARDS_SAGE_HOME/
├── bin/<version>/<rid>/standards-sage            the provisioned CLI
├── sources/ecss/ecss-2026-02-03/       the EARM workbook and the Word files
├── knowledge/
│   ├── editions.json                   installed editions, default per body, licence acceptance
│   └── ecss/ecss-2026-02-03/
│       ├── standards.json              every standard: id, issue, revision, corrigendum, title, branch, discipline, status, supersededBy, counts
│       ├── generation-report.json      rows read, records written, rows merged or flagged, per standard (section 5.3)
│       ├── standards/<designation>/requirements.json    one folder per revision, such as ECSS-E-ST-10-02C-Rev.1
│       ├── standards/<designation>/definitions.json     from the Word file
│       ├── standards/<designation>/tables.json          from the Word file
│       ├── standards/<designation>/index.md
│       ├── word-report.json            how well the Word files fit the requirements (section 5.3)
│       └── search-index.json           tokenised text index (section 6.2)
├── baselines/<project>/baseline.json   project tailoring, imported or made here (sections 6.3 and 6.7)
├── profiles/<name>/profile.json        reusable tailoring of the user (section 6.7)
└── toolchain/                          uv and Python, only once a PDF source is installed
```

Committed under `knowledge/`: a README and the JSON schemas (`standards.schema.json`, `requirements.schema.json`, `tables.schema.json`, `definitions.schema.json`, `baseline.schema.json`, `profile.schema.json`), as in Hypha.

### 5.2 The requirement record

```csharp
public sealed record RequirementRecord(
    string Standard,        // "ECSS-E-ST-10-02"
    string Issue,           // "C"
    int Revision,           // 1, or 0 for none
    int Corrigendum,        // 1, or 0 for none
    string? Number,         // "5.2.1a", the number printed in the standard; a few rows have none
    string SourceId,        // "ECSS-E-ST-10-02_0750290", the source's own identifier (the IE PUID)
    string Kind,            // requirement | recommendation | permission | means-of-compliance | guidance
                            // | definition | deleted
    string Text,            // verbatim
    string TextHash,        // SHA-256 of the comparison form of the text
    string? Clause,         // the clause or annex the requirement sits in, derived from the number
    string? ClauseTitle,    // empty until the Word file is read
    string Status,          // active | superseded, copied from the standard
    string? Change,         // created | unchanged | normative-change | informative-change | deleted
    IReadOnlyList<string> Flags,            // no-number | no-text | shared-number | marked-deleted | differing-duplicate
                                            // | differing-symbols
    IReadOnlyList<SymbolDifference> SymbolDifferences,   // where the Word file has a symbol that the text lacks
    IReadOnlyList<string> Notes,
    IReadOnlyList<Reference> References);   // the standards and clauses the text points to
```

- **Identity.** A person cites a requirement by standard, issue, revision and number, and Sage answers to that. But the number is not a key: in the inspected export 569 pairs of rows share a standard and a number (562 are the rows of one standard listed twice, most others a deleted placeholder and its replacement), and 16 rows have no number. The key of a record is therefore its standard revision and its `SourceId`. A lookup by number returns the live record and says so when a deleted placeholder shares the number.
- **`SourceId`** is ECSS's own identifier, the IE PUID, which newer Word files also print. It stays the same through the revisions of a standard, also when a requirement is renumbered, so it is what a comparison pairs on (section 6.4) and what a baseline refers to (section 6.3). For a source without such an identifier, Sage builds one from the number.
- **`Change`** is ECSS's own statement of what a revision did to the requirement. It is read from the source, so it has tier `NORMATIVE`. It is not fully reliable: about a hundred deleted placeholders are marked unchanged or created, and five requirements marked deleted still have their text. So the text decides: a placeholder is `deleted` whatever the status says, and a requirement marked deleted that has its text stays a live record, flagged `marked-deleted`.
- **`Flags`** mark the rows the source left incomplete or contradictory. Such a record is kept and flagged, never dropped: the checklist lists it and tells the client to read the standard itself.
- **Lost symbols.** The EARM keeps no fonts, so a symbol that was written in the font Symbol is there as the letter with the same code: an ohm is a `W`, a micro sign an `m`, and "at most" a pound sign. That can change a value by a factor of a thousand. Sage compares the text and the notes with the Word file. Where that has a symbol that the EARM lacks, or has as another character, the record gets the flag `differing-symbols`, and `SymbolDifferences` has both versions with a few words around them. The text itself stays as the source has it: Sage does not correct a source, it says where two sources differ. Another dash or multiplication sign is no difference, but a minus or a multiplication sign that is missing is one. Without a Word file there is nothing to compare, so a superseded standard gets no such flag as a rule.
- **Text, as stored and as compared.** The source text holds non-breaking spaces, soft hyphens, non-breaking hyphens, curly quotes and stray spaces at the ends. `Text` is the source text with the ends trimmed, non-breaking spaces turned into spaces and soft hyphens turned into hyphens: the words are untouched. The soft hyphens must not be removed: in the EARM they stand where the standard prints a hyphen ("on-board", "review-of-design"), and removing them joins the words. The **comparison form** goes further, only for hashing and for comparing a quotation: every kind of hyphen and dash becomes `-`, curly quotes become straight, and runs of white space become one space. No other character is changed, so a unit or an exponent keeps its meaning. `TextHash` is taken over the comparison form.
- **Supersession belongs to the standard.** A requirement is superseded because its revision of the standard is. `standards.json` therefore holds each standard's status and `supersededBy`, the designation of the revision that replaced it when the edition holds one. The EARM gives the status on every row; it has no link to the successor, so `supersededBy` is worked out from the designations. The requirement's `Status` is a copy, so a search can filter on it, and a query fills `supersededBy` in an answer from the standard.
- **Two written forms of a standard.** The record keeps standard, issue, revision and corrigendum as separate fields. Folders and addresses use one combined **designation**: `ECSS-E-ST-10-02C-Rev.1`, `ECSS-Q-ST-70-38C-Rev.1-Corr.1`, or `ECSS-E-ST-10-02C` when there is neither. The source spells these in several ways (`Rev.1`, `Rev. 2`); the normaliser reads them all and writes one. Each revision of a standard therefore has its own folder and its own `requirements.json`. A query or tool argument named `standard` takes the standard without its issue (`ECSS-E-ST-10-02`), with optional `issue` and `revision` beside it; it also accepts the designation, which Sage splits. When issue and revision are left out, the rule of section 6.6 applies.
- **`Kind`** holds both vocabularies from day one: the EARM's requirement, recommendation and permission, and Issue D's requirement, means of compliance and guidance. How the two relate is not mapped until Issue D is published.
- **`TextHash`** lets a baseline say which wording it was tailored against without storing the wording.
- **`Clause`** is derived from the number, since the EARM has no clause column: `5.2.1a` sits in clause `5.2.1`, and `A.2.1<5.2>a` in annex `A`, clause `A.2.1`. It also holds an annex, so a review can be scoped to the annex that defines a document's content (section 7.2). The EARM has no titles, so `ClauseTitle` and a standard's title stay empty until the Word file is read. `requirements.json` also lists the titles of all clauses with requirements and of those above them, because the title of an annex belongs to annex `A` and its requirements to clause `A.2.1`.
- **`deleted`** is a kind of its own. The EARM carries a placeholder where a requirement was removed, with a text such as `<<deleted>>`, sometimes saying where the requirement went. Keeping a placeholder as a record lets a lookup answer "deleted in this revision" instead of "not found", and lets the checklist leave it out of its count.
- **`definition`** records hold the terms a standard defines, so "what does ECSS mean by X" gets the exact wording. The EARM holds none, so definitions come from the Word files and arrive with them, in a `definitions.json` of their own. Lookup and search read it; the checklist reads only `requirements.json`. A definition has its number, which Sage counts as Word does, the heading or wider term it is listed under, its notes, and the document it was taken from when the standard names one. `definitions.json` also names the standards whose terms apply to this one: a standard defines only the terms of its own subject, and nearly all of them say that those of the glossary apply too.
- **The glossary**, ECSS-S-ST-00-01, has no requirements, so the EARM does not have it. `import-word` takes it all the same, and it is then a standard of the edition without requirements. It is the only document that is taken without being in the EARM.
- **Tables and figures** are not part of the record. They live in `tables.json` per standard: for each, its number, caption, content, and the source identifiers of the requirements that refer to it. A lookup and a checklist join them at query time. When the file was never generated, or the table is not in it, a warning names what is missing. What has no text, such as a picture or a formula, leaves a mark in its cell, and the table is reported as incomplete. Of a figure there is only the caption, unless it is drawn as a table.
- **`References`** are found in the text by pattern: another standard (`ECSS-M-ST-10`), a clause of the same or another standard, an annex. Each carries the text as printed and, when the target is in the installed edition, its `standardssage://` address. A reference to a standard of another body, or to one that is not installed, is kept and marked unresolved. Tier `DERIVED`, since it is matched, not stated by the source.
- A clause-based body (NASA, CCSDS) uses the same record with `Number` holding the clause number, or a "shall" statement's identifier where the document gives one.

### 5.3 Generators

Each artifact is an `ISageGenerator` (`Artifact`, `Order`, `GenerateAsync(edition)`), run in order by one builder, with the same `Skipped` versus throw rule as Hypha: absent inputs skip, present inputs that would give wrong output throw.

| Order | Artifact | Reads | Writes |
|---|---|---|---|
| 10 | `requirements` | the EARM workbook, and the Word files for the titles and the lost symbols | `standards.json`, `standards/*/requirements.json`, `word-report.json`: how well the Word files fit the requirements |
| 20 | `tables` | the Word files | `standards/*/tables.json` |
| 25 | `definitions` | the Word files | `standards/*/definitions.json` |
| 30 | `pages` | the JSON above | `standards/*/index.md` |
| 40 | `search-index` | the JSON above | `search-index.json` |

No generator rewrites another's output: each artifact has its own files. The Word files add the titles and the lost symbols (section 5.2) to `requirements.json` and change nothing else in it. One that is missing or cannot be read leaves both out for that standard, and does not stop the generation.

The `requirements` generator is split into a reader (`IEarmReader`: workbook to rows, the only part that knows column names) and a normaliser (rows to records), so a change in the workbook's layout between exports touches one class. The reader finds the data sheets by their header and the columns by header text, not by name or position, and refuses the workbook with the header it could not find.

**Every row is accounted for.** The promise of a checklist is completeness, so the generator must not lose a requirement quietly. It writes a `generation-report.json` per edition with, for each standard: rows read, records written, rows merged because an earlier row has the same standard, `SourceId` and number, and records per flag that comes from the EARM itself. When a merged row says something else than the row that is kept, the first, the record is flagged `differing-duplicate` and the report names both rows and what differs. Rows read must equal records written plus rows merged; if not, generation fails. `standardssage_status` shows the totals, and a test on the real workbook, run before each release, compares them with the numbers recorded for that edition in the catalog.

Output is deterministic as in Hypha: ordinal sorting, LF, no timestamps or machine paths, written through `ReaderSafeFile`. A regeneration test compares two runs byte for byte.

## 6. Query layer

`ISageQuery` reads and shapes what the generators wrote; it derives nothing that a generator should have computed. Every method returns `QueryResult<T>`: its `Grounding`, and exactly one of the value, a `Miss` when something was not found (what, a message and suggestions, section 6.6), and `Unavailable` when an optional artifact was never generated.

### 6.1 Grounding tiers

| Tier | Meaning | How the client presents it |
|---|---|---|
| `NORMATIVE` | Verbatim text from the standard | Quote it, marked, with the full citation |
| `PROJECT` | Read from the user's tailoring baseline or profile | State its name and date |
| `DERIVED` | Computed here: search ranking, differences between revisions or editions, cross-references matched in the text | Present as derived |

A review verdict, or an observation such as "this requirement is ambiguous", has no tier, because no tool returned it: it is the language model's own judgement. The server instructions tell the client to present it as an assessment, apart from what the tools returned.

### 6.2 Search

A tokenised inverted index with BM25 ranking, built at generation time and loaded on first use. It is deterministic, needs no native library and no model, and the corpus is small enough to hold in memory: the inspected export has about 51,000 rows and 9.5 million characters of text. The AI client rephrases a topic into terms; Sage does not embed text or call a model. Superseded standards are left out unless asked for.

The search matches words, not meaning, but it allows for how the standards write. The forms of a word are one term (accept, acceptance). An abbreviation and its long form find each other, for the abbreviations the edition itself explains, as in "work breakdown structure (WBS)". And the clause of a requirement counts a little, since a requirement often leaves out what its clause is about. So do the titles above it, of its clause, the clauses above that and the standard: with them the name of a document finds the annex that defines it, also when its requirements do not say it.

Tables and figures are searched too, by their caption, their cells and the titles above them. They come in a list of their own, ranked apart: a table is much longer than a requirement, so one ranking would not be fair to either. A large table is indexed in parts, so that a value deep in it is found as well. With a filter on kind there are no tables, since that is a property of requirements. The answer says for how many of the searched standards the tables are not known.

Definitions have a list of their own as well, for the same reason: a definition is short, and the term itself counts for more than the words that explain it. With the filter on the kind `definition` they are all that is given.

Filters, the same list wherever search is described: standard, branch, discipline, kind, status. Branch and discipline are ECSS notions read from the identifier: in `ECSS-E-ST-10-02` the branch is `E` and the discipline is `E-10`. The normaliser stores both as fields on the standard in `standards.json`, so nothing parses identifiers at query time. The discipline filter takes the number (`E-10`); the EARM gives no discipline titles, so none is shown. The branch letters are read from the data, not listed in code. For a body without an equivalent, the fields stay empty.

An excerpt in a search hit is not a quotation: the client reads the requirement before quoting it, the rule Hypha applies to clause search.

- **Neighbours.** Each hit lists the numbers of the requirements just before and after it in the same clause, without text. A requirement often makes sense only with them.
- **Weak-match warning.** When a designation or acronym of the query appears in none of the hits, the result carries `coverage: "weak"` and names the unmatched terms; when nothing matches at all, `coverage: "none"`. Neither is a reason for the client to fall back on memory. The absence of a warning does not prove the topic is covered.
- **Find standards by topic.** `FindStandards(topic, branch?, discipline?)` ranks the active standards of an edition by how much they write about a topic, each with its best-matching clauses and no requirement text. The measure is the average score of the ten best requirements of a standard, or of all when it has fewer: a sum would leave out the standards with only a few requirements, such as an adoption notice. A requirement counts when it, or a title above it, has a word of the topic, and for an abbreviation also when it has the whole long form; one common word of the long form is not enough. It answers "which standards deal with X", for deciding what to review against. A listed standard treats the topic; that does not make it applicable to a project.

### 6.3 Tailoring baselines

A project baseline is the project's own tailored copy of the EARM. The EARM is made for this: its last three columns are empty, for the project to fill in.

| EARM column | Holds |
|---|---|
| Applicability | `A` applicable as written, `M` modified, `D` deleted for this project, `N` new |
| Modified or New requirement | The full text, for `M` and `N` |
| Justification | Why, for `M`, `D` and `N` |

- **`N` is a requirement the project adds.** It has no counterpart in the standard. Sage keeps it in the baseline with the text the project gave it, lists it in a checklist of the clause it was placed in, and counts it in the total. Its text has tier `PROJECT`.
- **`D` is what a review calls "not applicable".**
- **An empty applicability** means the project has not decided. Sage reports "not decided in the baseline", and a review treats the requirement as applicable and says so.
- `standards-sage baseline import --name <project> --file <workbook>` reads it into `baselines/<project>/baseline.json`; the tool `standardssage_baseline` does the same for a client without a terminal. The default column mapping is the EARM's own; it is configurable, since projects add their own columns.
- **Rows are matched on the standard and the `SourceId`,** and on the number only when a baseline has no identifier column. The identifier survives renumbering, so a baseline made on one revision can still be read against the next.
- The baseline records the edition and the `TextHash` of each requirement it was tailored against. A lookup against a different edition says so when the wording has changed since.
- A baseline is project data. It is stored locally only, is never part of an edition, and is never sent anywhere by Sage itself.
- A requirement missing from the baseline is reported as "not in the baseline", never guessed.

### 6.4 Comparing revisions and editions

`Compare(from, to)` compares two sides, each a standard with its issue and revision and an optional edition. It answers three questions with one result shape:

| The two sides | Question |
|---|---|
| Different revisions, same edition | What did the standard change between `C` and `C Rev.1`? |
| Different revisions, different editions | What did the standard change since the revision an older edition had in force? |
| Same revision, different editions | Did the published text of this revision change between two exports? This explains a baseline's drift notice (section 6.3) |

It pairs requirements on their `SourceId`, which ECSS as a rule keeps the same through the revisions of a standard, and reports added, removed, renumbered, and changed, with both texts for a changed one. In the inspected export more than 10,000 identifiers occur in two to four revisions, and 335 of them changed number on the way, so pairing on the number would have reported those as removed and added.

The rule has exceptions. Of the 67 revisions in the export that follow another one, six gave every requirement a new identifier, and some others used identifiers again for another requirement, which ECSS then marks as created. So an identifier does not count when the newer requirement is marked as created and the older one was deleted or has another wording, and what the identifiers leave over is paired on a similar wording: at least half of the words with the same number, and 80 % with another one. Where the identifiers are known, that agrees with them for 98 % of the requirements and pairs 0.1 % with another one. Every item says what paired it, a warning counts those paired on their wording, and the tier is `DERIVED`: such a pair is never merged silently. A source without a lasting identifier is compared in the same way.

The text and the notes are compared as one, in the comparison form of section 5.2. The export has the notes of older revisions within the text and those of newer ones in a column of their own, so about 930 requirements would otherwise count as changed that are not. When only one side has its notes apart, they and the text are looked for in the other side, so a change in the notes alone is not told as one of the text.

Each item also carries ECSS's own `Change` status for the newer revision (normative change, informative change, deleted). Where that disagrees with the texts, both are shown, and a normative change or a deletion without a difference in the text is listed too. The status is about the revision directly before, so a warning names the revisions between the two sides. Another warning counts the requirements that the newer revision lacks without a placeholder, since the source then does not say that they were deleted.

Both editions must be installed; when one is not, the result has no value and says which. The older edition is given apart from the usual one, and refused when it is the newer of the two. When only `from` names a revision, both sides are what it names: the same revision, or the one in force in each edition.

One revision in two editions follows the same rules, except where they rest on the `Change` status. That status is about the revision before and not about the export before, so it is not given and nothing is listed for it. It cannot tell either that an identifier was used again, which happens within a revision too: between the exports of February 2023 and December 2024, ECSS-E-ST-20-08C Rev.1 had dozens of identifiers move to a neighbouring requirement. So there a requirement with the same number and the same words is paired first, whatever its identifier, and an identifier does not count when both the number and the wording are other ones.

Two revisions in two editions have both: the identifiers can have moved between the exports, and the standard was revised. The older revision is therefore first paired with itself in the newer edition, by the rule for one revision, and the identifiers it has there are the ones looked for in the newer revision. A pair found through another identifier counts as paired on its wording. When the newer edition does not hold the older revision, its own identifiers are used, and a warning says that they can have moved.

Comparing two editions without naming a standard gives a summary: each revision of a standard that only one edition has, whose status differs (with the revision that replaced it), or in which requirements differ, with counts and no text. From each of the four exports from February 2023 to February 2026 to the next it lists 2 to 29 standards, and 53 from the first to the last. Most are new revisions and the ones they supersede; the requirements of a published revision seldom change. A standard without requirements, the glossary, is left out: it comes from the Word files, so it differs when they were imported into only one of the editions.

### 6.5 Addresses

Every address says what kind of thing it names, so nothing is guessed from the shape of a number (`5.2.1` could be a clause or a requirement). The designation is that of section 5.2.

| Address | Names |
|---|---|
| `standardssage://{edition}/{designation}` | A standard: its metadata and outline |
| `standardssage://{edition}/{designation}/req/{number}` | A requirement, by the number people cite. Where a deleted placeholder shares the number, it names the live one |
| `standardssage://{edition}/{designation}/id/{sourceId}` | Exactly one record, by the source's identifier: the form for a record with no number or a shared one |
| `standardssage://{edition}/{designation}/clause/{number}` | A clause or annex: its title and the numbers of its requirements, without text |
| `standardssage://{edition}/{designation}/def/{term}` | A definition. For a term that the standard defines more than once, the later ones have `~` and their place among the definitions instead |
| `standardssage://{edition}/{designation}/table/{number}` | A table. One without a number, or with the number of another one, has `~` and its place in the standard instead |
| `standardssage://{edition}/{designation}/figure/{number}` | A figure, in the same way. It can have the same number as a table |

An example: `standardssage://ecss-2026-02-03/ECSS-E-ST-10-02C-Rev.1/req/5.2.1a`. Numbers and terms are percent-encoded, since an annex requirement such as `A.2.1<5.2>a` holds characters an address cannot carry as they are.

- Every search hit, every clause a topic search lists and every resolved cross-reference carries an address.
- `standardssage_resolve` returns what the address names: the value the matching tool would return, with the same grounding.
- An address always holds its edition, so a saved address keeps naming the same text after a newer edition is installed. When that edition is not installed, the result has no value and names the installed ones.
- A large table comes in parts: each says from which row to go on.
- The seven forms are also the MCP resource templates.

### 6.6 Revision guard and lookups that miss

A lookup never answers quietly from another revision than the one asked for.

- When the user names an issue or revision that is not installed, the result has no value and says which issues and revisions of that standard are installed. The client may answer from one of them only when the user accepts it, and names it.
- When no revision is named, the answer comes from the newest active one in the edition and says which it is.
- A number that does not exist gives the nearest numbers in the same clause, as suggestions to read, not to cite unread. A number that names a clause holding several requirements gives their numbers.
- A deleted requirement is found, with kind `deleted` and whatever the placeholder says about where it went.
- A number shared by a deleted placeholder and a live requirement gives the live one, and mentions the placeholder.
- A lookup also takes a `SourceId` in place of a number, which is the only way to reach a record that has none.
- A record flagged `no-text` is found and says that the source gives no text for it.

### 6.7 Making a tailoring, with profiles

Tailoring is work that comes back with every project, in every discipline. For each standard that applies, the project has to say for every requirement whether it applies, and why not where it does not. One standard can hold hundreds of requirements, and a project applies many standards. Much of the tailoring is the same for projects of the same kind, so Sage lets a user keep it and start from it.

**A profile** is reusable tailoring for one characteristic of a project: a kind of product (a small satellite, an instrument, ground equipment, software), a mission class, a phase, a target TRL, a criticality category. Sage does not fix the list: a profile has a name and a description, and the user decides what it stands for. It can cover one standard or many.

- It holds entries, each for a requirement, a clause or a whole standard, with a mark and a standard reason. The mark is `A`, `M` or `D` as in a baseline, or `open` for what has to be settled in each project. The most specific entry counts: a requirement before its clause, a clause before the one above it.
- An entry for a requirement refers to it by `SourceId` and `TextHash`, so a changed wording is noticed, as in a baseline.
- **A project can use several profiles**, such as one for small satellites, one for a technology demonstration and one for the customer's usual demands. That takes one profile per characteristic rather than one per combination. Where two of them give a requirement different marks, neither counts: the requirement stays undecided and both are shown.
- What no profile mentions is undecided. It never becomes applicable or deleted by default.
- A profile is the user's own and stays on their machine, as a baseline does: it can be confidential, and a modified text can hold standards text. Sage ships none.

**Where the marks come from.** Most are the engineer's own judgement, kept for the next project: the usual way to get a profile is to save the finished tailoring of an earlier one. Some standards give marks themselves, in a table with the applicability per category; ECSS-E-ST-40C Rev.1 does so for software criticality. The EARM has no tables, so a profile can only be made from such a table once it is read from the Word file (section 5.3). It is made on the user's machine.

**Making a tailoring:**

1. The user names the project, the standards that apply to it and the profiles to start from. Sage makes a baseline from them.
2. The client goes through what is undecided, clause by clause. It proposes a mark and a reason, and the user decides. A decision is recorded only when the user has taken it.
3. Sage checks the tailoring and reports what is left.
4. Sage exports it as a workbook with the columns of the EARM and the last three filled in, for the project's own process. The tailoring is a baseline like any other: `standardssage_applies` and a review use it without importing it again.

Each mark keeps where it came from, a profile or a decision of the user, so whoever approves the tailoring can see what was taken over and what was considered.

**The check** is deterministic, and can also be run on an imported baseline. It reports:

- requirements that are undecided, and those on which two profiles disagree;
- a `D`, `M` or `N` without a justification, an `M` or `N` without a text, and an `M` whose text is that of the standard;
- requirements whose wording has changed since the mark was given;
- as a lead for the engineer, tier `DERIVED`: a deleted requirement that an applicable one refers to; an annex that is kept while every requirement that calls for it is deleted; and a deleted requirement whose expected output is a document that applicable requirements still contribute to, for the standards that write the expected output in the requirement itself;
- the tally: the number of requirements per mark, against the total.

It checks that a tailoring is complete and consistent, not that it is wise. **Sage never decides that a requirement can go**: a profile holds what an engineer decided before, the client proposes, and the user decides.

**The export** holds the text of the standards, so it carries the copyright notice, is written only where the user asks, and never over an existing file. Importing it again gives the same baseline.

## 7. Conformance review

Sage's main use is to help an engineer check content against ECSS requirements. The content can be a document or an MBSE model of any kind: Sage is not tied to one modelling language or tool. It does this the way Hypha supports validation: Sage supplies the exact requirements, and the AI client reads the content and judges it against them. Sage reviews against anything the AI client can read, and never reads it itself. **Sage has no rules and no rule engine**.

Why no rules:

- A rule on a model needs a parser or interpreter and a model core for each kind of model (ECSS-E-TM-10-25, SysML v2 and others), each of which is a separate product.
- A rule on a document is not possible: whether a verification plan meets a requirement is a judgement.
- Hypha has none either, and the replica should stay as small as the original.

The price is that a review is an assessment, not a verdict, and may differ between runs. The design answers that with completeness and evidence, not with automation.

### 7.1 The checklist

The main risk without rules is not wrong reasoning on one requirement; it is requirements being skipped without anyone noticing. So the central tool supplies the complete list to review, and the review covers the list, not what the model recalls.

A review scope is one revision of one standard, with zero or more clauses or annexes. No clause means the whole standard, and a clause includes its subclauses: `5.2` covers `5.2.1` and `5.2.2`.

`Checklist(standard, issue?, revision?, clauses?, kinds?, baseline?, cursor?, limit?)` returns, in document order:

- the issue and revision it answered from, which is the newest active one when none was named (section 6.6);
- each requirement: number, `SourceId`, kind, verbatim text, notes, status and flags, and where a symbol differs from the Word file. A requirement the source gives no text for is listed with its flag, so it is counted and the client is told to read the standard;
- with a baseline: its applicability, and the project's modified text and justification when tailored. Requirements the baseline marks not applicable are still listed, marked as such, so the review can show they were considered. Requirements the project added (`N`) are listed in the clause the baseline places them in. A requirement whose wording has changed since the baseline was made (by `TextHash`, section 6.3) is marked as drifted;
- `total`, the position of this page and the cursor for the next, so the client can state its coverage ("reviewed 42 of 42") and cannot stop early without that being visible.

Deleted requirements and definitions are not checklist items and are not counted in `total`; the result says how many deleted placeholders the scope holds.

Paging is stable for an edition: the same arguments give the same pages.

### 7.2 Scoping a review

- **A document.** ECSS standards define the expected content of deliverable documents in normative annexes (the verification plan in ECSS-E-ST-10-02, for example). The EARM carries those annexes, so "check this document against its content definition" is a checklist over one annex. `standardssage_standard` lists a standard's clauses and annexes with the title and the number of requirements of each, and the title of such an annex is the name of the document. The titles come from the Word files. For an edition without them, the outline also gives, for each annex, the requirements in the body of the standard that refer to it, taken from the cross-references of section 5.2: the requirement that calls for a verification plan names the annex that defines it. That lets a client get from "verification plan" to the right annex without titles.
- **A model.** The checklist is over the clauses the user names. The client reads the model itself, in whatever way that kind of model allows: files it can open (SysML v2 textual notation), an export, or an MCP server of the modelling tool (for a model held in a server or database, such as an ECSS-E-TM-10-25 model). Where a server explains the modelling language, the client uses it for what the notation means, as Hypha does for SysML v2. Sage never reads the model, which keeps it independent of any modelling language and tool. The evidence location is whatever the model offers: an element's name and identifier, or a file and line.
- **Finding the scope.** A search is a way to find the scope, not a scope: its hits are the best matches, not a complete list. The client uses `standardssage_search` or `standardssage_find` to decide which clauses matter, and then reviews those clauses completely.
- **Several standards.** A review against several standards is one review per standard, each checked on its own; the client's report may combine them.
- **Size.** A whole standard against a large model does not fit in one pass. The skill has the client work clause by clause and keep a running tally.

### 7.3 The review procedure

The `conformance-review` skill, and an MCP prompt of the same name for clients without skills, fix the procedure:

1. Establish the scope: standard, issue, revision, the clauses, and the project baseline if any.
2. Fetch the whole checklist, every page.
3. For each requirement, give one verdict:

   | Verdict | Meaning |
   |---|---|
   | met | The evidence shows it is met |
   | partly met | Some of what it asks for is there; say what is missing |
   | not met | The document or model was searched and the evidence is absent or contradicts it |
   | cannot tell | It cannot be judged from what was given (a process requirement, or material not supplied) |
   | not applicable | The baseline marks it deleted for the project (`D`), with its justification |

4. With each verdict give the requirement quoted and cited, and the evidence: the place in the document or model (section, page, element name, file and line). A requirement the baseline modified is judged against the modified text, since that is what the project is bound by. It is quoted from the baseline and cited as tailored: "ECSS-E-ST-10-02C Rev.1, requirement 5.2.1a, as modified in baseline X". That quotation has tier `PROJECT`.
5. End with a coverage statement: how many requirements were in scope and how many got each verdict. A count that does not add up to `total` is a failed review.
6. Check the finished review with `standardssage_verify` (section 7.4) and correct what it reports.
7. Say that the result is an assessment for an engineer to confirm.

"Cannot tell" is the honest answer for most process requirements, and the skill says to prefer it over a guess. Sage keeps no state: the client writes the report.

A modelling language may use other terms than ECSS for the same subject, and the skill tells the client not to treat them as equal without checking. One example it names: the verification methods of the SysML v2 library (inspect, analyze, demo, test) are not those of ECSS (test, analysis, review of design, inspection).

### 7.4 Checking a finished review

`standardssage_verify` is the one deterministic check in the review. The client sends the scope it reviewed (the checklist's standard, issue, revision, clauses, kinds and baseline) and its items: for each, the standard, the requirement number (or its `SourceId`, which the checklist gives and which is needed where the number is missing or shared), the verdict, the text it quoted, and which text that is: `standard` (the default) or `baseline`. Sage answers with:

- **unknown requirements:** numbers cited that do not exist in the edition;
- **quotes that differ:** quoted text that is not the stored text, compared in the comparison form of section 5.2, so a hyphen or a space of another kind is not a difference, with the stored text beside it. The stored text is the edition's for a `standard` quote and the baseline's modified text for a `baseline` quote;
- **wrong text judged:** a requirement the baseline modified that was quoted from the standard, or a `baseline` quote for a requirement the baseline did not modify;
- **drifted items:** as a warning, requirements whose wording has changed since the baseline was made;
- **missing items:** requirements of the scope that got no verdict, and duplicates;
- **baseline conflicts:** a "not applicable" verdict the baseline does not support, or a verdict on a requirement the baseline marks not applicable;
- **the tally:** the number of items per verdict, against `total`.

It checks the form of a review, not its judgement: it cannot say whether "met" is right. It replaces trust in the client's own coverage statement with a count Sage made.

### 7.5 Hints, and why not rules

**Hints are part of the first release.** A hint is a short, reviewed note saying where evidence of a requirement is usually found in a model of a given kind.

- It is tied to the requirement by its `SourceId` and to its wording by `TextHash`, so a changed wording marks the hint as stale.
- It holds no standards text, so hints can be committed to the repository and shipped with Sage.
- A checklist item carries the hints that exist for it and for the kind of model the client names.
- A hint helps the review; it decides nothing. The client still reads the model and gives the verdict.
- The first set is written from what the model trial shows, and that trial is repeated with the hints to measure whether they help.

This is what remains of the first idea, a mapping from each requirement to a model pattern.

**Rules are not planned.** If exhaustive structural checks on large models prove necessary ("every requirement has a verification case"), they belong in a model core with a parser, with Sage supplying the requirement behind each finding.

## 8. MCP server

Every tool answers from a default edition unless given an `edition`; section 4.1 says which default when several bodies are installed. `standardssage_search` and `standardssage_find` also take an optional `body`.

| Tool | Purpose | Effect |
|---|---|---|
| `standardssage_status` | Installed editions, defaults, baselines, profiles, what each edition has generated | reads |
| `standardssage_editions` | What is offered upstream | reads, network |
| `standardssage_install` | Fetch an edition, or import it from a `file` the user supplies, and generate it; needs `acceptLicence`; reports progress | writes, network |
| `standardssage_use` | Switch the default edition | writes |
| `standardssage_remove` | Delete an edition (confirm first) | deletes |
| `standardssage_standard` | List standards, or one standard's metadata and its outline of clauses and annexes | reads |
| `standardssage_lookup` | One requirement by standard, issue, revision and number, or by its source identifier | reads |
| `standardssage_term` | What the standards mean by a term: all of them, the glossary first, or what counts in one standard | reads |
| `standardssage_search` | Search by topic, filtered by standard, branch, discipline, kind or status | reads |
| `standardssage_checklist` | Every requirement of a standard, or of the clauses and annexes named, in order and in pages, with the baseline's applicability | reads |
| `standardssage_find` | The standards that deal with a topic, ranked, with their best-matching clauses; filtered by branch or discipline | reads |
| `standardssage_verify` | Checks a finished review: cited requirements exist, quotes are verbatim, nothing in scope is missing | reads |
| `standardssage_applies` | A requirement's status in a project baseline | reads |
| `standardssage_baseline` | Import a project baseline from a workbook, export one to a workbook, or remove one (confirm first); `standardssage_status` lists them | writes, deletes |
| `standardssage_tailor` | Start a project's tailoring from profiles, and record the user's decisions | writes |
| `standardssage_tailoring_check` | Checks a tailoring: what is undecided, what lacks a reason or a text, and what does not fit together | reads |
| `standardssage_profile` | Save a tailoring as a profile, or remove one (confirm first) | writes, deletes |
| `standardssage_compare` | What changed between two revisions of a standard, or in one revision between two editions; without a standard, which standards differ between two editions | reads |
| `standardssage_resolve` | What a `standardssage://` address names: a standard, requirement, clause, definition, table or figure | reads |

Each tool declares its effect in the MCP tool annotations (`ReadOnly`, `Idempotent`, `OpenWorld`, `Destructive`), as every Hypha tool does, so a client can decide when to ask the user for permission. Only `standardssage_remove`, `standardssage_baseline` and `standardssage_profile` are destructive, and only the two network tools are open-world. A test checks that every registered tool sets all four.

The edition tools are the counterpart of Hypha's release tools, run under the same operation lock.

**Answer shape.** A requirement answer keeps its parts apart so the client can too:

```json
{
  "value": {
    "citation": "ECSS-E-ST-10-02C Rev.1, requirement 5.2.1a",
    "sourceId": "ECSS-E-ST-10-02_0750290",
    "text": "<verbatim>",
    "notes": ["<verbatim>"],
    "kind": "requirement",
    "change": "unchanged",
    "status": "active",
    "supersededBy": null,
    "warnings": [],
    "copyright": "<the ECSS copyright acknowledgement>"
  },
  "grounding": { "tier": "NORMATIVE", "edition": "ecss-2026-02-03", "source": "knowledge/ecss/..." }
}
```

- `status: superseded` comes with one of the `warnings`, naming the current revision when the edition has one. `supersededBy` is filled from the standard's entry in `standards.json` (section 5.2).
- The copyright acknowledgement travels in the data, so no client can lose it.

**Server instructions** carry the rules for clients that load no skills, as Hypha's do: answer from the tools and not from memory; quote verbatim and mark the quote; always give standard, issue, revision, requirement number and the copyright notice; keep explanation apart from quotation; warn on superseded revisions; never invent a requirement; and the review procedure of section 7.3 in short. A test checks that the instructions name exactly the registered tools.

**Skills** (for clients that load them): `requirement-lookup`, `conformance-review` (which also says to use the modelling tool's own server when one is installed, such as Hypha for SysML v2), `tailoring` (making one with the user, and answering from one), `edition-management`. The review procedure is also an MCP prompt, `conformance-review`, for clients that load prompts but not skills.

## 9. Command line

`standards-sage` mirrors `hypha`, with one verb more: `install`, so the command line has the same name for it as the MCP tool.

| Verb | Does | MCP tool |
|---|---|---|
| `discover` | Lists the editions offered upstream | `standardssage_editions` |
| `check` | Compares the installed editions with those offered | `standardssage_editions`, which returns both |
| `install` | Fetch or import, generate, make default | `standardssage_install` |
| `fetch`, `import`, `generate` | The steps of `install`, one at a time | none |
| `import-word` | Import the Word files of standards into an installed edition, and compare them with its requirements | none |
| `list` | Installed editions and what each has generated | `standardssage_status` |
| `use`, `remove` | Switch the default; delete an edition | `standardssage_use`, `standardssage_remove` |
| `query …` | One verb per `ISageQuery` question, with `--json` | the query tools |
| `baseline import\|export\|check\|list\|remove` | Project baselines | `standardssage_baseline`, `standardssage_tailoring_check`, `standardssage_status` |
| `profile save\|list\|remove` | Reusable tailoring | `standardssage_profile`, `standardssage_status` |
| `tailor` | Starts a project's tailoring from profiles; the decisions are taken in a client | `standardssage_tailor` |
| `serve` | The MCP server on standard input and output | |

`install`, `fetch`, `import` and `import-word` need `--accept-licence` for an ECSS edition (section 4.3). The MCP tools and the CLI verbs share the query layer, so the JSON a tool returns is the JSON `standards-sage query --json` prints.

## 10. Packaging and distribution

As Hypha, with new identifiers:

- **Tools** (`tools-vX.Y.Z`): `StandardsSage.Tools` as a `dotnet tool` on NuGet, and a self-contained executable per platform on the GitHub release, with SBOM and build provenance.
- **Plugin** (`vX.Y.Z`): launcher binaries in `bin/`, skills, and the manifests rendered from `manifest.source.json` for Claude Code, Agent Plugins, Gemini CLI and the Claude Desktop bundle. The launcher downloads the pinned `standards-sage` once and checks its SHA-256.
- **VS Code extension**: bundles `standards-sage` per platform and registers `standards-sage serve` for Copilot.

The Claude Desktop bundle (`.mcpb`) is the "MCP app" form of Sage.

## 11. Privacy and security

- Standards text, baselines and profiles stay on the user's machine. Sage itself sends nothing anywhere.
- **A quoted requirement does leave the machine**, inside the AI client's conversation with its model provider. That is inherent to the use case and is the user's and their organisation's decision. The README and the security profile say so plainly, because it matters both for the ECSS licence and for project baselines and profiles under confidentiality.
- The network is used only for edition discovery and fetching, including the Word files (ecss.nl), for the launcher's download (GitHub), each on request.
- A security and deployment profile per version, as Hypha publishes, for administrators.

## 12. Open questions

| Question | Who answers | Blocks |
|---|---|---|
| Can a client find the annex that defines a document from the requirements that refer to it, without titles? | A trial on three or four standards | When titles are read from the Word files |
| How many review verdicts are lost because a table or figure is missing? | The review trials | How early the Word files come among phases 4 to 6 |
| Does a project tailor in the EARM's own three columns, or in a format of its own? | A real tailored baseline from a project | The default column mapping of the baseline import |
| Do the tailorings of two projects of one kind have enough in common for a profile, and per requirement or per clause? | Comparing real tailorings of the same standard in two projects | What a profile holds |
| Is the IE PUID printed in every standard, and may a citation show it? | Reading a few Word files | The wording of a citation |
| Has Issue D been published, in what format, and does the Digital Platform expose an API? | ECSS NextGen | Issue D support |
| How repeatable is a review, and how should its result be presented to users? | Phase 3 trials | Wording of the skill and the README |
| Is "Standards Sage" free in the trademark registers? The names are free on GitHub, NuGet, npm and the VS Code marketplace | A register check | Distribution, phase 7 |

## 13. Decisions taken here

1. Same stack as Hypha; one new library (OpenXml).
2. One knowledge library; copy Hypha's infrastructure, no shared library.
3. The edition (`<body>-<date>`) is the version axis; a default per body. A call that names a standard answers from its body's default; a call that names none covers every installed body, grouped by body.
4. A requirement is cited by standard, issue, revision, corrigendum and number, kept as separate fields. Its key is the source's own identifier (the IE PUID), because the number is not always unique or present. Folders and addresses use the combined designation (`ECSS-E-ST-10-02C-Rev.1`), and an address says what kind of thing it names.
5. No rules, no rule engine and no mappings in Sage. The AI client judges; Sage supplies the complete checklist. Hints, which say where evidence is usually found and decide nothing, are included.
6. A review covers content of any kind the AI client can read, within a scope of one revision of one standard and the clauses named. It gives one verdict per requirement with a quotation and an evidence location, ends with a coverage statement, and is an assessment for an engineer to confirm.
7. Licence acceptance is required and recorded before any ECSS download.
8. Search is a local BM25 index; no embeddings and no model calls in the server.
9. Included are the review check tool, the revision guard, deleted and definition records, neighbours and the weak-match warning in search, finding standards by topic, cross-references, one comparison for revisions and for editions, a tool to import a baseline, and the no-standards-text check in CI.
10. Following the inspection of the EARM: no row is dropped quietly, and the generator reports and checks its counts; revisions are compared on the source identifier; a baseline uses the EARM's own states (applicable, modified, deleted, new); quotations are compared in a stated comparison form.
11. The short handle is `standardssage` (plugin, MCP server, tool prefix, address scheme), which leaves room for standards outside the space domain. Shared names carry the full name: `StandardsSage` namespaces and package, the `standards-sage` command and home folder (section 3.4).
12. Sage helps make a tailoring as well as read one. Profiles keep what comes back in every project; Sage records and checks the decisions, and the user takes them. Profiles stay with the user, and Sage ships none.

## 14. Background and sources

**ECSS is changing.** The ECSS NextGen project affects the design:

- Issue D, a simplified ECSS, was announced for Q4 2026. No sign of publication was found as of 19 December 2026.
- It separates requirements, means of compliance and guidance, which is why `Kind` holds those values from the start.
- A new Digital Platform is planned, with AI/ML tools, which could overlap with plain lookup in Sage. It may be based on Polarion, but this is unconfirmed.
- Existing contracts may stay on Issue C, so editions of both must answer side by side.

**Sources.**

- [ECSS EARM](https://ecss.nl/earm/)
- [ECSS DOORS database download](https://ecss.nl/doors-download/)
- [ECSS licence agreement](https://ecss.nl/license-agreement-disclaimer/)
- [ECSS copyright and participation](https://ecss.nl/home/ecss-a-single-set-of-european-space-standards/)
- [ECSS NextGen project](https://ecss.nl/home/ecss-nextgen-project-introduction/)
- [ECSS-E-ST-10-02C Rev.1](https://ecss.nl/wp-content/uploads/2018/02/ECSS-E-ST-10-02C-Rev.1(1February2018).docx)
- [Mycelium Hypha](https://github.com/mycelium-cmbse/mycelium-hypha)