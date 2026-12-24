// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.IO;
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Reads the real EARM, when the checkout holds an imported copy. The copy is never committed, so in CI
    /// this is skipped. Nothing of its text appears here or in a failure.
    /// </summary>
    [TestFixture]
    [Category("RealWorkbook")]
    public class RealEarmTests
    {
        [Test]
        public void The_export_of_3_February_2026_is_read_in_full()
        {
            var file = SageLayout.FindCheckout() is { } checkout
                ? new FileInfo(Path.Combine(
                    new SageLayout(checkout).Sources(EditionId.Parse("ecss-2026-02-03")).FullName, EcssSource.WorkbookFileName))
                : null;

            if (file is not { Exists: true })
            {
                Assert.Ignore("the EARM of 3 February 2026 is not in sources/");
            }

            var rows = new EarmReader().Read(file!).ToList();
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
    }
}
