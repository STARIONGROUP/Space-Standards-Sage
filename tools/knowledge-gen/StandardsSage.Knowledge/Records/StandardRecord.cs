// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System.Collections.Generic;

    /// <summary>
    /// One revision of a standard.
    /// </summary>
    public sealed record StandardRecord
    {
        /// <summary>Gets the designation, which names the standard's folder and is used in addresses.</summary>
        public required string Designation { get; init; }

        /// <summary>Gets the standard without its issue, such as <c>ECSS-E-ST-10-02</c>.</summary>
        public required string Standard { get; init; }

        /// <summary>Gets the issue, such as <c>C</c>.</summary>
        public required string Issue { get; init; }

        /// <summary>Gets the revision, or 0 when there is none.</summary>
        public required int Revision { get; init; }

        /// <summary>Gets the corrigendum, or 0 when there is none.</summary>
        public required int Corrigendum { get; init; }

        /// <summary>Gets the title; <c>null</c> until the Word file is read.</summary>
        public string? Title { get; init; }

        /// <summary>Gets the branch, such as <c>E</c>; <c>null</c> for a body without branches.</summary>
        public required string? Branch { get; init; }

        /// <summary>Gets the discipline, such as <c>E-10</c>; <c>null</c> for a body without disciplines.</summary>
        public required string? Discipline { get; init; }

        /// <summary>Gets the status.</summary>
        public required StandardStatus Status { get; init; }

        /// <summary>
        /// Gets the designation of the newest later revision in the edition, for a superseded standard;
        /// <c>null</c> when the edition holds none.
        /// </summary>
        public required string? SupersededBy { get; init; }

        /// <summary>Gets how many records there are of each kind that occurs.</summary>
        public required IReadOnlyDictionary<RequirementKind, int> Counts { get; init; }
    }
}
