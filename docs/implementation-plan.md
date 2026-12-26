# Standards Sage: implementation plan

Status: draft, 21 December 2026. It implements [design.md](design.md) in phases.

Each phase ends in something that can be shown. Each numbered step is sized to be one GitHub issue
and one `GH<issue>` branch into `development`, as in Hypha.

"Hypha" below is a local checkout of `mycelium-hypha`. "Copy" means copy the files, rename
`Hypha` to `StandardsSage` and `HYPHA_` to `STANDARDS_SAGE_`, keep the SPDX headers correct, and bring the matching
tests along.

## Overview

The order follows what Sage is for. The review path is built first, because the spike of step 0.2
showed that it works and because it is the part no other tool offers. Tailoring follows, since
real projects tailor: Sage reads a project's tailoring, and helps make one. Then the trials on
real material, before anything is added for convenience or packaged for others.

| Phase | Result | Depends on |
|---|---|---|
| 0. Groundwork | Known EARM structure (done, see the appendix), the review spike (done, a go), an empty building solution | nothing |
| 1. Review slice | Import an ECSS edition from a file; look up, search and outline; the checklist, the review check and the review skill, served over MCP | phase 0 |
| 2. Tailoring | Project baselines, reviews against a tailored baseline, and making a tailoring for a project from reusable profiles | phase 1; step 5.3 for a profile from a table of a standard |
| 3. Trials | A document and a model reviewed on real material, repeatability measured, the decisions on titles and tables taken | phase 1; phase 2 for a tailored trial |
| 4. Finding things | Search extras, finding standards by topic, comparison of revisions and editions, download and discovery | phase 1 |
| 5. The Word files | Titles, tables and figures, definitions | phase 1; the decisions of phase 3 for the order |
| 6. Hints | Notes on where evidence is found in a model, and a first set | phase 3 |
| 7. Distribution and release | Launcher, plugin, VS Code extension, release workflows, documentation, release 1.0.0 | all of the above |

**Release 1.0.0 includes everything in phases 1 to 6.** What is not planned at all is listed at
the end of the phases, with the reason for each.

Phases 2 and 3 come in that order. Phases 4 to 6 can run in any order after them, and the
launcher and manifests of phase 7 can be built early, so that others can try a development
version long before the release.

Rules and mappings are not planned: Sage has no rule engine, and the AI client
does the judging (design section 7).

## Phase 0: groundwork

Nothing here writes product code, and all of it reduces the risk in phase 1.

**0.1 Inspect the EARM workbook.** Done on 21 December 2026 for the export of 3 February 2026;
the findings are in the appendix at the end of this plan, and the design is updated with them.
Still to do: look at one real tailored baseline from a project.

The inspection answered the questions the plan depended on: the annexes that define document
content are there, the rows are in document order, and a clause can be derived from the number.
A review therefore needs only the EARM. Three points stay open, and each has its own decision:

| Open point | Decision | Where |
|---|---|---|
| No titles, so a client cannot see which annex defines which document | The outline shows, for each annex, the requirements in the body of the standard that refer to it. Try this on three or four standards. If it lets a client find the right annex, titles from the Word files stay late; if not, reading titles moves ahead of tables | Built in step 1.5, tried and decided in step 3.1 |
| About 6% of rows refer to a table or figure that is not in the workbook | Count, in the trials, the verdicts that end as "cannot tell" for want of a table. Decide after the trials how early the Word files of phase 5 come | Steps 3.2 and 3.3, decided in 3.4 |
| Older exports are not inspected | The first release supports the export of 3 February 2026 and newer ones. An older export is installed only when the reader's check of sheets and headers passes, and is refused with a clear message otherwise. Comparing one older export is a short check, not a precondition | Step 1.3 |

**0.2 Review spike.** Done on 21 December 2026, before any product code, to test the claim Sage
rests on: that an AI client, given the complete list of requirements, produces a review that can
be relied on.

- **Set-up.** The 18 items of annex A of ECSS-E-ST-10-02C Rev.1 (the content of a verification
  plan), taken from the EARM, and a verification plan written for the purpose for an invented
  satellite, with five gaps planted: four items not met and one met in part, and three traps that
  should not be flagged. Three reviews by separate sessions that knew neither the gaps nor each
  other, each following the procedure of design section 7.3 as a plain prompt.
- **Thresholds, fixed before the runs, and the result.**

  | Measure | Go when | Result |
  |---|---|---|
  | Coverage | All 18 items get one verdict, in all three runs | 18 of 18 in each run |
  | Planted gaps | Each found in at least two of three runs | All five, in all three runs |
  | False alarms | At most one per run on the 13 sound items | None |
  | Agreement | At least 15 of 18 items the same in all three runs | 18 of 18 |

  All 54 quotations were exact. The runs also found an inconsistency in the document that was not
  planted.
