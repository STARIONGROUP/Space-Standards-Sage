// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.IO;
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Reads a few real Word files, when the checkout holds an edition with imported ones. They are never committed,
    /// so in CI this is skipped. Nothing of their text appears here or in a failure.
    /// </summary>
    [TestFixture]
    [Category("RealWord")]
    public class RealWordTests
    {
        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");

        [TestCase("ECSS-E-ST-10-02C-Rev.1", WordMatchKind.Text, 192, TestName = "A file without identifiers")]
        [TestCase("ECSS-E-ST-40C-Rev.1", WordMatchKind.Identifier, 782, TestName = "A file with identifiers")]
        [TestCase("ECSS-E-ST-34C", WordMatchKind.Text, 229, TestName = "A file that was converted")]
        public void Every_requirement_of_a_standard_is_found(string designation, WordMatchKind kind, int count)
        {
            var standard = StandardDesignation.Parse(designation);
            var layout = SageLayout.FindCheckout() is { } checkout ? new SageLayout(checkout) : null;

            if (layout is null || !layout.Requirements(Edition, standard).Exists || !layout.Word(Edition, standard).Exists)
            {
                Assert.Ignore($"{designation} is not imported in this checkout");
            }

            var requirements = GeneratedFiles.Requirements(layout, Edition, standard).Requirements;
            var matches = WordMatcher.Match(requirements, new WordReader().Read(layout.Word(Edition, standard).GetFiles("*.docx").Single()));
            var missing = requirements.Where(requirement => requirement.Kind != RequirementKind.Deleted)
                .Except(matches.Select(match => match.Requirement)).Select(requirement => requirement.Number);

            Assert.Multiple(() =>
            {
                Assert.That(missing, Is.Empty);
                Assert.That(matches.Count(match => match.Kind == kind), Is.EqualTo(count));
            });
        }
    }
}
