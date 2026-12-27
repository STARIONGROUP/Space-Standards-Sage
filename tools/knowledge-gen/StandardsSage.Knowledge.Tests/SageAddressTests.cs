// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Tests <see cref="SageAddress"/>.
    /// </summary>
    [TestFixture]
    public class SageAddressTests
    {
        private const string Standard = "standardssage://ecss-2026-02-03/ECSS-X-ST-10C-Rev.1";

        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");

        private static readonly StandardDesignation Designation = StandardDesignation.Parse("ECSS-X-ST-10C Rev.1");

        [Test]
        public void Each_form_is_written_with_its_target_encoded()
        {
            Assert.Multiple(() =>
            {
                Assert.That(SageAddress.Standard(Edition, Designation), Is.EqualTo(Standard));
                Assert.That(SageAddress.Requirement(Edition, Designation, "A.2.1<5.2>a"), Is.EqualTo($"{Standard}/req/A.2.1%3C5.2%3Ea"));
                Assert.That(SageAddress.SourceId(Edition, Designation, "ECSS-X-ST-10_01/2"), Is.EqualTo($"{Standard}/id/ECSS-X-ST-10_01%2F2"));
                Assert.That(SageAddress.Clause(Edition, Designation, "5.2"), Is.EqualTo($"{Standard}/clause/5.2"));
            });
        }

        [TestCase(Standard, SageAddressKind.Standard, null)]
        [TestCase(Standard + "/req/A.2.1%3C5.2%3Ea", SageAddressKind.Requirement, "A.2.1<5.2>a")]
        [TestCase(Standard + "/id/ECSS-X-ST-10_01%2F2", SageAddressKind.SourceId, "ECSS-X-ST-10_01/2")]
        [TestCase(Standard + "/clause/5.2", SageAddressKind.Clause, "5.2")]
        [TestCase(Standard + "/def/gizmo%20lid", SageAddressKind.Definition, "gizmo lid")]
        [TestCase(Standard + "/def/a%2Fc%20%28gizmo%29", SageAddressKind.Definition, "a/c (gizmo)")]
        [TestCase(Standard + "/def/~4", SageAddressKind.Definition, "~4")]
        [TestCase(Standard + "/table/5-1", SageAddressKind.Table, "5-1")]
        [TestCase(Standard + "/table/~4", SageAddressKind.Table, "~4")]
        [TestCase(Standard + "/figure/5-1", SageAddressKind.Figure, "5-1")]
        public void An_address_that_is_read_is_written_the_same(string text, SageAddressKind kind, string? target)
        {
            var read = SageAddress.TryParse(text, out var address);

            Assert.Multiple(() =>
            {
                Assert.That(read, Is.True);
                Assert.That(address!.Edition, Is.EqualTo(Edition));
                Assert.That(address.Designation, Is.EqualTo(Designation));
                Assert.That(address.Kind, Is.EqualTo(kind));
                Assert.That(address.Target, Is.EqualTo(target));
                Assert.That(address.ToString(), Is.EqualTo(text));
            });
        }

        [TestCase("standardssage://ecss-2026-02-03/ECSS-X-ST-10C-Rev.1/req/A.2.1<5.2>a")]
        [TestCase("StandardsSage://ecss-2026-02-03/ECSS-X-ST-10C%20Rev.1/req/A.2.1%3c5.2%3ea")]
        public void Another_way_to_write_the_same_address_is_read(string text)
        {
            Assert.Multiple(() =>
            {
                Assert.That(SageAddress.TryParse(text, out var address), Is.True);
                Assert.That(address!.ToString(), Is.EqualTo($"{Standard}/req/A.2.1%3C5.2%3Ea"));
            });
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("ECSS-X-ST-10C-Rev.1/req/5.1a")]
        [TestCase("https://ecss-2026-02-03/ECSS-X-ST-10C-Rev.1/req/5.1a")]
        [TestCase("standardssage://ecss-2026-02-03")]
        [TestCase("standardssage://ecss/ECSS-X-ST-10C-Rev.1/req/5.1a")]
        [TestCase("standardssage://ecss-2026-02-03/ECSS-X-ST-10/req/5.1a", Description = "no issue")]
        [TestCase("standardssage://ecss-2026-02-03/..%2F..%2FECSS-X-ST-10C/req/5.1a")]
        [TestCase(Standard + "/")]
        [TestCase(Standard + "/req")]
        [TestCase(Standard + "/req/")]
        [TestCase(Standard + "/REQ/5.1a")]
        [TestCase(Standard + "/note/5.1a")]
        [TestCase(Standard + "/req/5.1a/more")]
        public void Any_other_text_is_not_an_address(string? text)
        {
            Assert.Multiple(() =>
            {
                Assert.That(SageAddress.TryParse(text, out var address), Is.False);
                Assert.That(address, Is.Null);
            });
        }
    }
}
