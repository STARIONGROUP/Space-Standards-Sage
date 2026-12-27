// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Generation
{
    using System.Collections.Generic;
    using System.Linq;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// What became of the rows of a source. The flagged ones are among the records written.
    /// </summary>
    public sealed record GenerationCounts
    {
        /// <summary>Gets how many rows were read.</summary>
        public required int RowsRead { get; init; }

        /// <summary>Gets how many records were written.</summary>
        public required int RecordsWritten { get; init; }

        /// <summary>Gets how many rows were merged into the record of an earlier row.</summary>
        public required int RowsMerged { get; init; }

        /// <summary>Gets how many records are the placeholder of a deleted requirement.</summary>
        public required int Deleted { get; init; }

        /// <summary>
        /// Gets how many records carry each flag that occurs. <see cref="RequirementFlag.DifferingSymbols"/> is none of them:
        /// that comes from the Word file, and is in the <see cref="WordReport"/>.
        /// </summary>
        public required IReadOnlyDictionary<RequirementFlag, int> Flags { get; init; }

        /// <summary>Counts the records of a standard.</summary>
        /// <param name="rowsRead">How many rows were read.</param>
        /// <param name="rowsMerged">How many of them were merged.</param>
        /// <param name="records">The records.</param>
        /// <returns>The counts.</returns>
        public static GenerationCounts Of(int rowsRead, int rowsMerged, IReadOnlyCollection<RequirementRecord> records) => new()
        {
            RowsRead = rowsRead,
            RecordsWritten = records.Count,
            RowsMerged = rowsMerged,
            Deleted = records.Count(record => record.Kind == RequirementKind.Deleted),
            Flags = Sorted(records.SelectMany(record => record.Flags).CountBy(flag => flag)),
        };

        /// <summary>Adds counts up.</summary>
        /// <param name="counts">The counts.</param>
        /// <returns>The totals.</returns>
        public static GenerationCounts Total(IReadOnlyCollection<GenerationCounts> counts) => new()
        {
            RowsRead = counts.Sum(count => count.RowsRead),
            RecordsWritten = counts.Sum(count => count.RecordsWritten),
            RowsMerged = counts.Sum(count => count.RowsMerged),
            Deleted = counts.Sum(count => count.Deleted),
            Flags = Sorted(counts
                .SelectMany(count => count.Flags)
                .AggregateBy(flag => flag.Key, 0, (sum, flag) => sum + flag.Value)),
        };

        /// <summary>Puts counts in a fixed order.</summary>
        /// <param name="counts">The counts.</param>
        /// <returns>The counts, in the order of the enumeration.</returns>
        private static SortedDictionary<RequirementFlag, int> Sorted(IEnumerable<KeyValuePair<RequirementFlag, int>> counts) =>
            new(counts.ToDictionary());
    }
}
