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
        [TestCase("The lever, and a WIDGET!", "lever widget", Description = "case, punctuation and common words")]
        [TestCase("levers batteries analyses processes boxes switches", "lever batteri analysi process box switch")]
        [TestCase("mass apparatus analysis gas bus", "mass apparatus analysi gas bus", Description = "a singular that ends in s")]
        [TestCase("organization organisation gizmo", "organis organis gismo", Description = "both spellings give one term")]
        [TestCase("on-board on\u2011board onboard", "board onboard board onboard onboard")]
        [TestCase("item 5.2.1a, or 5.2.1.", "item 5.2.1a 5.2.1")]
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
        [TestCase("odorless rigor molded mustache", "odourless rigour moulded moustache")]
        [TestCase("sulfide polysulfides manoeuvering", "sulphide polysulphides manoeuvring")]
        [TestCase("licensing practicing cataloging", "licencing practising cataloguing")]
        [TestCase("metalized metalization biased focusing", "metallised metallization biassed focussing")]
        [TestCase("adapters converter multiplexer", "adaptors convertor multiplexor")]
        [TestCase("movable reusable gluing queuing", "moveable reuseable glueing queueing")]
        [TestCase("artifacts esthetic airplane ambiance", "artefacts aesthetic aeroplane ambience")]
        [TestCase("connections inflection dispatched inquiries", "connexions inflexion despatched enquiries")]
        [TestCase("embedded embed synthesized", "imbedded imbed synthetised")]
        [TestCase("perchlorethylene polytetrafluorethylene", "perchloroethylene polytetrafluoroethylene")]
        [TestCase("among learned spilled net sync", "amongst learnt spilt nett synch")]
        [TestCase("fecal feces thru feedthru", "faecal faeces through feedthrough")]
        [TestCase("gram kilograms milligram picograms", "gramme kilogrammes milligramme picogrammes")]
        public void The_american_and_the_british_spelling_give_the_same_terms(string american, string british)
        {
            Assert.That(Terms(american), Is.EqualTo(Terms(british)));
        }

        [TestCase("program", "programme")]
        [TestCase("meter", "metre")]
        [TestCase("gray", "grey")]
        [TestCase("micrometer", "micrometre")]
        [TestCase("draft", "draught")]
        [TestCase("fuse", "fuze")]
        [TestCase("mat", "matte")]
        [TestCase("forgoing", "foregoing")]
        [TestCase("analysis", "analyse")]
        public void Words_that_can_differ_in_meaning_stay_apart(string one, string other)
        {
            Assert.That(Terms(one), Is.Not.EqualTo(Terms(other)));
        }

        [TestCase("engagement", "engaugement")]
        [TestCase("literal", "litreal")]
        [TestCase("diskette", "discette")]
        [TestCase("parameter", "parametre")]
        [TestCase("climbed", "clembed")]
        [TestCase("synchronous", "syncronous")]
        public void A_word_that_only_looks_like_one_with_two_spellings_is_left_alone(string word, string changed)
        {
            Assert.That(Terms(word), Is.Not.EqualTo(Terms(changed)));
        }

        [TestCase("accept accepts accepted accepting acceptance")]
        [TestCase("metal metals metallic")]
        [TestCase("verify verifies verified verifying")]
        [TestCase("organise organised organisation organization")]
        [TestCase("bus buses busses")]
        [TestCase("queue queues queued queuing queueing")]
        [TestCase("licence license licensed licensing")]
        public void The_forms_of_a_word_give_one_term(string forms)
        {
            Assert.That(Terms(forms).Split(' ').Distinct().Count(), Is.EqualTo(1));
        }

        [TestCase("m\u00B2", "m2", Description = "a raised digit")]
        [TestCase("\u00B5m", "\u03BCm", Description = "the micro sign and the Greek letter")]
        public void Another_way_to_write_a_character_gives_the_same_term(string text, string other)
        {
            Assert.That(Terms(text), Is.EqualTo(Terms(other)));
        }

        [TestCase("accept", "except")]
        [TestCase("test", "text")]
        [TestCase("contract", "contact")]
        [TestCase("verify", "version")]
        public void Other_words_stay_apart(string one, string other)
        {
            Assert.That(Terms(one), Is.Not.EqualTo(Terms(other)));
        }

        [Test]
        public void Texts_split_at_the_same_time_give_their_own_terms()
        {
            string[] words = ["accepted", "gizmos", "organisation", "verified", "levers"];
            var expected = words.Select(Terms).ToList();

            Assert.That(
                Enumerable.Range(0, 20000).AsParallel().All(index => Terms(words[index % words.Length]) == expected[index % words.Length]),
                Is.True);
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
            Assert.That(Tokenizer.Terms("The Levers").Single(), Is.EqualTo(new SearchTerm("lever", "Levers", 4, false)));
        }

        private static string Terms(string text) => string.Join(' ', Tokenizer.Terms(text).Select(term => term.Value));
    }
}
