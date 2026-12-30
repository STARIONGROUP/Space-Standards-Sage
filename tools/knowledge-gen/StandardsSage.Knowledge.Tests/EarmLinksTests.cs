// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Tests <see cref="EarmLinks"/>: which links of a page are exports, and of which date.
    /// </summary>
    [TestFixture]
    public class EarmLinksTests
    {
        [TestCase("EARM_ECSS_export(DOORS-v1.0_3Feb2026).xlsx", "ecss-2026-02-03")]
        [TestCase("EARM_ECSS_export(DOORS-v1.0_November2025).xlsx", "ecss-2025-11-01")]
        [TestCase("EARM_ECSS_export(DOORS-v1.0_Dec2024).xlsx", "ecss-2024-12-01", Description = "the 0 is of the version")]
        [TestCase("EARM_ECSS_export(DOORS-v0.9_v2_21Feb2023).xlsx", "ecss-2023-02-21")]
        [TestCase("EARM_ECSS_export(DOORS-v0.9_5 Oct 2022).xlsx", "ecss-2022-10-05")]
        [TestCase("EARM_ECSS_export(DOORS-v0.8_Oct 2020).xlsx", "ecss-2020-10-01")]
        [TestCase("EARM_ECSS_export(DOORS-v0.7_May 2019)_incl.-Statistics.xlsx", "ecss-2019-05-01")]
        [TestCase("EARM_v2_Dec2024.xlsx", "ecss-2024-12-01")]
        [TestCase("EARM_v1.10_Sept-2024.xlsx", "ecss-2024-09-01")]
        [TestCase("EARM_15-march-2027.xlsx", "ecss-2027-03-15")]
        [TestCase("EARM_3rd_Mar2026.xlsx", "ecss-2026-03-03")]
        [TestCase("EARM_1st March 2026.xlsx", "ecss-2026-03-01")]
        [TestCase("EARM_22nd-Mar2026.xlsx", "ecss-2026-03-22")]
        [TestCase("EARM_14thMar2026.xlsx", "ecss-2026-03-14")]
        [TestCase("EARM_31Feb2026.xlsx", null)]
        [TestCase("EARM_ECSS_export(DOORS-v1.1).xlsx", null)]
        [TestCase("EARM_export2026.xlsx", null, Description = "export is no month")]
        [TestCase("EARM_Dec20245.xlsx", null)]
        public void The_name_of_a_file_says_its_date(string fileName, string? edition)
        {
            Assert.That(EarmLinks.EditionOf(fileName)?.ToString(), Is.EqualTo(edition));
        }

        [Test]
        public void Only_exports_on_the_site_itself_are_links_and_each_counts_once()
        {
            const string Html = """
                <a class="x" href="https://ecss.nl/a/EARM_ECSS_export(DOORS-v1.0_3Feb2026).xlsx" target="_blank">one</a>
                <a href="https://ecss.nl/a/EARM_ECSS_export(DOORS-v1.0_3Feb2026).xlsx">one again</a>
                <A HREF = '/b/EARM_5 Oct 2022.xlsx'>relative, with spaces</A>
                <a href="https://ecss.nl/c/EARM%20Dec2024.xlsx?a=1&amp;b=2">escaped</a>
                <a href="https://ecss.nl/earm/">no file</a>
                <a href="https://ecss.nl/a/Glossary_3Feb2026.xlsx">no export</a>
                <a href="https://ecss.nl/a/EARM_3Feb2026.xlsx.exe">no workbook</a>
                <a href="https://ecss.nl/a/EARM_%0A3Feb2026.xlsx">a line end in the name</a>
                <a href="mailto:earm@ecss.nl">no website</a>
                <a href="http://ecss.nl/a/EARM_4Feb2026.xlsx">not secure</a>
                <a href="https://ecss.nl.example.com/a/EARM_5Feb2026.xlsx">another site</a>
                <a href="https://">no address</a>
                <a data-href="https://ecss.nl/a/EARM_6Feb2026.xlsx">no link</a>
                """;

            var all = EarmLinks.Find(Html, new Uri("https://ecss.nl/earm/"));
            var links = all.Where(link => link.IsExpected);

            Assert.That(
                links.Select(link => (link.FileName, link.Address.AbsoluteUri, link.Edition?.ToString())),
                Is.EqualTo(new[]
                {
                    ("EARM_ECSS_export(DOORS-v1.0_3Feb2026).xlsx", "https://ecss.nl/a/EARM_ECSS_export(DOORS-v1.0_3Feb2026).xlsx", "ecss-2026-02-03"),
                    ("EARM_5 Oct 2022.xlsx", "https://ecss.nl/b/EARM_5%20Oct%202022.xlsx", "ecss-2022-10-05"),
                    ("EARM Dec2024.xlsx", "https://ecss.nl/c/EARM%20Dec2024.xlsx?a=1&b=2", "ecss-2024-12-01"),
                }));
            Assert.That(
                all.Where(link => !link.IsExpected).Select(link => link.Address.AbsoluteUri),
                Is.EqualTo(new[]
                {
                    "https://ecss.nl/a/EARM_%0A3Feb2026.xlsx",
                    "http://ecss.nl/a/EARM_4Feb2026.xlsx",
                    "https://ecss.nl.example.com/a/EARM_5Feb2026.xlsx",
                }),
                "these look like an export, and are only told of");
        }
    }
}