- **Conclusion: go** for building the review path first. The spike does not show how a review
  behaves at scale (18 items, where a whole standard has hundreds), on a real document, or on a
  model; and three runs of one model agreeing can share one blind spot. Phase 3 remains
  necessary for that.
- **A side finding.** The soft hyphens in the EARM stand for printed hyphens; removing them joined
  words. The design's text rule was corrected.

The material is kept outside the repository, since the checklist holds ECSS text.

**0.3 Decide the project facts.** Copyright holder and licence for the headers, and the "not
affiliated" wording. The names are fixed in design section 3.4; check that `standards-sage` on
GitHub and `StandardsSage.Tools` on NuGet are free, and rename the repository.

**0.4 Check the tool-name limit.** Done on 22 December 2026. The names of design section 3.4
stand. The longest tool is `standardssage_checklist`, 23 characters.

| Client | Full name of a tool | Limit on the full name | Longest name | Source |
|---|---|---|---|---|
| Claude API | as sent by the client | 128 | | API documentation, "Define tools" |
| Claude Code | `mcp__plugin_<plugin>_<server>__<tool>` | 128; a longer name is not sent to the model | 64 | Claude Code documentation, MCP and errors pages |
| Gemini CLI | `mcp_<server>_<tool>` | 63; a longer name is cut in the middle, with a warning | 41 | Gemini CLI source, `mcp-tool.ts` |
| VS Code with Copilot | a prefix from the server, then the tool; the format is not documented | 64; a longer name is cut | about 41, not confirmed | Issue 338895 of `microsoft/vscode`; the documentation is silent |
| Claude Desktop | not documented | 64, by a user's bug report | not known | Bug report only |

- The rule kept, and tested in step 1.11: no tool name, with the Claude Code prefix, exceeds 64
  characters. Claude Code allows more, but 64 is the limit the other clients and several model
  providers apply, and the names already meet it.
- Gemini CLI asks for a server name without an underscore, because it splits the full name on
  the first one. `standardssage` has none.
- Not confirmed from documentation: the prefix VS Code and Claude Desktop add. Both leave more
  than 20 characters to spare if the prefix is built from the server name, as reported. The first
  start in each client (step 7.3, `first-start.yml`, and by hand) settles it.

**0.5 Scaffold the repository.**

- `standards-sage.slnx`, `Directory.Packages.props` (Hypha's versions, plus
  `DocumentFormat.OpenXml`), `NuGet.config`, `.editorconfig`, `.gitattributes`
  (`knowledge/** eol=lf`), `REUSE.toml`, `LICENSE`, `LICENSES/`, `NOTICE`, `CODE_OF_CONDUCT.md`.
- `.gitignore`, from Hypha's, with: `/sources/*/`, `/knowledge/*/`, `/knowledge/editions.json`,
  `/baselines/`, `/toolchain/`, the operation lock files, `bin/` except the top-level one, and
  `*.xlsx`, `*.docx`, `*.pdf` everywhere. `/baselines/` matters most: a project baseline can be
  confidential, and it lands in the working tree when the repository root is used as home.
- `sources/README.md` and `knowledge/README.md`, so both folders are tracked while their contents
  per edition are not.
- Empty projects with their test projects: `StandardsSage.Knowledge`, `StandardsSage.Mcp`, `StandardsSage.Tools`.
- `CLAUDE.md` with the build and test commands and the conventions, adapted from Hypha's.
- `.github/`: `CONTRIBUTING.md`, `SECURITY.md`, the PR and issue templates,
  `copilot-instructions.md`, `dependabot.yml`, and `build-test-sonar.yml` reduced to build, test
  and `reuse lint`.
- The no-standards-text check: a Python script in `.github/scripts/`, run in CI, that fails when
  text of a real standard is found in the repository, with its list of allowed exceptions and its
  own tests beside it, as Hypha's scripts have.

**0.6 Arrange what comes from outside.** These have lead time, so they are asked for now:

| What | Needed for |
|---|---|
| A real tailored baseline from a project | Before phase 2 starts |
| A real verification plan and a second document | Step 3.2 |
| A small model: SysML v2 first, one of another kind when at hand | Step 3.3 |
| A person who knows ECSS, to judge the trial material by hand | Steps 3.2 to 3.4 |
| The NuGet and VS Code marketplace accounts, and the repository name | Phase 7 |

Done when: `dotnet build` and `dotnet test` pass on an empty solution in CI, and the tool names
are confirmed by 0.4 (done).

## Phase 1: review slice

Goal: with a copy of the EARM the user already has, `standards-sage serve` lets an AI client
install the edition, look up and search requirements, and review a document against the clauses
or annex the user names, with a checklist and a check of the finished review that Sage made.

