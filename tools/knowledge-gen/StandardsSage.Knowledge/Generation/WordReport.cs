// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Generation
{
    using System.Collections.Generic;

    /// <summary>
    /// How well the Word files of an edition fit its requirements. It holds numbers of requirements, and no text.
    /// </summary>
    public sealed record WordReport
    {
        /// <summary>The version of the shape of this document.</summary>
        public const string CurrentSchemaVersion = "1.0.0";

        /// <summary>Gets the version of the shape.</summary>
        public required string SchemaVersion { get; init; }

        /// <summary>Gets the edition.</summary>
        public required string Edition { get; init; }

        /// <summary>Gets the standards that have a Word file, in order.</summary>
        public required IReadOnlyList<WordStandard> Standards { get; init; }

        /// <summary>Gets the current standards that have none, in order.</summary>
        public required IReadOnlyList<string> Missing { get; init; }
    }
}
