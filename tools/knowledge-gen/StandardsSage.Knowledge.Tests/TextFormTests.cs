// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Tests <see cref="TextForm"/>: what is changed in a text, and above all what is not.
    /// </summary>
    [TestFixture]
    public class TextFormTests
    {
        [Test]
        public void The_stored_text_keeps_the_words_and_drops_what_a_reader_cannot_see()
        {
            Assert.Multiple(() =>
            {
                Assert.That(TextForm.Stored(" \u00A0The\u00A0gizmo \n"), Is.EqualTo("The gizmo"));
                Assert.That(TextForm.Stored("on\u00ADboard"), Is.EqualTo("on-board"), "a soft hyphen stands for a printed one");
                Assert.That(
                    TextForm.Stored("a\u2011b \u201Cc\u201D\n\t5\u00B0  \u00B5m"),
                    Is.EqualTo("a\u2011b \u201Cc\u201D\n\t5\u00B0  \u00B5m"));
                Assert.That(TextForm.Stored(null), Is.Empty);
            });
        }

        [TestCase('\u00AD')]
        [TestCase('\u2010')]
        [TestCase('\u2011')]
        [TestCase('\u2012')]
        [TestCase('\u2013')]
        [TestCase('\u2014')]
        [TestCase('\u2015')]
        [TestCase('\u2212')]
        public void Every_hyphen_and_dash_compares_the_same(char hyphen) =>
            Assert.That(TextForm.Comparison($"on{hyphen}board"), Is.EqualTo("on-board"));

        [Test]
        public void Quotes_and_white_space_compare_the_same()
        {
            Assert.That(
                TextForm.Comparison("\u201Cthe\u201D\u00A0 \r\n\tuser\u2019s \u2018own\u2019 "), Is.EqualTo("\"the\" user's 'own'"));
        }

        [Test]
        public void A_unit_an_exponent_or_a_capital_makes_a_difference()
        {
            Assert.Multiple(() =>
            {
                Assert.That(TextForm.Hash("5 \u00B5m"), Is.Not.EqualTo(TextForm.Hash("5 m")));
                Assert.That(TextForm.Hash("5 m\u00B2"), Is.Not.EqualTo(TextForm.Hash("5 m2")));
                Assert.That(TextForm.Hash("5 mW"), Is.Not.EqualTo(TextForm.Hash("5 MW")));
            });
        }

        [Test]
        public void The_hash_is_that_of_the_comparison_form()
        {
            Assert.Multiple(() =>
            {
                Assert.That(TextForm.Hash("abc"), Is.EqualTo("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"));
                Assert.That(TextForm.Hash("on\u2011board  gizmo"), Is.EqualTo(TextForm.Hash("on-board gizmo")));
                Assert.That(() => TextForm.Comparison(null!), Throws.InstanceOf<ArgumentNullException>());
            });
        }
    }
}
