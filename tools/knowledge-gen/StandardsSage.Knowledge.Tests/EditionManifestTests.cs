// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;

    /// <summary>
    /// Tests <see cref="EditionManifest"/>.
    /// </summary>
    [TestFixture]
    public class EditionManifestTests
    {
        private static readonly DateOnly Day = new(2026, 12, 23);

        [Test]
        public void An_empty_manifest_has_no_default_and_no_accepted_licence()
        {
            Assert.Multiple(() =>
            {
                Assert.That(EditionManifest.Empty.GetIds(), Is.Empty);
                Assert.That(EditionManifest.Empty.DefaultOf("ecss"), Is.Null);
                Assert.That(EditionManifest.Empty.LicenceAcceptedOn("ecss"), Is.Null);
            });
        }

        [Test]
        public void The_first_edition_of_a_body_becomes_its_default_and_a_later_one_does_not()
        {
            var manifest = EditionManifest.Empty
                .WithEdition(Edition("ecss-2025-06-01"))
                .WithEdition(Edition("ecss-2026-02-03"))
                .WithEdition(Edition("body2-2024-01-01"));

            Assert.Multiple(() =>
            {
                Assert.That(manifest.DefaultOf("ecss"), Is.EqualTo(EditionId.Parse("ecss-2025-06-01")));
                Assert.That(manifest.DefaultOf("body2"), Is.EqualTo(EditionId.Parse("body2-2024-01-01")));
                Assert.That(
                    manifest.GetIds().Select(id => id.ToString()),
                    Is.EqualTo(new[] { "body2-2024-01-01", "ecss-2026-02-03", "ecss-2025-06-01" }));
            });
        }

        [Test]
        public void Changing_a_default_leaves_the_other_bodies_alone()
        {
            var manifest = EditionManifest.Empty
                .WithEdition(Edition("ecss-2025-06-01"))
                .WithEdition(Edition("ecss-2026-02-03"))
                .WithEdition(Edition("body2-2024-01-01"))
                .WithDefault(EditionId.Parse("ecss-2026-02-03"));

            Assert.Multiple(() =>
            {
                Assert.That(manifest.DefaultOf("ecss"), Is.EqualTo(EditionId.Parse("ecss-2026-02-03")));
                Assert.That(manifest.DefaultOf("body2"), Is.EqualTo(EditionId.Parse("body2-2024-01-01")));
            });
        }

        [Test]
        public void An_edition_that_is_not_installed_cannot_be_the_default()
        {
            Assert.That(
                () => EditionManifest.Empty.WithDefault(EditionId.Parse("ecss-2026-02-03")),
                Throws.ArgumentException.With.Message.Contains("ecss-2026-02-03"));
        }

        [Test]
        public void Installing_an_edition_again_keeps_one_entry()
        {
            var manifest = EditionManifest.Empty
                .WithEdition(Edition("ecss-2026-02-03"))
                .WithEdition(Edition("ecss-2026-02-03"));

            Assert.That(manifest.Editions, Has.Count.EqualTo(1));
        }

        [Test]
        public void A_licence_is_accepted_per_body_and_keeps_its_first_date()
        {
            var manifest = EditionManifest.Empty
                .WithLicenceAccepted("ecss", Day)
                .WithLicenceAccepted("ecss", Day.AddDays(30));

            Assert.Multiple(() =>
            {
                Assert.That(manifest.LicenceAcceptedOn("ecss"), Is.EqualTo(Day));
                Assert.That(manifest.LicenceAcceptedOn("body2"), Is.Null);
                Assert.That(manifest.WithEdition(Edition("ecss-2026-02-03")).LicenceAcceptedOn("ecss"), Is.EqualTo(Day));
            });
        }

        [Test]
        public void An_inconsistent_manifest_is_refused()
        {
            var none = new Dictionary<string, string>();
            var ecss = new Dictionary<string, string> { ["ecss"] = "ecss-2026-02-03" };
            var wrongBody = new Dictionary<string, string>(ecss) { ["body2"] = "ecss-2026-02-03" };
            var accepted = new LicenceAcceptance { Body = "ecss", AcceptedOn = Day };

            Assert.Multiple(() =>
            {
                Assert.That(() => EditionManifest.Build([Edition("../x")], none, []), Throws.ArgumentException);
                Assert.That(
                    () => EditionManifest.Build([Edition("ecss-2026-02-03"), Edition("ecss-2026-02-03")], ecss, []),
                    Throws.ArgumentException.With.Message.Contains("twice"));
                Assert.That(
                    () => EditionManifest.Build([Edition("ecss-2026-02-03")], none, []),
                    Throws.ArgumentException.With.Message.Contains("no default"));
                Assert.That(() => EditionManifest.Build([Edition("ecss-2026-02-03")], wrongBody, []), Throws.ArgumentException);
                Assert.That(() => EditionManifest.Build([], none, [accepted, accepted]), Throws.ArgumentException);
                Assert.That(() => EditionManifest.Build([], none, [accepted with { Body = "E/.." }]), Throws.ArgumentException);
            });
        }

        private static InstalledEdition Edition(string edition) => new() { Edition = edition };
    }
}
