// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>
    /// The check of a finished review against its checklist. It checks the form, not the judgement: it cannot
    /// say whether a verdict is right.
    /// </summary>
    public sealed record ReviewCheck
    {
        /// <summary>Gets the designation of the standard, with the issue and revision that answered.</summary>
        public required string Standard { get; init; }

        /// <summary>Gets a value indicating whether nothing is wrong.</summary>
        public bool IsClean => this.Findings.Count == 0;

        /// <summary>Gets how many requirements the scope holds.</summary>
        public required int Total { get; init; }

        /// <summary>
        /// Gets how many requirements of the scope have each verdict. Each requirement counts once, with its first
        /// verdict, so the numbers and the missing requirements add up to the total.
        /// </summary>
        public required IReadOnlyDictionary<ReviewVerdict, int> Tally { get; init; }

        /// <summary>Gets what is wrong: first by item of the review, then the missing requirements in the order of the standard.</summary>
        public required IReadOnlyList<ReviewFinding> Findings { get; init; }

        /// <summary>Gets what the reader must know, such as that the standard is superseded.</summary>
        public required IReadOnlyList<string> Warnings { get; init; }

        /// <summary>Gets the copyright notice that goes with the text.</summary>
        public required string Copyright { get; init; }
    }
}
