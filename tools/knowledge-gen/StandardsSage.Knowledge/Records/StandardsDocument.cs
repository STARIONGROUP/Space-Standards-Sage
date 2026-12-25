// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System.Collections.Generic;

    /// <summary>
    /// The content of a <c>standards.json</c>: every standard of an edition.
    /// </summary>
    public sealed record StandardsDocument
    {
        /// <summary>The version of the document's shape.</summary>
        public const string CurrentSchemaVersion = "1.0.0";

        /// <summary>Gets the version of the document's shape.</summary>
        public string SchemaVersion { get; init; } = CurrentSchemaVersion;

        /// <summary>Gets the edition.</summary>
        public required string Edition { get; init; }

        /// <summary>Gets the standards, by standard and then from old to new.</summary>
        public required IReadOnlyList<StandardRecord> Standards { get; init; }
    }
}
