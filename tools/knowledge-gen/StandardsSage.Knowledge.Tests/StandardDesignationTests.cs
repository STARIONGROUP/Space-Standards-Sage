// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Tests <see cref="StandardDesignation"/>: every spelling is read, and one is written.
    /// </summary>
    [TestFixture]
    public class StandardDesignationTests
    {
        [TestCase("ECSS-X-ST-10C", 0, 0, "ECSS-X-ST-10C")]
        [TestCase("ECSS-X-ST-10C Rev.1", 1, 0, "ECSS-X-ST-10C-Rev.1")]
        [TestCase("ECSS-X-ST-10C Rev. 2", 2, 0, "ECSS-X-ST-10C-Rev.2")]
        [TestCase("ECSS-X-ST-10C Rev.1 Corr.1", 1, 1, "ECSS-X-ST-10C-Rev.1-Corr.1")]
        [TestCase("ECSS-X-ST-10C Corr.1", 0, 1, "ECSS-X-ST-10C-Corr.1")]
        [TestCase("ECSS-X-ST-10C-Rev.12", 12, 0, "ECSS-X-ST-10C-Rev.12")]
        public void Every_spelling_is_read_and_one_is_written(string text, int revision, int corrigendum, string written)
        {
            var designation = StandardDesignation.Parse(text);

            Assert.Multiple(() =>
            {
                Assert.That(designation.Standard, Is.EqualTo("ECSS-X-ST-10"));
                Assert.That(designation.Issue, Is.EqualTo("C"));
                Assert.That(designation.Revision, Is.EqualTo(revision));
                Assert.That(designation.Corrigendum, Is.EqualTo(corrigendum));
                Assert.That(designation.ToString(), Is.EqualTo(written));
                Assert.That(StandardDesignation.Parse(written), Is.EqualTo(designation));
                Assert.That(designation.ToCitation(), Is.EqualTo(written.Replace("C-", "C ").Replace("1-Corr", "1 Corr")));
            });
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("ECSS-X-ST-10")]
        [TestCase("ECSS-X-ST-10C Rev.")]
        [TestCase("ECSS-X-ST-10C Draft")]
        [TestCase("ECSS-X-ST-10C\n")]
        [TestCase("../ECSS-X-ST-10C")]
        [TestCase("ECSS-X-ST-10C/..")]
        public void Anything_else_is_refused(string? text)
        {
            Assert.Multiple(() =>
            {
                Assert.That(StandardDesignation.TryParse(text, out _), Is.False);
                Assert.That(() => StandardDesignation.Parse(text), Throws.InstanceOf<FormatException>());
            });
        }

        [Test]
        public void The_revisions_of_a_standard_are_ordered_from_old_to_new()
        {
            string[] ordered =
            [
                "ECSS-X-ST-10C", "ECSS-X-ST-10C-Corr.1", "ECSS-X-ST-10C-Rev.2", "ECSS-X-ST-10C-Rev.2-Corr.1",
                "ECSS-X-ST-10C-Rev.10", "ECSS-X-ST-10D", "ECSS-X-ST-10-02C",
            ];

            Assert.That(
                ordered.Reverse().Select(StandardDesignation.Parse).Order().Select(designation => designation.ToString()),
                Is.EqualTo(ordered));
        }
    }
}
