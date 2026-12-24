// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.Collections.Generic;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Tests <see cref="GenerationReport"/>: it cannot be built when a row is lost.
    /// </summary>
    [TestFixture]
    public class GenerationReportTests
    {
        [Test]
        public void The_totals_are_the_sums()
        {
            var report = GenerationReport.Build("ecss-2026-02-03", 7, [Counts("A", 4, 3, 1), Counts("B", 3, 3, 0)], []);

            Assert.Multiple(() =>
            {
                Assert.That(report.Totals.RowsRead, Is.EqualTo(7));
                Assert.That(report.Totals.RecordsWritten, Is.EqualTo(6));
                Assert.That(report.Totals.RowsMerged, Is.EqualTo(1));
                Assert.That(report.Totals.Deleted, Is.EqualTo(2));
                Assert.That(report.Totals.Flags, Is.EqualTo(new Dictionary<RequirementFlag, int> { [RequirementFlag.NoText] = 4 }));
            });
        }

        [Test]
        public void A_lost_row_stops_the_generation()
        {
            Assert.That(
                () => GenerationReport.Build("ecss-2026-02-03", 7, [Counts("A", 4, 3, 0), Counts("B", 3, 3, 0)], []),
                Throws.InstanceOf<GenerationRefusedException>().With.Message.StartsWith("A: 4 rows were read, but 3 records"));
        }

        [Test]
        public void A_record_too_many_stops_the_generation()
        {
            Assert.That(
                () => GenerationReport.Build("ecss-2026-02-03", 3, [Counts("A", 3, 3, 1)], []),
                Throws.InstanceOf<GenerationRefusedException>());
        }

        [Test]
        public void A_row_that_no_standard_counted_stops_the_generation()
        {
            Assert.That(
                () => GenerationReport.Build("ecss-2026-02-03", 4, [Counts("A", 3, 3, 0)], []),
                Throws.InstanceOf<GenerationRefusedException>().With.Message.StartsWith("ecss-2026-02-03: 4 rows"));
        }

        private static StandardCounts Counts(string designation, int read, int written, int merged) => new(
            designation,
            new GenerationCounts
            {
                RowsRead = read,
                RecordsWritten = written,
                RowsMerged = merged,
                Deleted = 1,
                Flags = new Dictionary<RequirementFlag, int> { [RequirementFlag.NoText] = 2 },
            });
    }
}
