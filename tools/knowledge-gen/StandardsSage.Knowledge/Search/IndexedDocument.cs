// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Search
{
    using StandardsSage.Knowledge.Records;

    /// <summary>A requirement in the index.</summary>
    /// <param name="Id">The source's own identifier.</param>
    /// <param name="Kind">What it is.</param>
    /// <param name="Length">How many terms its text and notes have.</param>
    /// <param name="Clause">Its clause, counted through all standards from 0.</param>
    internal sealed record IndexedDocument(string Id, RequirementKind Kind, int Length, int Clause);
}
