---
name: requirement-lookup
description: "Find and quote requirements of an engineering standard, starting with ECSS: what a requirement says, which requirements deal with a topic, what a standard holds, or whether a revision is still in force. Use when the user names a standard or requirement (such as ECSS-E-ST-10-02C, or requirement 5.2.1a), or asks what ECSS requires, says or recommends about something. To review a document or model against a standard, use conformance-review instead."
---

# Requirement lookup

Answer from the tools of the **standardssage** MCP server, never from memory: standards are revised, and
a requirement that is remembered is often of another revision, or was never there. The tools are named
here without the prefix a client adds.

## Which tool

| The user asks | Tool | Arguments |
| --- | --- | --- |
| What a requirement says | `standardssage_lookup` | `standard`, `number` |
| Which requirements deal with a topic | `standardssage_search` | `text`; to narrow it `standard` or `status`, not both, and `branch`, `discipline`, `kind` |
| What a standard holds, or which revision is in force | `standardssage_standard` | `standard` |
| Which standards there are | `standardssage_standard` | `branch`, `discipline`, `status` |
| Every requirement of a clause or annex | `standardssage_checklist` | `standard`, `clauses` |

When no edition is installed, the tools say so: use the `edition-management` skill.

## Quoting

- Quote the `text`, and the `notes` when they matter, word for word and marked as a quotation. Keep your
  own explanation outside it.
- With each quotation give the `citation`, which names the standard, issue, revision and requirement
  number, and the `copyright` notice. One notice is enough for several quotations.
- An `excerpt` of a search hit can be shortened, so it is no quotation. Look the requirement up first.
- Pass on every one of the `warnings`, such as that the standard is superseded. When `flags` is not
  empty, the source itself is incomplete or contradictory there: say so, and point to the standard.
- Say what it is when it is no requirement: `kind` can also be a recommendation, a permission or a
  definition.

## Searching

The search matches words, not meaning.

1. Search with the terms a standard would use, not with the user's sentence.
2. When `coverage` is weak or none, or `unmatched` names what was asked for, search again with synonyms.
   Do so two or three times before you say that nothing was found.
3. The hits are the best matches, not everything. Say so when the user asks for all of them, and use the
   checklist of the clause or standard where they are.

## When something is not found

A `miss` says what was not found and what is near. Tell the user, and offer the suggestions as
suggestions. Never answer with a neighbouring requirement as if it were the one asked for, and never make
up a number or a text. That a tool finds nothing does not show that the standard is silent: the figures
and tables of the standards, and their introductory text, are not in the knowledge base.
