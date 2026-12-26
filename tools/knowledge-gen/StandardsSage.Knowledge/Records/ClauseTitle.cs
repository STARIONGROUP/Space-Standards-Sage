// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    /// <summary>The title of a clause or annex.</summary>
    /// <param name="Number">The number of the clause, or the letter of the annex.</param>
    /// <param name="Title">The title.</param>
    public sealed record ClauseTitle(string Number, string Title);
}
