// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    [TestFixture]
    public class WordFileNameTests
    {
        private static readonly StandardDesignation[] Standards =
        [
            .. new[]
            {
                "ECSS-E-ST-10C", "ECSS-E-ST-10-02C", "ECSS-E-ST-10-02C-Rev.1", "ECSS-E-ST-10-03C-Rev.1", "ECSS-Q-ST-20C-Rev.2-Corr.1",
                "ECSS-Q-ST-30-09C", "ECSS-Q-ST-60-14C-Rev.1", "ECSS-Q-ST-60-14C-Rev.1-Corr.1", "ECSS-Q-ST-70B", "ECSS-Q-ST-70C",
            }.Select(StandardDesignation.Parse),
        ];

        [TestCase("ECSS-E-ST-10C(6March2009).doc", "ECSS-E-ST-10C")]
        [TestCase("ECSS-E-ST-10-02C-Rev.1(1February2018).docx", "ECSS-E-ST-10-02C-Rev.1")]
        [TestCase("ECSS-E-ST-10-02C_Rev1(1February2018).docx", "ECSS-E-ST-10-02C-Rev.1")]
        [TestCase("ECSS-E-ST-10-02C_Rev_1.docx", "ECSS-E-ST-10-02C-Rev.1")]
        [TestCase("ECSS-E-ST-10-02C-Rev-1.docx", "ECSS-E-ST-10-02C-Rev.1")]
        [TestCase("ECSS-E-ST-10-03C-Rev.1-Corr.1.docx", "ECSS-E-ST-10-03C-Rev.1")]
        [TestCase("ecss-e-st-10-02c rev. 1.DOCX", "ECSS-E-ST-10-02C-Rev.1")]
        [TestCase("ECSS-E-ST-10-02C(6March2009).doc", "ECSS-E-ST-10-02C")]
        [TestCase("ECSS-E-ST-10-03 Rev.1(31May2022).docx", "ECSS-E-ST-10-03C-Rev.1")]
        [TestCase("ECSS-Q-ST-30-09(1October2008).doc", "ECSS-Q-ST-30-09C")]
        [TestCase("ECSS-Q-ST-20C-Rev.2(1February2018).docx", "ECSS-Q-ST-20C-Rev.2-Corr.1")]
        [TestCase("ECSS-Q-ST-60-14C Rev.1-Corrigendum1(1May2020).docx", "ECSS-Q-ST-60-14C-Rev.1-Corr.1")]
        [TestCase("ECSS-Q-ST-60-14C Rev.1(1May2020).docx", "ECSS-Q-ST-60-14C-Rev.1")]
        [TestCase("ECSS-E-ST-10-02C_Rev.1(1February2018)_Annex A.docx", "ECSS-E-ST-10-02C-Rev.1")]
        public void A_name_gives_its_standard(string name, string expected)
        {
            Assert.That(WordFileName.Find(name, Standards)?.ToString(), Is.EqualTo(expected));
        }

        [TestCase("ECSS-E-ST-10-02C-Rev.2(1February2028).docx")]
        [TestCase("ECSS-E-ST-10-02D(1February2028).docx")]
        [TestCase("ECSS-E-ST-10-99C(1February2028).docx")]
        [TestCase("ECSS-Q-ST-70(1February2028).docx")]
        [TestCase("ECSS-P-00C.docx")]
        [TestCase("notes on ECSS-E-ST-10C.docx")]
        public void A_name_of_no_standard_or_of_several_gives_none(string name)
        {
            Assert.That(WordFileName.Find(name, Standards), Is.Null);
        }

        [TestCase("ECSS-X-ST-10C(1May2019).docx", "ECSS-X-ST-10C")]
        [TestCase("ecss-x-st-10-02c_rev.1-corrigendum2(1May2019).docx", "ECSS-X-ST-10-02C-Rev.1-Corr.2")]
        [TestCase("ECSS-X-ST-10(1May2019).docx", null)]
        [TestCase("ECSS-X-ST-10-Rev.1.docx", null)]
        [TestCase("notes.docx", null)]
        public void A_name_is_read_without_a_list_of_standards(string name, string? expected)
        {
            Assert.That(WordFileName.Read(name)?.ToString(), Is.EqualTo(expected));
        }

        [TestCase("ECSS-E-ST-20-08C_Rev.2(20April2023)_Annex A.docx", true)]
        [TestCase("ECSS-E-ST-20-08C_Rev.2(20April2023).docx", false)]
        public void An_annex_is_recognised(string name, bool expected)
        {
            Assert.That(WordFileName.IsAnnex(name), Is.EqualTo(expected));
        }
    }
}
