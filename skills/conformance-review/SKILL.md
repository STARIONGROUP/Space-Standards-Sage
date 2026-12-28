---
name: conformance-review
description: "Review a document, model, plan or design against every requirement of an engineering standard, starting with ECSS, or of the clauses and annexes named: one verdict per requirement, with the requirement quoted and the evidence located. Use when the user asks whether something conforms to, complies with or covers a standard, asks for a gap analysis or compliance matrix, or wants to know what is missing from a document or model."
---

# Conformance review

Give one verdict for **every** requirement in scope. The tools of the **standardssage** MCP server give
the complete list at the start and check the result at the end; judging is your work. The tools are named
here without the prefix a client adds.

## 1. Settle the scope

- The **material**: read all of it before you judge anything. When it is long, make sure that you have
  every part.
- **No standard named**: ask which ones the project has to follow, since a contract or a tailoring settles
  that. When the user does not know, call `standardssage_find` with the `topic` of the material, and propose
  one or two with the reason for each. That a standard is listed does not make it applicable, so let the
  user choose.
- The **standard**: call `standardssage_standard` with `standard`. Tell the user which issue and revision
  answers. When it is superseded, or is another revision than the material refers to, ask which one to
  use.
- The **clauses or annexes**: a document is usually reviewed against the annex that defines its content,
  not against the whole standard. The title of an annex in the outline often is the name of the document
  it defines. When there are no titles, each annex lists in `referredToBy` the requirements that refer to
  it: the one that asks for a document names the annex that defines it. Read those with
  `standardssage_lookup`, or look for the subject with `standardssage_search`. Propose a scope and
  let the user confirm it. Say how many
  requirements it holds.

When the user already named the scope, do not ask again.

## 2. Fetch the whole checklist

Call `standardssage_checklist` with the `standard` and the `clauses`. While `nextCursor` is not null, call
it again with that value as `cursor` and with the same scope. You need as many requirements as `total`
says before you go on. Never fill in a requirement from memory.

The `tables` of each page are the tables and figures its items refer to, and each item names its own by
`address`. When `nextRow` of one is not null, get the rest with `standardssage_resolve`.

## 3. Judge each requirement

| Verdict | When |
| --- | --- |
| `met` | The evidence shows that it is met |
| `partly-met` | Some of what it asks for is there. Say what is missing |
| `not-met` | You searched all of the material, and the evidence is absent or contradicts it |
| `cannot-tell` | It cannot be judged from the material, such as a requirement on a process, or on a document you do not have |
| `not-applicable` | Only when the user or the project says that it does not apply. Give their reason |

- Take a requirement apart when it asks for several things: each has to be there for `met`.
- Look for the substance, not for the words. Material can meet a requirement in other terms, under
  another heading, or in several places together.
- A mention is not evidence. A title, a promise or a reference shows that something is met only when that
  is all the requirement asks for.
- When the material refers to another document you do not have, say so. Whether that is enough depends on
  what the requirement asks: to be described here, or to exist.
- When a requirement refers to a table, judge against the values in it. When it is in `missingTables`, or
  the verdict depends on a part that could not be read, such as a `[picture]`, the verdict is `cannot-tell`:
  name the table that has to be read in the standard.
- When a verdict turns on what a term means, look it up with `standardssage_term` and the `standard`
  under review. The everyday meaning can be wider or narrower.
- Prefer `cannot-tell` to a guess.
- A recommendation that is not followed is `not-met`, but it is no nonconformance: say so in the reason.
- A permission is `met` whether it is used or not, since it cannot be violated. Say which of the two it is.
- When a requirement has `flags`, the source is incomplete there. Say that the standard itself has to be
  read.
- When `symbolDifferences` is not empty, the text lost a symbol: `source` is what the text has, and `word`
  what the Word file of the standard has. A letter W can be an ohm, and an m a micro sign. When the verdict
  depends on it, the verdict is `cannot-tell`: give both versions, and name what has to be read in the
  standard.

With each verdict give:

1. the requirement: its number, and its `text` word for word, marked as a quotation;
2. the evidence: the section, page, table, element name, or file and line. For `not-met`, what you
   searched;
3. the reason, in a sentence or two of your own.

When you find something that is wrong in the material but not against a requirement, such as a
contradiction, report it apart from the verdicts.

## 4. Check the review

Call `standardssage_verify` with the same scope and with `items`: one for each requirement, with
`requirement`, `verdict` and `quote`. As `requirement` give the number, or the `sourceId` when the number is
missing or shared.
Correct what `findings` reports and call it again, until `isClean` is true. It checks that no requirement is
missing, invented or misquoted. It cannot tell whether a verdict is right.

## 5. Report

1. The gaps first: the requirements that are not met or partly met, and what is missing for each. List the
   recommendations that are not followed apart from them.
2. The whole table, in the order of the standard, with every requirement in scope.
3. The coverage: how many requirements were in scope, and how many got each verdict. The numbers have to
   add up to `total`.
4. The citation of the standard with issue and revision, its `copyright` notice, and every one of the
   `warnings`.
5. That this is an assessment for an engineer to confirm, not a statement of conformance.

## Large scopes

With more than about a hundred requirements, work page by page: judge one page, write its rows to a file
or to the answer, then fetch the next. Do not shorten the reasoning or merge requirements towards the end.
Verify all items together when you are done. When it cannot be finished, say which requirements were not
judged.

## Models

A review of a model is the same, with these differences.

- When the modelling tool or language has an MCP server of its own, read the model with that, such as
  Hypha for the meaning of SysML v2 and KerML. Do not guess what an element means from its name.
- Give the qualified name of the element as evidence, with file and line for a textual model.
- **The language can use other terms than the standard.** In SysML v2 the verification methods are
  `inspect`, `analyze`, `demo` and `test`. ECSS has test, analysis, review of design and inspection: it
  counts a demonstration as a test, and SysML v2 has no method for a review of design. So map the terms,
  and say how you mapped them, before you call something missing.
- What a model does not hold can be in a document. When you only have the model, that is `cannot-tell`
  unless the requirement is about the model.
