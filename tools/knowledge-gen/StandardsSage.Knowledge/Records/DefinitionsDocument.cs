// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System.Collections.Generic;

    /// <summary>
    /// The content of a <c>definitions.json</c>: the terms that one standard defines, from its Word file.
    /// </summary>
    public sealed record DefinitionsDocument
    {
        /// <summary>The version of the document's shape.</summary>
        public const string CurrentSchemaVersion = "1.0.0";

        /// <summary>Gets the version of the document's shape.</summary>
        public required string SchemaVersion { get; init; }

        /// <summary>Gets the edition.</summary>
        public required string Edition { get; init; }

        /// <summary>Gets the designation of the standard.</summary>
        public required string Designation { get; init; }

        /// <summary>
        /// Gets the standards whose terms apply to this one too, without their issue, in the order in which it names them.
        /// </summary>
        public required IReadOnlyList<string> TermsFrom { get; init; }

        /// <summary>Gets the definitions, in the order of the standard. There can be none.</summary>
        public required IReadOnlyList<DefinitionRecord> Definitions { get; init; }
    }
}
