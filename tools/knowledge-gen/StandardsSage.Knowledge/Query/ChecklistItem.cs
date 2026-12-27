// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// A requirement to review.
    /// </summary>
    public sealed record ChecklistItem
    {
        /// <summary>Gets the number; <c>null</c> when the source gives none.</summary>
        public required string? Number { get; init; }

        /// <summary>Gets the source's own identifier, which names the item when its number is missing or shared.</summary>
        public required string SourceId { get; init; }

        /// <summary>Gets what it is.</summary>
        public required RequirementKind Kind { get; init; }

        /// <summary>Gets the text, verbatim; empty when the source gives none.</summary>
        public required string Text { get; init; }

        /// <summary>Gets the notes, verbatim.</summary>
        public required IReadOnlyList<string> Notes { get; init; }

        /// <summary>Gets the status of the standard.</summary>
        public required StandardStatus Status { get; init; }

        /// <summary>
        /// Gets what the source left incomplete or contradictory. With any flag, read the standard itself.
        /// </summary>
        public required IReadOnlyList<RequirementFlag> Flags { get; init; }

        /// <summary>
        /// Gets where the Word file of the standard has a symbol that the text or the notes lack, or have as another character.
        /// A value or a unit can be wrong there.
        /// </summary>
        public required IReadOnlyList<SymbolDifference> SymbolDifferences { get; init; }

        /// <summary>
        /// Gets the addresses of the tables and figures it refers to, which are in <see cref="ChecklistAnswer.Tables"/>.
        /// </summary>
        public required IReadOnlyList<string> Tables { get; init; }

        /// <summary>
        /// Gets the names of the tables and figures it refers to that are not here. Without them a verdict can be impossible.
        /// </summary>
        public required IReadOnlyList<string> MissingTables { get; init; }
    }
}
