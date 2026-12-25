// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Tests <see cref="EcssReferenceFinder"/>. A reference is written as "text, standard, address", with a
    /// dash for what is missing and the address without what every address starts with.
    /// </summary>
    [TestFixture]
    public class EcssReferenceFinderTests
    {
        private const string Scheme = "standardssage://ecss-2026-02-03/";

        private static readonly StandardDesignation Own = StandardDesignation.Parse("ECSS-X-ST-10C");

        private readonly EcssReferenceFinder finder = new(
            EditionId.Parse("ecss-2026-02-03"),
            [
                Standard("ECSS-X-ST-10C", StandardStatus.Active, "5a", "5.2.1a", "5.2.1b", "5.3a", "A.2.1<5.2>a", "B.1a", "4.4.1"),
                Standard("ECSS-X-ST-20C", StandardStatus.Superseded, "5.2a"),
                Standard("ECSS-X-ST-20C Rev.1", StandardStatus.Active, "5.2a", "B.1a", "7.1a"),
                Standard("ECSS-X-ST-30C", StandardStatus.Superseded, "5.2a"),
                Standard("ECSS-X-ST-30C Rev.1", StandardStatus.Superseded, "5.2a"),
                Standard("ECSS-X-ST-10-02C", StandardStatus.Active, "5.2a"),
            ]);

        [TestCase("The gizmo is blue in 5.2 ways.")]
        [TestCase("See clause 5.2.1.", "clause 5.2.1|-|ECSS-X-ST-10C/clause/5.2.1")]
        [TestCase("See clause 5.", "clause 5|-|ECSS-X-ST-10C/clause/5")]
        [TestCase("See clause\n5.2", "clause 5.2|-|ECSS-X-ST-10C/clause/5.2", Description = "a clause above those of the requirements")]
        [TestCase("See clause 6.2.", "clause 6.2|-|-")]
        [TestCase("See requirement 5.2.1a.", "requirement 5.2.1a|-|ECSS-X-ST-10C/req/5.2.1a")]
        [TestCase("See requirement 5.2.1a.3.", "requirement 5.2.1a.3|-|ECSS-X-ST-10C/req/5.2.1a")]
        [TestCase("See clause 5.2.1a.", "clause 5.2.1a|-|ECSS-X-ST-10C/req/5.2.1a")]
        [TestCase("See requirement 5.2.1z.", "requirement 5.2.1z|-|-", Description = "not replaced by its clause")]
        [TestCase("See clause 4.4.1.", "clause 4.4.1|-|ECSS-X-ST-10C/req/4.4.1", Description = "a requirement without a letter")]
        [TestCase("See requirement A.2.1<5.2>a.", "requirement A.2.1<5.2>a|-|ECSS-X-ST-10C/req/A.2.1%3C5.2%3Ea")]
        [TestCase("See clause A.2.1<5.2>.", "clause A.2.1<5.2>|-|ECSS-X-ST-10C/clause/A.2.1")]
        [TestCase("See Annex A.", "Annex A|-|ECSS-X-ST-10C/clause/A")]
        [TestCase("See annex A.2.1 and Annex Z.", "annex A.2.1|-|ECSS-X-ST-10C/clause/A.2.1", "Annex Z|-|-")]
        [TestCase("<<deleted, moved to 5.3a>>", "moved to 5.3a|-|ECSS-X-ST-10C/req/5.3a")]
        public void A_reference_in_the_standard_itself(string text, params string[] references) => this.Finds(text, references);

        [TestCase(
            "See clauses 5.2.1, 5.3 and 5.",
            "clauses 5.2.1|-|ECSS-X-ST-10C/clause/5.2.1", "5.3|-|ECSS-X-ST-10C/clause/5.3", "5|-|ECSS-X-ST-10C/clause/5")]
        [TestCase("See requirements 5.2.1a to 5.2.1b.", "requirements 5.2.1a|-|ECSS-X-ST-10C/req/5.2.1a", "5.2.1b|-|ECSS-X-ST-10C/req/5.2.1b")]
        [TestCase("See Annexes A and B.", "Annexes A|-|ECSS-X-ST-10C/clause/A", "B|-|ECSS-X-ST-10C/clause/B")]
        [TestCase("In clause 5.3, 5 gizmos are blue.", "clause 5.3|-|ECSS-X-ST-10C/clause/5.3", Description = "a quantity")]
        [TestCase("Meet requirement 5 times.", Description = "a quantity")]
        [TestCase("Clause 5.3 and again Clause 5.3.", "Clause 5.3|-|ECSS-X-ST-10C/clause/5.3", Description = "each once")]
        public void A_list_of_references(string text, params string[] references) => this.Finds(text, references);

        [TestCase("See ECSS-X-ST-20.", "ECSS-X-ST-20|ECSS-X-ST-20|ECSS-X-ST-20C-Rev.1", Description = "the active revision")]
        [TestCase("See ECSS-X-ST-30.", "ECSS-X-ST-30|ECSS-X-ST-30|ECSS-X-ST-30C-Rev.1", Description = "the newest, when none is active")]
        [TestCase("See ECSS-X-ST-20C.", "ECSS-X-ST-20C|ECSS-X-ST-20C|ECSS-X-ST-20C", Description = "exactly the revision named")]
        [TestCase("See ECSS-X-ST-20C Rev. 1.", "ECSS-X-ST-20C Rev. 1|ECSS-X-ST-20C Rev. 1|ECSS-X-ST-20C-Rev.1")]
        [TestCase("See ECSS-X-ST-20C Rev.9.", "ECSS-X-ST-20C Rev.9|ECSS-X-ST-20C Rev.9|-", Description = "no other revision instead")]
        [TestCase("See ECSS\u2011X\u2011ST\u201110\u201102.", "ECSS-X-ST-10-02|ECSS-X-ST-10-02|ECSS-X-ST-10-02C")]
        [TestCase("See ECSS-X-HB-10-02.", "ECSS-X-HB-10-02|ECSS-X-HB-10-02|-")]
        [TestCase("See ECSS-X-70-71A.", "ECSS-X-70-71A|ECSS-X-70-71A|-")]
        [TestCase("See ISO 9001:2015.", "ISO 9001:2015|ISO 9001:2015|-")]
        [TestCase("See MIL-STD-1553B and IPC-TM-650.", "MIL-STD-1553B|MIL-STD-1553B|-", "IPC-TM-650|IPC-TM-650|-")]
        public void Another_standard(string text, params string[] references) => this.Finds(text, references);

        [TestCase("See clause 5.2 of ECSS-X-ST-20.", "clause 5.2|ECSS-X-ST-20|ECSS-X-ST-20C-Rev.1/clause/5.2", "ECSS-X-ST-20|ECSS-X-ST-20|ECSS-X-ST-20C-Rev.1")]
        [TestCase("See ECSS-X-ST-20, clause 7.1.", "ECSS-X-ST-20|ECSS-X-ST-20|ECSS-X-ST-20C-Rev.1", "clause 7.1|ECSS-X-ST-20|ECSS-X-ST-20C-Rev.1/clause/7.1")]
        [TestCase(
            "See clause 5.2 and Annex B from the ECSS-X-ST-20 standard.",
            "clause 5.2|ECSS-X-ST-20|ECSS-X-ST-20C-Rev.1/clause/5.2", "Annex B|ECSS-X-ST-20|ECSS-X-ST-20C-Rev.1/clause/B", "ECSS-X-ST-20|ECSS-X-ST-20|ECSS-X-ST-20C-Rev.1")]
        [TestCase(
            "See ECSS-X-ST-20 clause 7.1 and annex B.",
            "ECSS-X-ST-20|ECSS-X-ST-20|ECSS-X-ST-20C-Rev.1", "clause 7.1|ECSS-X-ST-20|ECSS-X-ST-20C-Rev.1/clause/7.1", "annex B|ECSS-X-ST-20|ECSS-X-ST-20C-Rev.1/clause/B")]
        [TestCase("See clause 5.3 of ISO 9001.", "clause 5.3|ISO 9001|-", "ISO 9001|ISO 9001|-", Description = "never a clause of our own")]
        [TestCase("See ECSS-X-ST-20. In clause 5.3 it is blue.", "ECSS-X-ST-20|ECSS-X-ST-20|ECSS-X-ST-20C-Rev.1", "clause 5.3|-|ECSS-X-ST-10C/clause/5.3")]
        public void A_clause_of_another_standard(string text, params string[] references) => this.Finds(text, references);

        [Test]
        public void References_in_the_notes_follow_those_in_the_text()
        {
            Assert.That(
                this.finder.Find(Own, ["See clause 5.3.", "NOTE See clause 5.", "NOTE See clause 5.3."]).Select(reference => reference.Text),
                Is.EqualTo(new[] { "clause 5.3", "clause 5" }));
        }

        private static StandardIndex Standard(string designation, StandardStatus status, params string[] numbers) =>
            new(StandardDesignation.Parse(designation), status, numbers);

        private void Finds(string text, string[] references)
        {
            Assert.That(
                this.finder.Find(Own, [text])
                    .Select(found => $"{found.Text}|{found.Standard ?? "-"}|{found.Address?.Replace(Scheme, string.Empty) ?? "-"}"),
                Is.EqualTo(references));
        }
    }
}
