// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    [TestFixture]
    public class TableReferenceFinderTests
    {
        [TestCase("The gizmo is as in Table 5-1.", "table 5-1")]
        [TestCase("The gizmo is as in table 5\u20111 and Figure A.2.", "table 5-1", "figure A-2")]
        [TestCase("See Tables 5-1, 5-3 and 6-1.", "table 5-1", "table 5-3", "table 6-1")]
        [TestCase("See Table 5-1 to 5-4.", "table 5-1", "table 5-2", "table 5-3", "table 5-4")]
        [TestCase("See Tables 5-1 through 5-3.", "table 5-1", "table 5-2", "table 5-3")]
        [TestCase("See Tables 5-1 to 5-99.", "table 5-1", "table 5-99", Description = "too long to be a range")]
        [TestCase("See Table 5-1 to 6-2.", "table 5-1", "table 6-2")]
        [TestCase("See Tables 5-1\u20135-3.", "table 5-1", "table 5-2", "table 5-3")]
        [TestCase("See Tables 5-1\u20135-3 and 6-1.", "table 5-1", "table 5-2", "table 5-3", "table 6-1")]
        [TestCase("See Tables A-1\u2013A-3.", "table A-1", "table A-2", "table A-3")]
        [TestCase("See Table 5\u20131.", "table 5-1")]
        [TestCase("See Table 5-1a.", "table 5-1")]
        [TestCase("See Table 5-1; 3 gizmos are blue.", "table 5-1")]
        [TestCase("The gizmos are:\n1.\tof Table 5-1,\n2.\tblue.", "table 5-1")]
        [TestCase("See Table 5-1. See Table 5-1 again.", "table 5-1")]
        [TestCase("The table is blue, and so are 5 figures.")]
        public void The_tables_and_figures_of_a_text_are_found(string text, params string[] expected)
        {
            var found = TableReferenceFinder.Find(SyntheticRecord.Of("X_01", text));

            Assert.That(found.Select(reference => $"{reference.Kind.ToString().ToLowerInvariant()} {reference.Number}"), Is.EqualTo(expected));
            Assert.That(found.Select(reference => reference.Document), Is.All.Null);
        }

        [TestCase("See Table 5-1 of ECSS-X-ST-99.", "ECSS-X-ST-99")]
        [TestCase("See ECSS-X-ST-99C Rev.1, Table 5-1.", "ECSS-X-ST-99C Rev.1")]
        [TestCase("See Table 5-1 in ISO 12345.", "ISO 12345")]
        [TestCase("See Table 5-1 of ECSS-X-ST-10-02.", "ECSS-X-ST-10-02")]
        [TestCase("See ECSS-X-ST-10-02C, Table 5-1.", "ECSS-X-ST-10-02C")]
        [TestCase("See Table 5-1 of ECSS-X-ST-100.", "ECSS-X-ST-100")]
        [TestCase("See Table 5-1 of ECSS-X-ST-10.", null)]
        [TestCase("See Table 5-1 of ECSS-X-ST-10C.", null)]
        [TestCase("See Table 5-1 of ECSS-X-ST-10 Rev.1.", null)]
        [TestCase("The gizmo is as in ISO 1234. Table 5-1 has its colours.", null)]
        public void A_table_of_another_document_is_known_to_be_of_it(string text, string? document)
        {
            Assert.That(
                TableReferenceFinder.Find(SyntheticRecord.Of("X_01", text)).Single(),
                Is.EqualTo(new TableReference("X_01", TableKind.Table, "5-1", document)));
        }

        [Test]
        public void The_notes_are_read_too()
        {
            var requirement = SyntheticRecord.Of("X_01", "The gizmo is blue.") with { Notes = ["See Figure 3-1.", "Or not."] };

            Assert.That(TableReferenceFinder.Find(requirement).Single().Number, Is.EqualTo("3-1"));
        }
    }
}
