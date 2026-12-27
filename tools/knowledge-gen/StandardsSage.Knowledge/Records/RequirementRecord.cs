// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System.Collections.Generic;

    /// <summary>
    /// One requirement of one revision of a standard. Its key is that revision and <see cref="SourceId"/>:
    /// a number can be missing or shared.
    /// </summary>
    public sealed record RequirementRecord
    {
        /// <summary>Gets the standard without its issue, such as <c>ECSS-E-ST-10-02</c>.</summary>
        public required string Standard { get; init; }

        /// <summary>Gets the issue, such as <c>C</c>.</summary>
        public required string Issue { get; init; }

        /// <summary>Gets the revision, or 0 when there is none.</summary>
        public required int Revision { get; init; }

        /// <summary>Gets the corrigendum, or 0 when there is none.</summary>
        public required int Corrigendum { get; init; }

        /// <summary>Gets the number printed in the standard, such as <c>5.2.1a</c>.</summary>
        public required string? Number { get; init; }

        /// <summary>Gets the source's own identifier, which stays the same through the revisions.</summary>
        public required string SourceId { get; init; }

        /// <summary>Gets what the record is.</summary>
        public required RequirementKind Kind { get; init; }

        /// <summary>Gets the text, in the form of <see cref="TextForm.Stored"/>; empty when the source has none.</summary>
        public required string Text { get; init; }

        /// <summary>Gets the hash of the wording, from <see cref="TextForm.Hash"/>.</summary>
        public required string TextHash { get; init; }

        /// <summary>Gets the clause or annex the requirement sits in, derived from the number.</summary>
        public required string? Clause { get; init; }

        /// <summary>Gets the title of the clause; <c>null</c> until the Word file is read.</summary>
        public string? ClauseTitle { get; init; }

        /// <summary>Gets the status of the standard.</summary>
        public required StandardStatus Status { get; init; }

        /// <summary>Gets what the source says this revision did to the requirement.</summary>
        public required RequirementChange? Change { get; init; }

        /// <summary>Gets what the source left incomplete, in the order of <see cref="RequirementFlag"/>.</summary>
        public required IReadOnlyList<RequirementFlag> Flags { get; init; }

        /// <summary>
        /// Gets where the Word file has a symbol that the text or the notes lack; empty until that file is read.
        /// </summary>
        public required IReadOnlyList<SymbolDifference> SymbolDifferences { get; init; }

        /// <summary>Gets the notes, each with its marker as printed.</summary>
        public required IReadOnlyList<string> Notes { get; init; }

        /// <summary>Gets what the text and the notes point to, in the order they do.</summary>
        public required IReadOnlyList<Reference> References { get; init; }
    }
}
