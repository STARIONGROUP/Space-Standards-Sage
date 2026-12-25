// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Reads the real EARM, when the checkout holds an imported copy. The copy is never committed, so in CI
    /// this is skipped. Nothing of its text appears here or in a failure.
    /// </summary>
    [TestFixture]
    [Category("RealWorkbook")]
    public class RealEarmTests
    {
        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");

        private List<EarmRow> rows = null!;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            var file = SageLayout.FindCheckout() is { } checkout
                ? new FileInfo(Path.Combine(new SageLayout(checkout).Sources(Edition).FullName, EcssSource.WorkbookFileName))
                : null;

            if (file is not { Exists: true })
            {
                Assert.Ignore("the EARM of 3 February 2026 is not in sources/");
            }

            this.rows = new EarmReader().Read(file!).ToList();
        }

        [Test]
        public void The_export_of_3_February_2026_is_read_in_full()
        {
            var rows = this.rows;
            var current = rows.Where(row => row.Status == EarmStatus.Current).ToList();
            var superseded = rows.Where(row => row.Status == EarmStatus.Superseded).ToList();

            Assert.Multiple(() =>
            {
                Assert.That(current, Has.Count.EqualTo(31_912));
                Assert.That(superseded, Has.Count.EqualTo(19_348));
                Assert.That(current.Select(row => row.Standard).Distinct().Count(), Is.EqualTo(140));
                Assert.That(superseded.Select(row => row.Standard).Distinct().Count(), Is.EqualTo(77));
                Assert.That(rows.Count(row => row.Standard is null || row.SourceId is null || row.Type is null), Is.Zero);
                Assert.That(current.Count(row => row.Number is null), Is.EqualTo(12));
                Assert.That(superseded.Count(row => row.Number is null), Is.EqualTo(4));
                Assert.That(current.Count(row => row.Text is null), Is.EqualTo(1));
                Assert.That(superseded.Count(row => row.Text is null), Is.EqualTo(61));
            });
        }

        [Test]
        public void Every_row_of_the_export_of_3_February_2026_is_accounted_for()
        {
            var earm = EarmNormalizer.Normalize(Edition, this.rows);
            var totals = earm.Report.Totals;
            var active = earm.Standards.Standards.Where(standard => standard.Status == StandardStatus.Active).ToList();

            Assert.Multiple(() =>
            {
                Assert.That((totals.RowsRead, totals.RecordsWritten, totals.RowsMerged), Is.EqualTo((51_260, 50_698, 562)));
                Assert.That(totals.Deleted, Is.EqualTo(782));
                Assert.That(totals.Flags, Is.EqualTo(new Dictionary<RequirementFlag, int>
                {
                    [RequirementFlag.DifferingDuplicate] = 11,
                    [RequirementFlag.MarkedDeleted] = 5,
                    [RequirementFlag.NoNumber] = 16,
                    [RequirementFlag.NoText] = 63,
                    [RequirementFlag.SharedNumber] = 14,
                }));
                Assert.That(earm.Standards.Standards, Has.Count.EqualTo(217));
                Assert.That(active, Has.Count.EqualTo(140));
                Assert.That(active.Sum(standard => standard.Counts.Values.Sum()), Is.EqualTo(31_350));
                Assert.That(
                    earm.Requirements.SelectMany(document => document.Requirements).Count(record => record.Clause is null),
                    Is.EqualTo(totals.Flags[RequirementFlag.NoNumber]),
                    "every number gives a clause");
                Assert.That(
                    earm.Requirements.Single(document => document.Designation == "ECSS-E-ST-10-02C-Rev.1").Requirements
                        .Count(record => RequirementNumber.IsWithin(record.Clause, "A") && record.Kind != RequirementKind.Deleted),
                    Is.EqualTo(18),
                    "the content of a verification plan");
            });
        }
    }
}
