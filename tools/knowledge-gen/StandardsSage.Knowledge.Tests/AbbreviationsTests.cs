// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Search;

    /// <summary>
    /// Tests <see cref="Abbreviations"/>.
    /// </summary>
    [TestFixture]
    public class AbbreviationsTests
    {
        [TestCase("The gizmo lever box (GLB) is new.", "glb: gizmo lever box")]
        [TestCase("Several Gizmo Lever Boxes (GLBs).", "glb: gizmo lever box", Description = "a plural")]
        [TestCase("The box-of-levers (BOL).", "bol: box lever", Description = "a hyphen, and a word that is ignored")]
        [TestCase("The gizmo lever box (BLG).", "", Description = "other letters")]
        [TestCase("The lever (GL).", "", Description = "too few words")]
        [TestCase("The gizmo, lever box (GLB).", "", Description = "a comma inside")]
        [TestCase("The gizmo lever box (glb).", "", Description = "not in capitals")]
        [TestCase("The gizmo lever box GLB.", "", Description = "no brackets")]
        [TestCase("The box of (BO) and an item tag (IT).", "", Description = "a long form of one term, and an ignored word")]
        public void A_long_form_with_its_abbreviation_in_brackets_is_collected(string text, string expected)
        {
            Assert.That(Collected(text), Is.EqualTo(Stems(expected)));
        }

        [Test]
        public void The_most_frequent_long_form_comes_first()
        {
            Assert.That(
                Collected("zinc box (ZB)", "zebra box (ZB)", "zebra box (ZB)", "zany box (ZB)", "gizmo box (GB)"),
                Is.EqualTo(Stems("gb: gizmo box; zb: zebra box, zany box, zinc box")));
        }

        private static string Collected(params string[] texts)
        {
            var abbreviations = new Abbreviations();
            texts.ToList().ForEach(abbreviations.Add);

            return string.Join("; ", abbreviations.ToDictionary().Select(entry => $"{entry.Key}: {string.Join(", ", entry.Value)}"));
        }

        /// <summary>Turns the words of an expectation into the terms that are stored.</summary>
        private static string Stems(string expected) =>
            string.Concat(expected.Split(' ').Select(word => " " + (word.EndsWith(':') || word.Length == 0
                ? word
                : Tokenizer.Terms(word).Single().Value + (char.IsPunctuation(word[^1]) ? word[^1] : string.Empty)))).Trim();
    }
}
