// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using NUnit.Framework;

    using StandardsSage.Knowledge.Sources.Ecss;

    [TestFixture]
    public class SymbolFontTests
    {
        [TestCase("\u00A3 5 \u00B0", "Symbol", "\u2264 5 \u00B0")]
        [TestCase("\uF0A3", "Symbol", "\u2264")]
        [TestCase("mW", "Symbol", "\u00B5\u03A9")]
        [TestCase("\uF0FC", "Wingdings", "\u2713")]
        [TestCase("mW", "Arial", "mW")]
        [TestCase("mW", null, "mW")]
        [TestCase("\uF0A3", null, "\u2264")]
        public void A_character_of_a_symbol_font_is_the_symbol(string text, string? font, string expected)
        {
            Assert.That(SymbolFont.Read(text, font), Is.EqualTo(expected));
        }

        [Test]
        public void An_ordinary_character_that_was_inserted_as_a_symbol_is_itself()
        {
            Assert.That(SymbolFont.Of('\u2264', "Arial"), Is.EqualTo("\u2264"));
        }

        [TestCase('\u0085', "Symbol")]
        [TestCase('\uF001', "Wingdings")]
        [TestCase('\uF041', "A font of nobody")]
        public void What_is_not_known_is_marked_and_never_guessed(char character, string font)
        {
            Assert.That(SymbolFont.Of(character, font), Is.EqualTo(SymbolFont.Unknown));
        }
    }
}