What the slice leaves out on purpose, and where it comes back: automatic download and discovery
(4.3), the search extras and finding standards by topic (4.1), comparison (4.2), a second edition
(4.4), baselines (phase 2), the Word files (phase 5), and the launcher and packaging (phase 7). The design keeps all of
them; only the order of building changes.

**1.1 Layout and manifests.** Copy `HyphaHome`, `ReaderSafeFile`, `KnowledgeLayout` (cut down),
the version manifest types and `ServiceCollectionExtensions`. Write `ISageLayout`,
`SageKnowledgeOptions`, `EditionManifest` (installed editions, default per body, licence
acceptance with date) and `AddSageKnowledge`. Tests: home resolution, manifest round trip,
concurrent-reader safety.

**1.2 ECSS source, import only.** `IStandardsSource`, `EcssSource`, and `EcssCatalog` with the one
known edition (file name and SHA-256 from the appendix). `ImportAsync` copies a file the user
supplies into `sources/`, checks its hash against the catalog and reports an unknown file as
unverified, and refuses without licence acceptance. `FetchAsync`, `DiscoverAsync` and `Owns` are
declared and left for step 4.3.

**1.3 EARM reader.** `IEarmReader` over `DocumentFormat.OpenXml`: workbook to rows, the two data
sheets found by name, the header on the second row, columns found by header text, a clear error
naming a missing sheet or header. That check is also what decides whether an older export can be
installed: it passes or the import is refused. Run it once on one older export and record the
outcome in the appendix. Tests run on a small **synthetic** workbook built in the test (same
sheets and headers, invented text), so no ECSS text is committed; a skip-if-absent test runs on
the real file when it is in `sources/`.

**1.4 Requirements generator.** `ISageGenerator`, `SageBuilder` (copy `KnowledgeBuilder`,
`GenerationResult`, `KnowledgeProgress`), and the normaliser from rows to `RequirementRecord`:

- identity parsing with revision and corrigendum in every spelling the source uses, and the
  combined designation used for folders and addresses;
- `SourceId` as the key, the clause derived from the number, branch and discipline from the
  identifier;
- kind, with `deleted` decided from status and text; `Change`; status from the sheet, with
  `supersededBy` worked out from the designations;
- the stored text and its comparison form, `TextHash`, `Flags`, notes;
- `References` found in the text by pattern and resolved to addresses where the target is in the
  edition;
- the merging of exact duplicate rows, and the `generation-report.json` with its check that rows
  read equal records written plus rows merged.

It writes `standards.json` and a `requirements.json` per standard through source-generated JSON
contexts, with the committed schemas. Tests: every awkward case of the appendix reproduced in the
synthetic workbook (shared number, no number, no text, duplicated rows, each spelling of a
revision, each form of annex number, each invisible character, a soft hyphen between words), the
report's check failing when a row is lost, determinism (two runs, byte for byte), schema
validation.

**1.5 Query layer.** `ISageQuery` with `Standards`, `Standard`, `Requirement` and `Resolve`;
`QueryResult<T>`, `Grounding`, `SageAddress` (the standard, `req`, `id` and `clause` forms of
design section 6.5, with percent-encoding), `DocumentCache` (copy).

- A lookup by number or by `SourceId`. One that misses says whether the standard, the revision or
  the number was not found, and suggests near matches.
- The revision guard of design section 6.6: a named revision that is not installed gives no value
  and the installed ones; no named revision gives the newest active one, named in the answer.
- A deleted requirement is found as `deleted`; a number shared with a placeholder gives the live
  one and mentions the placeholder; a record without text says so.
- A superseded requirement arrives with its `warning` and `supersededBy`.
- The outline of a standard: its clauses and annexes with the number of requirements in each,
  and for each annex the requirements in the body that refer to it.

**1.6 Search.** The `search-index` generator (tokeniser, inverted index, BM25 statistics) and
`ISageQuery.Search` with filters for standard, branch, discipline, kind and status, superseded
standards left out by default, and the `coverage` warning (`weak` with the unmatched terms,
`none`). Each hit carries its address and its clause, so a search leads to a scope for a review.
The neighbours of a hit and finding standards by topic follow in step 4.1. Tests on the synthetic
corpus: ranking, filters, both warnings, determinism of the index file.

Search on the real corpus is measured with ten questions picked by hand, each with the
requirement it should find, kept as numbers only in a local file outside the repository. **Go
when** the expected requirement is among the first ten hits for at least eight of the ten
questions. It is run by hand before phase 1 is called done and after any change to the tokeniser
or the ranking; it is not a tool and not part of CI. On a fail, the tokeniser and ranking are
reworked before phase 2.

