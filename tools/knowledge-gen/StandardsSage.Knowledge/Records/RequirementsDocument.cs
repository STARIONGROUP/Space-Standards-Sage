// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System.Collections.Generic;

    /// <summary>
    /// The content of a <c>requirements.json</c>: the requirements of one revision of a standard.
    /// </summary>
    public sealed record RequirementsDocument
    {
        /// <summary>The version of the document's shape.</summary>
        public const string CurrentSchemaVersion = "1.0.0";

        /// <summary>Gets the version of the document's shape.</summary>
        public string SchemaVersion { get; init; } = CurrentSchemaVersion;

        /// <summary>Gets the edition.</summary>
        public required string Edition { get; init; }

        /// <summary>Gets the designation of the standard.</summary>
        public required string Designation { get; init; }

        /// <summary>
        /// Gets the titles of the clauses and annexes that hold requirements, and of those above them, in the order of the
        /// standard. A title that is not known is not in it, so it is empty until the Word file is read.
        /// </summary>
        public required IReadOnlyList<ClauseTitle> Clauses { get; init; }

        /// <summary>Gets the requirements, in the order of the standard.</summary>
        public required IReadOnlyList<RequirementRecord> Requirements { get; init; }
    }
}
