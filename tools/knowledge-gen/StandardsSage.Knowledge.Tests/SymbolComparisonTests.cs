// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Tests <see cref="SymbolComparison"/>.
    /// </summary>
    [TestFixture]
    public class SymbolComparisonTests
    {
        [TestCase("A gizmo of 5 MW.", "A gizmo of 5 MΩ.")]
        [TestCase("A gizmo of 5 mm.", "A gizmo of 5 µm.")]
        [TestCase("A gizmo of £ 5 kg.", "A gizmo of ≤ 5 kg.")]
        [TestCase("A gizmo of ³5 kg.", "A gizmo of ≥5 kg.")]
        [TestCase("A gizmo of 2 ´ 5 kg.", "A gizmo of 2 × 5 kg.")]
        [TestCase("The angle q of a gizmo.", "The angle θ of a gizmo.")]
        [TestCase("The factor smax of a gizmo.", "The factor σmax of a gizmo.")]
        public void A_symbol_that_became_the_character_with_its_code_is_found(string source, string word) =>
            Assert.That(SymbolComparison.Of(source, word), Is.EqualTo(new[] { new SymbolDifference(source, word) }));

        [TestCase("Within 5 % of it.", "Within ±5 % of it.")]
        [TestCase("From 5 C to it.", "From 5 °C to it.")]
        [TestCase("A gizmo of 5 m.", "A gizmo of 5 μm.")]
        [TestCase("A gizmo º wibble.", "A gizmo ≡ wibble.")]
        [TestCase("5 kg", "≤ 5 kg")]
        [TestCase("It is at 5", "It is at 5°")]
        public void A_symbol_that_was_left_out_or_is_another_one_is_found(string source, string word) =>
            Assert.That(SymbolComparison.Of(source, word), Is.EqualTo(new[] { new SymbolDifference(source, word) }));

        [TestCase("A gizmo of 5 MΩ, ≤ 5 µm.", "A gizmo of 5 M\u2126, ≤ 5 μm.")]
        [TestCase("A gizmo of 5 N·m.", "A gizmo of 5 N×m.")]
        [TestCase("A gizmo of 5 x 5 m.", "A gizmo of 5 × 5 m.")]
        [TestCase("The \"gizmo\" of -5 º.", "The “gizmo” of −5 °.")]
        [TestCase("It has: · a gizmo; · a wibble.", "It has:\na gizmo;\na wibble.")]
        [TestCase("It has: a gizmo; a wibble.", "It has:\n• a gizmo;\n• a wibble.")]
        [TestCase("A gizmo of ≤ 5 kg.", "A gizmo of 5 kg.")]
        [TestCase("A gizmo of 5 MW.", "A gizmo of 5 MW.")]
        [TestCase("A gizmo of 5 MW.", "A gizmo of 5 kW.")]
        [TestCase("A gizmo.", "A gizmo (with a wibble of 5 μm on each side).")]
        [TestCase("A gizmo.", "")]
        [TestCase("", "A gizmo of 5 μm.")]
        public void Another_difference_is_none_of_a_symbol(string source, string word) =>
            Assert.That(SymbolComparison.Of(source, word), Is.Empty);

        [Test]
        public void A_letter_that_is_right_is_not_taken_for_the_symbol_beside_it()
        {
            var found = SymbolComparison.Of("The mass m of a gizmo is 5 mm and that of a wibble is one kg.", "The mass m of a gizmo is 5 μm and that of a wibble is one kg.");

            Assert.That(found, Is.EqualTo(new[] { new SymbolDifference("a gizmo is 5 mm and that of a", "a gizmo is 5 μm and that of a") }));
        }

        [Test]
        public void Symbols_close_together_are_shown_once_and_others_apart()
        {
            const string Between = "and this goes on for quite a few more words before it says that";

            var found = SymbolComparison.Of($"From 5 mm to 7 mm {Between} there is a gizmo of 5 MW.", $"From 5 μm to 7 μm\n{Between} there is a gizmo of 5 MΩ.");

            Assert.That(found.Select(each => each.Word), Is.EqualTo(new[] { "From 5 μm to 7 μm and this goes on", "a gizmo of 5 MΩ." }));
        }

        [Test]
        public void What_only_one_of_the_two_has_does_not_get_in_the_way()
        {
            var found = SymbolComparison.Of(
                "The gizmo is: 1. small; 2. of 5 MW.\nNOTE 1 A wibble is £ 5 kg.",
                "The gizmo is:\nsmall;\nof 5 MΩ.\nFigure 1-1: A frobnicator of 7 μm\nA wibble is ≤ 5 kg.");

            Assert.That(found.Select(each => each.Word), Has.Some.Contains("MΩ").And.Some.Contains("≤ 5 kg."));
        }
    }
}