**1.7 Checklist.** `ISageQuery.Checklist(standard, issue, revision, clauses, kinds, cursor,
limit)`, where a clause includes its subclauses and no clause means the whole standard:
requirements in document order with number, `SourceId`, kind, text, notes, status and flags, with
`total`, the count of deleted placeholders left out, and stable paging. The baseline argument
arrives in phase 2. Tests: the pages together give every requirement exactly once, also for
overlapping clauses (`5` and `5.2`); a record without text or number is listed and counted; the
same arguments give the same pages.

**1.8 Review check.** `ISageQuery.VerifyReview(scope, items)` (design section 7.4): unknown
requirements, quotes that differ from the stored text in the comparison form, missing and
duplicate items, and the tally against the checklist's total. The findings that need a baseline
arrive in phase 2. Tests on the synthetic corpus, one per kind of finding, one for a clean
review, and one where a quote differs only by a hyphen or a space of another kind and is accepted.

**1.9 Edition operations.** Copy `ReleaseOperationLock`, `ReleaseOperations`, installer, selector
and remover as `IEditionOperations`: install (import, then generate, then make default), use,
remove, each under the lock.

**1.10 Command line.** Copy `Program`, `GlobalOptions`, `JsonOutput`, `ProgressDisplay` and the
hosting. Verbs: `install` (from a file), `import`, `generate`, `list`, `use`, `remove`, `query`
and `serve`. `install` and `import` refuse without `--accept-licence`. `fetch`, `discover` and
`check` follow in step 4.3. Tests parse against the real command tree, as Hypha's do.

**1.11 MCP server.** Copy `Answer`, `ToolRefusals`, `ProgressForwarder` and the server
registration. Seven tools: `standardssage_status`, `standardssage_install` (from a `file`),
`standardssage_standard`, `standardssage_lookup`, `standardssage_search`,
`standardssage_checklist` and `standardssage_verify`. Write `ServerInstructions`, with the review
procedure in short, and the MCP prompt `conformance-review`. Tests: the instructions name exactly
the registered tools; every tool sets its four MCP annotations; no tool name, with the longest
client prefix, exceeds the limit found in 0.4; each tool over an in-memory transport on the
synthetic corpus; a missing edition gives an error that says how to install one.

**1.12 Skills and a local plugin.** `skills/conformance-review`, `skills/requirement-lookup` and
`skills/edition-management`, and a `.claude-plugin/plugin.json` that starts
`dotnet run --project tools/sage-cli/StandardsSage.Tools -- serve` for development, so the slice
runs in Claude Code before any launcher exists. The review skill gives the procedure of design
section 7.3: scope, fetch every page, one verdict per requirement with the quoted requirement and
the evidence location, the coverage statement, the check with `standardssage_verify`, and the
closing note that an engineer confirms. It is written for content of any kind: it warns that a
modelling language may use other terms than ECSS (the SysML v2 verification methods as the
example), and says to use the modelling tool's own server when one is installed, such as Hypha
for SysML v2.

Done when, in Claude Code with the local plugin:

- "Install the ECSS standards from this file" asks for licence acceptance, then installs with
  progress, and `standardssage_status` shows the generation report's totals.
- The review of step 0.2 is repeated through the tools, on the same document: the client fetches
  the checklist itself, gives the same verdicts on the five planted gaps, and
  `standardssage_verify` reports nothing on the finished review.
- "What does ECSS-E-ST-10-02C Rev.1 require for <a requirement number>?" returns the exact text,
  marked as a quotation, with standard, issue, revision, number and the copyright notice.
- "Which ECSS requirements deal with verification planning?" returns ranked hits with addresses,
  and the ten search questions of step 1.6 meet their threshold.
- Asking for a requirement that does not exist says so and invents nothing.
- The generation report on the real workbook matches the counts of the appendix.
- `dotnet test` leaves the working tree clean and needs no network.

## Phase 2: tailoring

Real projects tailor, so a review that ignores the project's baseline answers the wrong question.
Before this phase starts, one real tailored baseline is looked at (the open point of step 0.1), to
confirm that projects fill in the EARM's own three columns.

**Using Sage to make the tailoring is useful too.** Every project goes through the requirements of
each standard it applies, hundreds in some, and decides for each whether it applies, given the kind
of product, the phase and what the customer asks. Much of that is the same in the next project of
that kind. So this phase has two halves: using a tailoring that exists (2.1 and 2.2), and making
one (2.3 and 2.4). Real tailorings of one standard in two projects show what a profile has to hold;
they are read on the user's machine and never committed.

**2.1 Baselines.** `IBaselineReader` whose default mapping is the EARM's own three tailoring
columns (applicability `A`, `M`, `D`, `N`; modified or new text; justification), configurable for
projects that differ; rows matched on standard and `SourceId`; requirements the project added
(`N`); `baseline.json` and its schema; `standards-sage baseline import|list|remove`;
`ISageQuery.Applicability`; the tools `standardssage_applies` and `standardssage_baseline`
(import and remove); baselines listed in `standardssage_status`; the `PROJECT` tier; and the
drift notice when the baseline's edition or text hash differs from the installed one. Tests on a
synthetic tailored workbook.

