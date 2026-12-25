// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Tests <see cref="NumberOrder"/>.
    /// </summary>
    [TestFixture]
    public class NumberOrderTests
    {
        [Test]
        public void Numbers_are_ordered_as_a_standard_prints_them()
        {
            string[] printed =
            [
                "4", "4.1a", "5", "5a", "5.1", "5.1a", "5.1b", "5.1z", "5.1aa", "5.1.1a", "5.2a", "5.10a", "10.1a",
                "A", "A.2.1<5.2>a", "A.2.1<5.2>b", "A.2.1<5.10>a", "A.10", "B.1a",
            ];

            Assert.Multiple(() =>
            {
                Assert.That(printed.Reverse().Order(NumberOrder.Instance), Is.EqualTo(printed));
                Assert.That(NumberOrder.Instance.Compare("5.1a", "5.1a"), Is.Zero);
                Assert.That(NumberOrder.Instance.Compare("5.1a", "5.1.a"), Is.Not.Zero, "two different numbers");
                Assert.That(NumberOrder.Instance.Compare(null, "5"), Is.Negative);
            });
        }
    }
}
