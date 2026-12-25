// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>What a query did not find, and what comes near.</summary>
    /// <param name="Reason">What was not found.</param>
    /// <param name="Message">The same in words, fit to show a user as it is.</param>
    /// <param name="Suggestions">
    /// What can be asked for instead, in the form the query takes: editions, standards, revisions or numbers.
    /// They are for the user to choose from and to read, not an answer.
    /// </param>
    public sealed record Miss(MissReason Reason, string Message, IReadOnlyList<string> Suggestions);
}