**2.2 Tailored review.** The baseline argument of the checklist: applicability, modified text and
justification per requirement, requirements marked not applicable still listed, added
requirements listed in their clause, drifted ones marked. In the review check: the baseline's
modified text as the text to compare, the wrong text judged, drifted items, and baseline
conflicts. Tests: one per finding.

**2.3 Profiles.** `profile.json` and its schema, in the ignored folder `profiles/`: entries for a
requirement, a clause or a standard, with a mark (`A`, `M`, `D` or `open`) and a reason; the most
specific entry counts. Saving a finished tailoring as a profile; `standards-sage profile
save|list|remove`; the tool `standardssage_profile`; profiles listed in `standardssage_status`.
Where a standard has a table with the applicability per category, a profile made from it on the
user's machine follows once step 5.3 reads tables. Tests on invented requirements.

**2.4 Making a tailoring.** Starting a project's baseline from one or more profiles, with
requirements left undecided where no profile speaks or two disagree; recording the user's
decisions, each with where it came from; the check of design section 6.7; the export to a workbook
with the EARM's columns. The tools `standardssage_tailor` and `standardssage_tailoring_check`; the
verbs `tailor`, `baseline check` and `baseline export`. Tests: one per finding of the check, and an
export that is imported again gives the same baseline.

**2.5 The tailoring skill.** `skills/tailoring`: how to make a tailoring with the user, in which the
client proposes and the user decides, and how to answer from one. Also the tailored part of the
review skill: a modified requirement is judged against and quoted from the baseline, and cited as
tailored.

Done when: a client answers "does this requirement apply to my project, and why not" from an
imported baseline; a review against a baseline judges the modified text, lists what the
project deleted and added, and passes the review check; and a user tailors a standard for a real
project, starting from a profile, and exports a workbook the check has nothing left to report on.

## Phase 3: trials

The spike was small, tidy and reviewed by the model that wrote it. This phase tries the review on
real material, and takes the decisions that were left open.

**3.1 Finding the annex without titles.** On three or four standards, ask a client to find the
annex that defines a named document, from the outline of step 1.5. Record whether it finds the
right one. If not, reading titles (step 5.2) is done first in phase 5, ahead of the other phases.

**3.2 Document review trial.** Review a real verification plan against the content definition in
ECSS-E-ST-10-02C Rev.1, and a second document against another standard. Check by hand: was every
requirement covered, are the quotes exact, is the evidence where the review says it is, is each
verdict right. Count the verdicts that end as "cannot tell" because a table or figure was
missing. Record what went wrong and adjust the skill.

**3.3 Model review trial.** Review a small model against one clause. The first trial uses a SysML
v2 model with Hypha installed beside Sage, because the client can read its files directly; a
trial on a model of another kind (an ECSS-E-TM-10-25 model, through an export or its tool's
server) follows when one is at hand. Same checks. Find the size at which a review has to be split
by clause, and write that guidance into the skill.

**3.4 Repeatability and decisions.** Run the same review three times and compare the verdicts.
Record how much they differ and for which kind of requirement; this is the evidence for how the
result may be presented to users, and for whether hints (design section 7.5) are worth adding.
With the count of verdicts lost to missing tables from 3.2 and 3.3, decide how early phase 5 comes
among phases 4 to 6.

**Thresholds, fixed before the trials.** A person who knows ECSS judges the material of each
trial by hand first, without seeing the review; that costs about half a day per trial.

| Step | Measure | Go when |
|---|---|---|
| 3.2, 3.3 | Coverage | Every item of the scope gets exactly one verdict |
| 3.2, 3.3 | Quotations | All exact, as the review check reports |
| 3.2, 3.3 | Verdicts right | At least 9 in 10 agree with the engineer's own judgement |
| 3.2, 3.3 | Serious misses | No requirement that is clearly not met is reported as met |
| 3.2, 3.3 | Evidence | For at least 9 in 10 "met" verdicts, the evidence is where the review says it is |
| 3.4 | Agreement | At least 9 in 10 items get the same verdict in all three runs |
| 3.4 | Where runs differ | The differing verdicts are neighbours (met and partly met), never opposites (met and not met) |

A false "met" is the failure that harms a user, which is why serious misses have a threshold of
zero. What follows a fail is also fixed in advance:

| Fails | Then |
|---|---|
| Verdicts right, or serious misses | The review procedure changes before anything else is built: one requirement per call, or a second pass on the "met" verdicts. The trial is then repeated |
| Agreement, or where runs differ | The skill tells the client to run a review twice and to show the items where the runs disagree |
| Coverage, quotations or evidence | The skill and the review check are corrected, and the trial is repeated |

