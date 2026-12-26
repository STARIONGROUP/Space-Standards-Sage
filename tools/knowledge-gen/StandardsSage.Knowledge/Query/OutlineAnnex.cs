// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>An annex in an outline.</summary>
    /// <param name="Number">The letter.</param>
    /// <param name="Title">The title, which often is the document it defines; <c>null</c> when it is not known.</param>
    /// <param name="Requirements">How many requirements, recommendations and permissions it holds.</param>
    /// <param name="Deleted">How many placeholders of deleted requirements it holds besides those.</param>
    /// <param name="ReferredToBy">
    /// The numbers of the requirements in the body of the standard that refer to the annex. They tell what the
    /// annex is for: the requirement that asks for a document names the annex that defines it.
    /// </param>
    /// <param name="Clauses">The clauses of the annex.</param>
    public sealed record OutlineAnnex(
        string Number,
        string? Title,
        int Requirements,
        int Deleted,
        IReadOnlyList<string> ReferredToBy,
        IReadOnlyList<OutlineClause> Clauses);
}
