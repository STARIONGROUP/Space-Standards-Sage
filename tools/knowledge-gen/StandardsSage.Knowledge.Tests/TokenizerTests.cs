// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Search;

    /// <summary>
    /// Tests <see cref="Tokenizer"/>.
    /// </summary>
    [TestFixture]
    public class TokenizerTests
    {
        [TestCase("The lever, and a WIBBLE!", "lever wibble", Description = "case, punctuation and common words")]
        [TestCase("levers batteries analyses processes boxes switches", "lever battery analysis process box switch")]
        [TestCase("mass apparatus analysis gas bus", "mass apparatus analysis gas bus", Description = "a singular that ends in s")]
        [TestCase("organization organisation gizmo", "organisation organisation gismo", Description = "both spellings give one term")]
        [TestCase("on-board on\u2011board onboard", "board onboard board onboard onboard")]
        [TestCase("clause 5.2.1a, or 5.2.1.", "clause 5.2.1a 5.2.1")]
        [TestCase("\u00B5m caf\u00E9", "\u03BCm caf\u00E9", Description = "letters outside ASCII")]
        [TestCase("- , . \u2014", "")]
        public void A_text_gives_its_terms(string text, string expected)
        {
            // The micro sign and the Greek letter are one letter in a stored text.
            Assert.That(
                string.Join(' ', Tokenizer.Terms(text.Normalize(System.Text.NormalizationForm.FormKC)).Select(term => term.Value)),
                Is.EqualTo(expected));
        }

        [TestCase("organization synchronized size", "organisation synchronised size")]
        [TestCase("analyze analyzed analyzes analyzer", "analyse analysed analyses analyser")]
        [TestCase("behavior color discoloration vapors neighboring", "behaviour colour discolouration vapours neighbouring")]
        [TestCase("center centers centered centering fibers", "centre centres centred centring fibres")]
        [TestCase("millimeters liter maneuvers aluminum cesium sulfur", "millimetres litre manoeuvres aluminium caesium sulphur")]
        [TestCase("defense license judgment acknowledgments", "defence licence judgement acknowledgements")]
        [TestCase("analog catalogs dialog", "analogue catalogues dialogue")]
        [TestCase("modeling labeled signaling traveled leveling canceled", "modelling labelled signalling travelled levelling cancelled")]
        [TestCase("aging disks gages", "ageing discs gauges")]
        public void The_american_and_the_british_spelling_give_the_same_terms(string american, string british)
        {
            Assert.That(Terms(american), Is.EqualTo(Terms(british)));
        }

        [TestCase("program", "programme")]
        [TestCase("meter", "metre")]
        [TestCase("gray", "grey")]
        [TestCase("analysis", "analyse")]
        public void Words_that_can_differ_in_meaning_stay_apart(string one, string other)
        {
            Assert.That(Terms(one), Is.Not.EqualTo(Terms(other)));
        }

        [TestCase("packaging engagement literal diskette parameter program", "packaging engagement literal diskette parameter program")]
        public void A_word_that_only_looks_like_one_with_two_spellings_is_left_alone(string text, string expected)
        {
            Assert.That(Terms(text), Is.EqualTo(expected));
        }

        [TestCase("ECSS-X-ST-10-02")]
        [TestCase("ECSS-X-ST-10-02C")]
        [TestCase("ecss\u2010x\u2011st\u201310\u201002c")]
        [TestCase("ECSS-X-ST-10-02C Rev.1")]
        public void The_name_of_a_standard_is_one_term_without_its_issue(string text)
        {
            var term = Tokenizer.Terms(text).First();

            Assert.That((term.Value, term.IsDesignation), Is.EqualTo(("ecss-x-st-10-02", true)));
        }

        [Test]
        public void A_term_says_where_and_how_it_is_written()
        {
            Assert.That(Tokenizer.Terms("The Wibbles").Single(), Is.EqualTo(new SearchTerm("wibble", "Wibbles", 4, false)));
        }

        private static string Terms(string text) => string.Join(' ', Tokenizer.Terms(text).Select(term => term.Value));
    }
}