Done when: the trials and the repeatability check are written up in `docs/` with each measure
against its threshold, and the two decisions, on titles and on tables, are recorded in this plan.

## Phase 4: finding things

**4.1 Search extras.** The neighbours of each hit, and `ISageQuery.FindStandards` with its tool
`standardssage_find`. Grouping by body is designed (design section 4.1) and not built, since ECSS
is the only body.

**4.2 Comparison.** `ISageQuery.Compare(from, to)`, each side a standard with issue, revision and
optional edition: pairing on `SourceId`, added, removed, renumbered, changed, with ECSS's own
change status beside each. Tool `standardssage_compare`, verb `standards-sage query compare`.
This step covers two revisions in one edition.

**4.3 Download and discovery.** `FetchAsync` with hash check and progress, page discovery for newer exports, the
verbs `fetch`, `discover` and `check`, the tool `standardssage_editions`, and
`standardssage_install` without a file. Tests against a stub HTTP handler; one `[Explicit]`
`Live` test that really asks ecss.nl.

**4.4 Two editions side by side.** Install a second export; the tools `standardssage_use`,
`standardssage_remove` and `standardssage_resolve`; and `Compare` extended to two editions: what
changed between exports of the same standard revision, the refusal when one edition is not
installed, and the summary of differing standards when no standard is named.

Done when: a client answers "which standards deal with X" and "what changed between Rev.0 and
Rev.1 of this standard", and a second edition answers beside the first.

## Phase 5: the Word files

The EARM has no titles, tables, figures or definitions. The Word versions of the standards supply
them. The order of the three steps follows the decisions of phase 3; the order below is the
default.

**5.1 Reading a standard's Word file.** Extend `EcssSource` to import the Word files, per standard
or as the set ECSS publishes, with the same licence acceptance as the EARM. A Word reader over
OpenXml that accepts all tracked changes before reading, since ECSS Word files contain them and a
reader that ignores them loses inserted text. Match each requirement in the Word file to its EARM
record by `SourceId` where the file prints it, and by number otherwise, and report what could not
be matched. Start with ECSS-E-ST-10-02C Rev.1 only and generalise after it works. Tests on
synthetic Word documents built in the test.

**5.2 Titles.** The titles of standards, clauses and annexes, written to `standards.json` and to
each record's `ClauseTitle`, shown in the outline and used by search and by finding standards.

**5.3 Tables and figures.** A `tables` generator that reads tables and figure captions into a
`tables.json` per standard, with the numbers of the requirements that refer to each, joined by a
lookup at query time and listed with a checklist item, the `table` address form, and
`Unavailable` on answers when a standard's Word file was not read. This is the least predictable
step of the plan.

**5.4 Definitions.** A `definitions` generator that reads the terms and definitions clause into
records of kind `definition` in a `definitions.json` per standard, found by lookup and search,
left out of checklists, with the `def` address form.

Done when: an outline shows titles, a requirement that refers to a table arrives with that table,
"what does ECSS mean by X" returns the definition, and the repeated trial of step 3.2 loses no
verdict to a missing table in the standards whose Word file is read.

## Phase 6: hints

**6.1 Hints.** Short, reviewed notes saying where evidence of a requirement is usually found in a
model of a given kind, tied to the requirement's wording by `TextHash` so that a changed wording
marks the hint as stale (design section 7.5). The format, the folder they are committed in, the
rule that a hint holds no standards text, and their place in a checklist item. They help a
review; they decide nothing.

**6.2 A first set.** Hints for the clauses used in the model trial of step 3.3, written from what
that trial showed, and the trial repeated with them to measure whether they help.

Done when: the repeated trial is written up, with and without hints.

## Phase 7: distribution and release

**7.1 Launcher.** Copy `Hypha.Launcher` and its tests as `StandardsSage.Launcher` (`standards-sage-launch`,
`STANDARDS_SAGE_HOME`, `STANDARDS_SAGE_BIN`, `standardssage_status`), and
`launcher-binaries.yml`, which builds it with NativeAOT on each platform's runner and commits the
result to `bin/`.

**7.2 Tools release.** `release.yml` for `tools-vX.Y.Z`: the NuGet package, self-contained
executables per platform, SBOM, build provenance.

**7.3 Manifests.** `manifest.source.json`, the renderer and `PackageManifestTests`, giving
`.claude-plugin/plugin.json`, `marketplace.json`, `plugin.json`, `mcp.json`,
`gemini-extension.json` and `packaging/mcpb/manifest.json`; `desktop-bundle.yml`;
`first-start.yml`, which starts the released package on a clean runner.

**7.4 VS Code extension.** Copy `extensions/vscode` and `publish-vscode.yml`; new identifiers,
icon and publisher entries.

