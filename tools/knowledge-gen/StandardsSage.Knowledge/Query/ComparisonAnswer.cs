// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>
    /// A page of what differs between two revisions of a standard, or in one revision between two editions. The counts are of all
    /// pages together.
    /// </summary>
    public sealed record ComparisonAnswer
    {
        /// <summary>Gets the designation of the older revision.</summary>
        public required string From { get; init; }

        /// <summary>Gets the edition that revision is taken from.</summary>
        public required string FromEdition { get; init; }

        /// <summary>Gets the designation of the newer revision; the same one when two editions are compared.</summary>
        public required string To { get; init; }

        /// <summary>Gets the edition that revision is taken from.</summary>
        public required string ToEdition { get; init; }

        /// <summary>Gets how many requirements differ.</summary>
        public required int Total { get; init; }

        /// <summary>Gets how many only the newer side has.</summary>
        public required int Added { get; init; }

        /// <summary>Gets how many only the older side has.</summary>
        public required int Removed { get; init; }

        /// <summary>Gets how many have another number. Some of them have changed too.</summary>
        public required int Renumbered { get; init; }

        /// <summary>Gets how many have another text, other notes or another kind.</summary>
        public required int Changed { get; init; }

        /// <summary>Gets how many the source marks as changed or deleted although nothing differs here; 0 between two editions.</summary>
        public required int MarkedOnly { get; init; }

        /// <summary>Gets how many are the same in both. They are not in the total.</summary>
        public required int Unchanged { get; init; }

        /// <summary>Gets the position of the first item of this page, from 1; 0 when there are no items.</summary>
        public required int Position { get; init; }

        /// <summary>
        /// Gets the items of this page, in the order of the newer side. One that was removed comes after the one it followed.
        /// </summary>
        public required IReadOnlyList<ComparisonItem> Items { get; init; }

        /// <summary>Gets what to ask the next page with; <c>null</c> on the last one.</summary>
        public required string? NextCursor { get; init; }

        /// <summary>Gets what the reader must know, such as that requirements were paired by their wording.</summary>
        public required IReadOnlyList<string> Warnings { get; init; }

        /// <summary>Gets the copyright notice that goes with the text.</summary>
        public required string Copyright { get; init; }
    }
}
