// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>
    /// What the standards mean by a term. They can define the same term in different ways, each for its own subject.
    /// </summary>
    public sealed record DefinitionsAnswer
    {
        /// <summary>
        /// Gets the definitions: that of the glossary first, and then in the order of the standards. There is at least one.
        /// </summary>
        public required IReadOnlyList<DefinitionAnswer> Definitions { get; init; }

        /// <summary>
        /// Gets what the reader must know about all of them, such as that another standard than the one asked for defines the
        /// term.
        /// </summary>
        public required IReadOnlyList<string> Warnings { get; init; }
    }
}
