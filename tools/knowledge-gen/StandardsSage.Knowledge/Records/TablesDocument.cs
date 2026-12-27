// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System.Collections.Generic;

    /// <summary>
    /// The content of a <c>tables.json</c>: the tables and figures of one standard, from its Word file.
    /// </summary>
    public sealed record TablesDocument
    {
        /// <summary>The version of the document's shape.</summary>
        public const string CurrentSchemaVersion = "1.0.0";

        /// <summary>Gets the version of the document's shape.</summary>
        public required string SchemaVersion { get; init; }

        /// <summary>Gets the edition.</summary>
        public required string Edition { get; init; }

        /// <summary>Gets the designation of the standard.</summary>
        public required string Designation { get; init; }

        /// <summary>Gets the tables and figures, in the order of the standard.</summary>
        public required IReadOnlyList<TableRecord> Tables { get; init; }

        /// <summary>Gets the references to a table or figure that is not among them, in the order of the requirements.</summary>
        public required IReadOnlyList<TableReference> NotFound { get; init; }
    }
}
