// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using NUnit.Framework;

    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Tests <see cref="WordHeading"/>.
    /// </summary>
    [TestFixture]
    public class WordHeadingTests
    {
        [TestCase("heading1", false, 1)]
        [TestCase("heading9", false, 9)]
        [TestCase("annex2", true, 2)]
        public void A_numbered_heading_has_a_level(string style, bool isAnnex, int level) =>
            Assert.That(WordHeading.Of(style), Is.EqualTo(new WordHeading(isAnnex, level)));

        [TestCase("heading0")]
        [TestCase("heading")]
        [TestCase("heading12")]
        [TestCase("requirelevel1")]
        [TestCase("")]
        public void Another_style_is_none(string style) => Assert.That(WordHeading.Of(style), Is.Null);
    }
}
