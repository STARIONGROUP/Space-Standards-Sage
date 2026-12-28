---
name: requirement-lookup
description: "Find and quote requirements of an engineering standard, starting with ECSS: what a requirement says, which requirements or standards deal with a topic, what a term means, what a standard holds, whether a revision is still in force, or what changed between two revisions. Use when the user names a standard or requirement (such as ECSS-E-ST-10-02C, or requirement 5.2.1a), or asks what ECSS requires, says, recommends or means by something. To review a document or model against a standard, use conformance-review instead."
---

# Requirement lookup

Answer from the tools of the **standardssage** MCP server, never from memory: standards are revised, and
a requirement that is remembered is often of another revision, or was never there. The tools are named
here without the prefix a client adds.

## Which tool

| The user asks | Tool | Arguments |
| --- | --- | --- |
| What a requirement says | `standardssage_lookup` | `standard`, `number` |
| Which requirements, tables or definitions deal with a topic | `standardssage_search` | `text`; to narrow it `standard` or `status`, not both, and `branch`, `discipline`, `kind` |
| Which standards deal with a topic | `standardssage_find` | `topic`; to narrow it `branch`, `discipline` |
| What a term means | `standardssage_term` | `term`; and `standard` when the question is about one standard |
| What a table or figure holds | `standardssage_resolve` | `address`; for the rest of a large table `row` |
| What a standard holds, or which revision is in force | `standardssage_standard` | `standard` |
| What changed between two revisions of a standard | `standardssage_compare` | `from`, the older one; `to`, or nothing for the one in force |
| Whether the text of a revision differs between two installed editions | `standardssage_compare` | `from`, the revision with its issue, such as ECSS-E-ST-40C; `fromEdition`, the older edition; `edition`, or nothing for the default one |
| Which standards there are | `standardssage_standard` | `branch`, `discipline`, `status` |
| Every requirement of a clause or annex | `standardssage_checklist` | `standard`, `clauses` |

When no edition is installed, the tools say so: use the `edition-management` skill.

## Quoting

- Quote the `text`, and the `notes` when they matter, word for word and marked as a quotation. Keep your
  own explanation outside it.
- With each quotation give the `citation`, which names the standard, issue, revision and requirement
  number, and the `copyright` notice. One notice is enough for several quotations.
- An `excerpt` of a search hit can be shortened, so it is no quotation. Look the requirement up first, or read
  the table with `standardssage_resolve`.
- A lookup has in `tables` the tables and figures the requirement refers to. Quote the cells that matter
  with their headings and units, and give the `citation` of the table. A large table comes in parts: when
  `nextRow` is not null, ask `standardssage_resolve` for the `address` with that `row` before you say that
  something is not in the table.
- A mark such as `[picture]` or `[formula]` stands for what could not be read, and of most figures only the
  caption is known. Never guess what is there: send the user to the standard.
- Pass on every one of the `warnings`, such as that the standard is superseded. When `flags` is not
  empty, the source itself is incomplete or contradictory there: say so, and point to the standard.
- When a warning says that the source can have lost a symbol, a value or a unit in the text can be wrong.
  Quote the text as it is, and say right beside it what the Word file has, as the warning gives it.
- Say what it is when it is no requirement: `kind` can also be a recommendation or a permission.

## Meaning of a term

- Standards can define the same term differently, each for its own subject. When several answer, give the one of
  the standard the user works with, or else that of the glossary, and say that the others exist.
- With a `standard`, the answer can come from another one whose terms apply to it. The `warnings` say so: pass
  that on.
- A definition that has a `group` can be meant for that subject only. Name it. When `source` is not null, the
  standard took the wording from that document.
- A `miss` can also mean that the glossary, or another standard, is not imported: its `message` names the ones
  that are missing. Pass that on. Only when it names none can you say that the imported standards do not define
  the term. Never write a definition yourself as if it were one of theirs.

## Searching

The search matches words, not meaning.

1. Search with the terms a standard would use, not with the user's sentence.
2. When `coverage` is weak or none, or `unmatched` names what was asked for, search again with synonyms.
   Do so two or three times before you say that nothing was found.
3. The hits are the best matches, not everything. Say so when the user asks for all of them, and use the
   checklist of the clause or standard where they are.
4. A requirement often makes sense only with the ones beside it. A hit names them in `previous` and `next`:
   look them up when it refers to something it does not name, such as "these tests".
5. `standardssage_find` gives standards, each with the `clauses` that write most about the topic. Say that a
   listed standard deals with the topic, and not that it applies: the project decides that. The last ones can
   mention it only in passing, so look at `matched` and at the titles before you name one.

## Comparing two revisions

`standardssage_compare` gives the counts, and in pages the requirements that differ, with both texts.

1. Start with the counts and the `warnings`. For "what changed" in general, summarise and name the changes that
   matter most; for every change, ask for the pages until `nextCursor` is null.
2. `differences` is what Sage finds in the texts, and `change` is what the standard says of itself. Where they
   disagree, give both. With `marked-only` nothing differs in the words: look at the tables the
   requirement refers to, and when `change` is `deleted`, say that the text is still there.
3. When `pairedBy` is `wording`, the standard gave the requirement another identifier. Say that they seem to
   be the same requirement. When a requirement counts as removed, look whether a similar one was added.
4. It does not compare tables, figures and definitions. Say so when the user asks for every change.

Between two editions, first see whether `from` and `to` of the answer are the same revision. When they are, `change`
is null: say that the published text of that revision differs, and not that the standard was revised. When they are
not, as can happen when no issue was given, the standard was revised in between: say so.

## When something is not found

A `miss` says what was not found and what is near. Tell the user, and offer the suggestions as
suggestions. Never answer with a neighbouring requirement as if it were the one asked for, and never make
up a number or a text. That a tool finds nothing does not show that the standard is silent: the images in
the standards and their introductory text are not in the knowledge base, and neither are the tables and
definitions of a standard whose Word file is not imported. `withoutTables` counts those standards in a search.
