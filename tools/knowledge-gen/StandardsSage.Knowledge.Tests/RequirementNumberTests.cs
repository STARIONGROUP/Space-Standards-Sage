// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Tests <see cref="RequirementNumber"/>, on each form of number the EARM has.
    /// </summary>
    [TestFixture]
    public class RequirementNumberTests
    {
        [TestCase("5a", "5")]
        [TestCase("5.2.1a", "5.2.1")]
        [TestCase("5.2.1ab", "5.2.1")]
        [TestCase("A.2.1<5>a", "A.2.1")]
        [TestCase("A.2.1<5.2.3>b", "A.2.1")]
        [TestCase("A.2.1a", "A.2.1")]
        [TestCase("B.2c", "B.2")]
        [TestCase("4.4.4.5.3.1", "4.4.4.5.3.1", Description = "without a letter")]
        [TestCase("4.2.2.2a.1", "4.2.2.2", Description = "an item with a row of its own")]
        [TestCase("H.2.2.<5>a", "H.2.2", Description = "a stray dot")]
        [TestCase("C.2.2.2.a", "C.2.2.2", Description = "a stray dot")]
        [TestCase("REQ-1", null)]
        [TestCase("", null)]
        [TestCase(null, null)]
        public void The_clause_is_the_start_of_the_number(string? number, string? clause) =>
            Assert.That(RequirementNumber.ClauseOf(number), Is.EqualTo(clause));

        [TestCase("5.2.1", "5.2")]
        [TestCase("A.2", "A")]
        [TestCase("5", null)]
        [TestCase("A", null)]
        public void A_clause_is_a_direct_part_of_the_one_above_it(string clause, string? parent) =>
            Assert.That(RequirementNumber.ParentOf(clause), Is.EqualTo(parent));

        [TestCase("5.2", "5.2", true)]
        [TestCase("5.2.1", "5.2", true)]
        [TestCase("A.2.1", "A", true)]
        [TestCase("5.21", "5.2", false, Description = "starts with the same characters")]
        [TestCase("5", "5.2", false)]
        [TestCase(null, "5.2", false)]
        public void A_clause_includes_its_subclauses(string? clause, string other, bool within) =>
            Assert.That(RequirementNumber.IsWithin(clause, other), Is.EqualTo(within));

        [Test]
        public void The_clauses_are_those_with_requirements_and_those_above_them()
        {
            var requirements = new[] { "5.10.1", "A.2.1", "5.2", null, "5.2" }.Select(clause => SyntheticRecord.Of("X_01", "The gizmo.", clause));

            Assert.That(RequirementNumber.ClausesOf(requirements), Is.EqualTo(new[] { "5", "5.2", "5.10", "5.10.1", "A", "A.2", "A.2.1" }));
        }
    }
}
