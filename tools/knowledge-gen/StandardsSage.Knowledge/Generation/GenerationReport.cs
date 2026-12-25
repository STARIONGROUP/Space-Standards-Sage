// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Generation
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// The content of a <c>generation-report.json</c>: what became of every row of the source.
    /// </summary>
    /// <remarks>
    /// A checklist promises to be complete, so a requirement may not get lost quietly. The report can only be
    /// built when every row is accounted for.
    /// </remarks>
    public sealed record GenerationReport
    {
        /// <summary>The version of the document's shape.</summary>
        public const string CurrentSchemaVersion = "1.0.0";

        /// <summary>Gets the version of the document's shape.</summary>
        public string SchemaVersion { get; init; } = CurrentSchemaVersion;

        /// <summary>Gets the edition.</summary>
        public required string Edition { get; init; }

        /// <summary>Gets the counts over all standards.</summary>
        public required GenerationCounts Totals { get; init; }

        /// <summary>Gets the counts of each standard.</summary>
        public required IReadOnlyList<StandardCounts> Standards { get; init; }

        /// <summary>Gets the merged rows that differ from the record they were merged into.</summary>
        public required IReadOnlyList<DifferingDuplicate> DifferingDuplicates { get; init; }

        /// <summary>Builds the report.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="rowsRead">How many rows the source gave, counted as they were read.</param>
        /// <param name="standards">The counts of each standard.</param>
        /// <param name="differing">The merged rows that differ from their record.</param>
        /// <returns>The report.</returns>
        /// <exception cref="GenerationRefusedException">A row is neither a record nor merged into one.</exception>
        public static GenerationReport Build(
            string edition,
            int rowsRead,
            IReadOnlyList<StandardCounts> standards,
            IReadOnlyList<DifferingDuplicate> differing)
        {
            ArgumentNullException.ThrowIfNull(standards);

            foreach (var (designation, counts) in standards)
            {
                Check(designation, counts.RowsRead, counts);
            }

            var totals = GenerationCounts.Total([.. standards.Select(standard => standard.Counts)]);
            Check(edition, rowsRead, totals);

            return new GenerationReport
            {
                Edition = edition,
                Totals = totals,
                Standards = standards,
                DifferingDuplicates = differing,
            };
        }

        /// <summary>Checks that rows read equal records written plus rows merged.</summary>
        /// <param name="what">What the counts are of.</param>
        /// <param name="rowsRead">How many rows were read.</param>
        /// <param name="counts">The counts.</param>
        /// <exception cref="GenerationRefusedException">They do not.</exception>
        private static void Check(string what, int rowsRead, GenerationCounts counts)
        {
            if (rowsRead != counts.RecordsWritten + counts.RowsMerged)
            {
                throw new GenerationRefusedException(
                    $"{what}: {rowsRead} rows were read, but {counts.RecordsWritten} records were made and "
                    + $"{counts.RowsMerged} rows merged, so requirements would be missing or added");
            }
        }
    }
}
