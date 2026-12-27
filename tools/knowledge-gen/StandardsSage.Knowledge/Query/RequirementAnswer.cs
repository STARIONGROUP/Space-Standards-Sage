// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// What one requirement says, with what is needed to cite it. The parts are kept apart, so a client can
    /// keep the quotation apart from the rest.
    /// </summary>
    public sealed record RequirementAnswer
    {
        /// <summary>Gets the citation, such as <c>ECSS-E-ST-10-02C Rev.1, requirement 5.2.1a</c>.</summary>
        public required string Citation { get; init; }

        /// <summary>Gets the address that names exactly this record.</summary>
        public required string Address { get; init; }

        /// <summary>Gets the designation of the standard, with the issue and revision that answered.</summary>
        public required string Standard { get; init; }

        /// <summary>Gets the number; <c>null</c> when the source gives none.</summary>
        public required string? Number { get; init; }

        /// <summary>Gets the source's own identifier.</summary>
        public required string SourceId { get; init; }

        /// <summary>Gets what the record is.</summary>
        public required RequirementKind Kind { get; init; }

        /// <summary>Gets the text, verbatim; empty when the source gives none.</summary>
        public required string Text { get; init; }

        /// <summary>Gets the notes, verbatim.</summary>
        public required IReadOnlyList<string> Notes { get; init; }

        /// <summary>Gets the clause or annex the requirement sits in.</summary>
        public required string? Clause { get; init; }

        /// <summary>
        /// Gets the titles of the clause and of those above it, from the top: they tell what it is about. A title that is
        /// not known is left out.
        /// </summary>
        public required IReadOnlyList<ClauseTitle> Titles { get; init; }

        /// <summary>Gets what the source says this revision did to the requirement.</summary>
        public required RequirementChange? Change { get; init; }

        /// <summary>Gets the status of the standard.</summary>
        public required StandardStatus Status { get; init; }

        /// <summary>Gets the designation of the newest later revision, for a superseded standard.</summary>
        public required string? SupersededBy { get; init; }

        /// <summary>Gets what the source left incomplete.</summary>
        public required IReadOnlyList<RequirementFlag> Flags { get; init; }

        /// <summary>Gets what the reader must know before relying on the text, such as that the standard is superseded.</summary>
        public required IReadOnlyList<string> Warnings { get; init; }

        /// <summary>Gets what the text and the notes point to. This was matched in the text, so it is derived.</summary>
        public required IReadOnlyList<Reference> References { get; init; }

        /// <summary>
        /// Gets the tables and figures that the text and the notes refer to, and a table right after the requirement. A large
        /// one is given in part. The warnings name those that are not here.
        /// </summary>
        public required IReadOnlyList<TableAnswer> Tables { get; init; }

        /// <summary>Gets the copyright notice that goes with the text.</summary>
        public required string Copyright { get; init; }
    }
}
