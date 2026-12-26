// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    /// <summary>A clause in an outline. What its subclauses hold counts too, as in a review of the clause.</summary>
    /// <param name="Number">The number, such as <c>5.2.1</c>.</param>
    /// <param name="Title">The title; <c>null</c> when it is not known.</param>
    /// <param name="Requirements">How many requirements, recommendations and permissions it holds.</param>
    /// <param name="Deleted">How many placeholders of deleted requirements it holds besides those.</param>
    public sealed record OutlineClause(string Number, string? Title, int Requirements, int Deleted);
}