**7.5 Documentation.** README (what it is, install per client, bring your own copy, the licence
section, what leaves the machine), `tools/README.md` and a README per tool,
`commands/overview.md`, `docs/other-clients.md`, `docs/security-profile/`, `RELEASING.md`,
`CHANGELOG.md`, `CITATION.cff`.

**7.6 Release 1.0.0.** It includes everything in phases 1 to 6.

Done when: on a machine with no .NET installed, installing the plugin and asking a question works
end to end, and the same edition answers in Claude Code, Claude Desktop and VS Code.

## Not planned, and why

Four things that earlier drafts listed as "later" are not part of this plan.

- **Issue D.** ECSS has not published it (checked 19 December 2026). There is nothing to read,
  so it cannot be built. `Kind` already holds its three content types, and an edition of Issue D
  can answer beside Issue C once it exists.
- **Rules.** The design decides that Sage has no rule engine (section 7, decision 5): a rule on a
  model needs a parser and a model core for each kind of model, which is a separate product.
  Adding rules would reverse that decision.
- **Standards of other bodies** (NASA, CCSDS and others). Not of interest for now. The design
  keeps room for them: sources sit behind an interface, an edition belongs to a body, and the
  rule for which edition answers is written down. None of that is built.
- **A shared library with Hypha.** Not of interest for now. The code copied from Hypha stays a
  copy. `NOTICE` records the Hypha commit each copied file was taken from, so fixes can be
  followed.

## Testing approach, all phases

- The tests verify, the CLI generates: no test writes into `knowledge/` or `sources/`, and a test
  run leaves the working tree clean, as in Hypha.
- **No standards text in the repository, tests included.** Fixtures are synthetic workbooks and
  documents with the real structure and invented text. Tests on real files skip when the files are
  absent, so CI is green without them.
- Network tests are `[Explicit]`, category `Live`, never in CI.
- Determinism is tested by generating twice into scratch folders and comparing bytes.
- Every MCP tool has a test over an in-memory transport, and the instructions are tested against
  the registered tools.

## Risks

| Risk | Effect | Response |
|---|---|---|
| The EARM layout changes between exports | The reader breaks | Sheets and columns found by name; one reader class; the catalog pins known exports; the reader's check decides whether an older export installs (1.3) |
| The EARM's own irregularities (shared numbers, rows without number or text, duplicated rows) | A requirement is lost or counted twice, and a checklist total is wrong | No row dropped quietly; the generation report and its check; the test on the real workbook before each release |
| The EARM has no titles and no tables or figures; about 6% of rows refer to one | An outline without titles; a requirement that cannot be judged without its table | The outline shows numbers and counts; a review answers "cannot tell" where a table is needed; the annex lookup of step 1.5; titles and tables from the Word files in phase 5 |
| The licence does not allow this use for some users | No public release, or a narrower one | Keep text local; each user downloads or supplies their own copy and accepts the ECSS licence; acceptance is recorded |
| Issue D changes identifiers or structure | Baselines go stale | Baselines record the edition and text hash, and a lookup reports the drift |
| The ECSS Digital Platform covers plain lookup | Lookup loses value | The distinctive part is conformance review and tailoring; keep lookup thin |
| A review skips requirements or differs between runs | Users trust an incomplete result | The checklist's total and the coverage statement; "cannot tell" over a guess; the repeatability check in 3.4; the result is labelled an assessment |
| A review is too large for one pass | Verdicts get shallow or the review stops early | Scope by clause or annex; the size guidance from 3.3 |
| Word table extraction is unreliable | Step 5.3 overruns and holds up the release | One standard first; answers say when tables are unavailable |
| A profile is applied without thought, and a requirement goes that the project needs | An unsafe or rejected tailoring | Nothing is deleted by default; each mark shows whether it came from a profile or a decision; the check reports deleted requirements others depend on; the user decides |
| The ecss.nl page or links change | Discovery fails | The catalog and `standards-sage import` work without discovery |

## Effort

| Phase | Claude Code | Own time |
|---|---|---|
| 0. Groundwork | Little | The inspection and the spike are done; about half a day remains |
| 1. Review slice | 2 to 3 hours | 2 to 3 days |
| 2. Tailoring | About 2 hours | 2 to 4 days, plus obtaining one or two real tailorings |
| 3. Trials | Little | 2 to 3 days, mostly preparing material and checking verdicts by hand |
| 4. Finding things | 1 to 2 hours | 1 to 2 days |
| 5. The Word files | 3 to 5 hours | 5 to 8 days; tables are the uncertain part |
| 6. Hints | About 1 hour | 2 to 3 days |
| 7. Distribution and release | About 1 hour | 1 to 2 days |

These are rough estimates, informed by Hypha's history: 6 days from first commit to v1.0.0.
With everything in the first release, the total is roughly three to four weeks of your own time, against one to two
weeks for a release with the EARM only; phase 5, the Word files, carries most of the difference
and most of the uncertainty.

