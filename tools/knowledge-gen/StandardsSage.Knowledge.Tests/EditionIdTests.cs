// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;

    /// <summary>
    /// Tests <see cref="EditionId"/>.
    /// </summary>
    [TestFixture]
    public class EditionIdTests
    {
        [Test]
        public void An_identifier_is_a_body_and_a_date()
        {
            var edition = EditionId.Parse("ecss-2026-02-03");

            Assert.Multiple(() =>
            {
                Assert.That(edition.Body, Is.EqualTo("ecss"));
                Assert.That(edition.Date, Is.EqualTo(new DateOnly(2026, 2, 3)));
                Assert.That(edition.ToString(), Is.EqualTo("ecss-2026-02-03"));
                Assert.That(edition, Is.EqualTo(EditionId.Parse("ecss-2026-02-03")));
            });
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("ecss")]
        [TestCase("2026-02-03")]
        [TestCase("ECSS-2026-02-03")]
        [TestCase("ecss-2026-2-3")]
        [TestCase("ecss-2026-02-30")]
        [TestCase("ecss-2026-02-03-draft")]
        [TestCase("ecss-2026-02-03\n")]
        [TestCase(" ecss-2026-02-03")]
        [TestCase("../ecss-2026-02-03")]
        [TestCase("ecss/../../x-2026-02-03")]
        public void Any_other_text_is_refused(string? text)
        {
            Assert.Multiple(() =>
            {
                Assert.That(EditionId.TryParse(text, out _), Is.False);
                Assert.That(() => EditionId.Parse(text), Throws.InstanceOf<FormatException>());
            });
        }
    }
}