## Appendix: the EARM workbook as inspected

Inspected on 21 December 2026. It records structure and counts only, no requirement text.

**The file.** `EARM_ECSS_export(DOORS-v1.0_3Feb2026).xlsx`, 7.6 MB, SHA-256
`6bb28912ac028df00bfcf672b597ec33cc57b83284ac3307e1ab7a78d098b157`. This is the value for the
catalog's pin of edition `ecss-2026-02-03`.

**Sheets.**

| Sheet | Rows of data | Content |
|---|---|---|
| `Current DOORS1.0` | 31,912 | 140 current standards |
| `Superseded DOORS1.0` | 19,348 | 77 superseded revisions |
| `List of Current modules` | 140 | The names of the current standards, as a pivot table with a total row |
| `Information about EARM` | 2 lines | The export date and a remark on the previous export |

No standard is on both data sheets. Both have the same columns, a title cell on row 1, the header
on row 2 and data from row 3. There are no blank rows.

**Columns of the two data sheets.**

| Column | Filled | Holds |
|---|---|---|
| ECSS Source Reference | all | The standard with issue, revision and corrigendum, such as `ECSS-E-ST-10-02C Rev.1` |
| DOORS Project | all | One value per sheet: current or superseded |
| ECSS Req. Identifier | all but 16 | The requirement number, such as `5.2.1a` or `A.2.1<5.2>a` |
| Type | all | Requirement, Recommendation or Permission |
| IE PUID | all | ECSS's own identifier, such as `ECSS-E-ST-10-02_0750290` |
| RCM Version | all but 2 | A number from 1 to 4: the version of the requirement |
| ECSS Change Status | all | Created, Unchanged, Normative Change, Informative Change, Deleted |
| Original requirement | all but 62 | The text; up to 10,811 characters, half of them under 136 |
| Text of Note of Original requirement | about 1 in 5 | The notes, several in one cell |
| 4. Applicability (A/M/D/N) | none | Empty: for the project to fill in |
| 5. Modified or New requirement (full text) | none | Empty |
| 6. Justification | none | Empty |

**What is in it.**

- Standards (`ST`) and adoption notices (`AS`) of the branches E, Q, M, S, U and I. No handbooks
  and no technical memoranda.
- Types in the current sheet: 29,946 requirements, 1,065 recommendations, 901 permissions.
- Annexes: about 4,000 current rows, 3,538 of them in the form `A.2.1<5.2>a` that the annexes
  defining a document's content use. ECSS-E-ST-10-02C Rev.1 has 192 rows: 129 in clause 5 and 63
  in annexes A to F.
- Deleted placeholders: 515 current and 189 superseded rows, with a text such as `<<deleted>>`,
  in about ten variants, some saying where the requirement went.
- Rows are in document order.
- The IE PUID follows a requirement through revisions: 10,646 identifiers occur in two to four
  revisions; 335 of them change number between revisions and 5,480 change text.

**What is not in it.** Titles of standards and clauses, a clause column, definitions, tables and
figures (about 6% of current rows refer to one), discipline titles, and a link from a superseded
standard to its successor.

**Irregularities the generator must handle.**

| Irregularity | Count | Handling |
|---|---|---|
| Rows sharing a standard and a number | 566 groups current, 3 superseded | 563 are one standard, ECSS-Q-ST-70-12C Rev.1, whose rows appear twice with the same PUID: merge. The others are a deleted placeholder and a live requirement: keep both, flag `shared-number` |
| Rows with no number | 12 current, 4 superseded | Keep, flag `no-number`, reachable by `SourceId` |
| Rows with no text | 1 current, 61 superseded (60 in one standard) | Keep, flag `no-text` |
| Spellings of a revision | `Rev.1`, `Rev. 2`, `Rev.1 Corr.1`, `Corr.1` | Read all, write one |
| Deleted placeholders marked Unchanged | a few | Decide `deleted` from the text as well as the status |
| A PUID whose prefix is another standard's | 1 row | Keep the row under the standard it is listed in |
| Malformed numbers | a few, such as a stray dot | Keep as written |
| Invisible and typographic characters in the text | about 29,000 non-breaking spaces, 1,200 non-breaking hyphens, 440 soft hyphens, curly quotes; stray spaces at the ends of 4,300 texts; line breaks in 7,200; tabs in 3,900 | The stored text and the comparison form of design section 5.2. The soft hyphens stand for printed hyphens ("on-board" 81 times, "review-of-design") and become hyphens; removing them joins the words |
| Notes | Several per cell, numbered `NOTE 1`, `NOTE 2`; in the superseded sheet the same column also holds expected-output statements | Split on the markers; keep what does not fit as one note |

**Not checked.** Whether older exports have the same layout, and how the workbook marks rich
text such as subscripts.
