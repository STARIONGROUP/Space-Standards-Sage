// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Tests what <see cref="SageQuery.Compare(string, string?, string?, int, string?, string?)"/> and
    /// <see cref="SageQuery.CompareEditions"/> give between two editions of which the older one is not the default.
    /// </summary>
    [TestFixture]
    public class SageQueryEditionsTests
    {
        private const string Older = "ecss-2025-11-01";
        private const string Newer = "ecss-2026-02-03";
        private const string Same = "ECSS-X-ST-10C";

        private DirectoryInfo home = null!;
        private ServiceProvider provider = null!;
        private ISageQuery query = null!;

        [OneTimeSetUp]
        public async Task OneTimeSetUp()
        {
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-editions-{Guid.NewGuid():N}"));
            this.provider = new ServiceCollection().AddSageKnowledge(options => options.RepositoryRoot = this.home).BuildServiceProvider();
            this.query = this.provider.GetRequiredService<ISageQuery>();

            await SyntheticEdition.InstallAsync(this.provider, EditionId.Parse(Newer), NewerCorpus());
            await SyntheticEdition.InstallAsync(this.provider, EditionId.Parse(Older), OlderCorpus());
            this.AddWhatWordFilesGive();
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            this.provider.Dispose();
            this.home.Delete(recursive: true);
        }

        [TestCase("A_01", "Text", RequirementPairing.SourceId)]
        [TestCase("A_02", "Renumbered", RequirementPairing.SourceId)]
        [TestCase("A_03", "Notes", RequirementPairing.SourceId)]
        [TestCase("A_06", "Added", null, Description = "its identifier was that of another one")]
        [TestCase("A_08", "Text", RequirementPairing.SourceId, Description = "the number says that it is the same one, whatever the source marks")]
        [TestCase("A_09", "Added", null)]
        public void One_revision_is_compared_between_two_editions(string id, string differences, RequirementPairing? pairedBy)
        {
            var item = this.query.Compare(Same, fromEdition: Older).Value!.Items.Single(item => item.To?.SourceId == id);

            Assert.That((string.Join(' ', item.Differences), item.PairedBy, item.Change), Is.EqualTo((differences, pairedBy, (RequirementChange?)null)));
        }

        [Test]
        public void The_answer_says_which_editions_it_is_about_and_what_is_uncertain()
        {
            var answer = this.query.Compare(Same, fromEdition: Older).Value!;
            var changed = answer.Items.Single(item => item.To?.SourceId == "A_01");

            Assert.Multiple(() =>
            {
                Assert.That((answer.From, answer.FromEdition, answer.To, answer.ToEdition), Is.EqualTo((Same, Older, Same, Newer)));
                Assert.That(
                    (answer.Total, answer.Added, answer.Removed, answer.Renumbered, answer.Changed, answer.MarkedOnly, answer.Unchanged),
                    Is.EqualTo((7, 2, 1, 1, 3, 0, 2)),
                    "what the source marks as changed says nothing here");
                Assert.That(answer.Items.Single(item => item.To is null).From?.SourceId, Is.EqualTo("A_05"));
                Assert.That(answer.Warnings, Has.Count.EqualTo(2));
                Assert.That(answer.Warnings[0], Does.StartWith("1 requirements have another identifier in the newer edition"));
                Assert.That(answer.Warnings[1], Does.StartWith("1 requirements of the older edition are not"));
                Assert.That(
                    new[] { changed.From!, changed.To! }.Select(side => this.query.Resolve(side.Address).Value?.Requirement?.Text),
                    Is.EqualTo(new[] { "The gizmo is blue.", "The gizmo is green." }),
                    "each address is of its own edition");
            });
        }

        [TestCase("ECSS-X-ST-20", null, "ECSS-X-ST-20C", "ECSS-X-ST-20C-Rev.1", Description = "the one in force in each")]
        [TestCase("ECSS-X-ST-20C", null, "ECSS-X-ST-20C", "ECSS-X-ST-20C")]
        [TestCase("ECSS-X-ST-20C", " ", "ECSS-X-ST-20C", "ECSS-X-ST-20C")]
        [TestCase("ECSS-X-ST-20C", "ECSS-X-ST-20", "ECSS-X-ST-20C", "ECSS-X-ST-20C-Rev.1")]
        public void Without_a_newer_revision_it_is_what_the_older_one_was_called(string from, string? to, string older, string newer)
        {
            var answer = this.query.Compare(from, to, edition: Newer, fromEdition: Older).Value!;

            Assert.That((answer.From, answer.To), Is.EqualTo((older, newer)));
        }

        [Test]
        public void Two_revisions_of_two_editions_have_what_the_source_says()
        {
            var item = this.query.Compare("ECSS-X-ST-20", fromEdition: Older).Value!.Items[0];

            Assert.That((item.Differences.Single(), item.Change), Is.EqualTo((RequirementDifference.MarkedOnly, RequirementChange.NormativeChange)));
        }

        [Test]
        public void Identifiers_that_moved_between_the_editions_do_not_count_between_two_revisions()
        {
            var answer = this.query.Compare("ECSS-X-ST-95", fromEdition: Older).Value!;
            var item = answer.Items.Single();

            Assert.Multiple(() =>
            {
                Assert.That((answer.From, answer.To, answer.Unchanged), Is.EqualTo(("ECSS-X-ST-95C", "ECSS-X-ST-95C-Rev.1", 2)));
                Assert.That(
                    (item.From?.SourceId, item.To?.SourceId, item.Differences.Single(), item.PairedBy),
                    Is.EqualTo(("M_03", "M_02", RequirementDifference.Text, RequirementPairing.Wording)));
                Assert.That(answer.Warnings.Single(), Does.StartWith("3 requirements have another identifier in the newer revision"));
            });
        }

        [Test]
        public void Without_the_older_revision_in_the_newer_edition_a_warning_says_that_identifiers_can_have_moved()
        {
            var answer = this.query.Compare("ECSS-X-ST-97", fromEdition: Older).Value!;

            Assert.Multiple(() =>
            {
                Assert.That(answer.Items.Single().PairedBy, Is.EqualTo(RequirementPairing.SourceId));
                Assert.That(answer.Warnings.Single(), Does.Contain($"edition {Newer} does not hold ECSS-X-ST-97C to see"));
                Assert.That(this.query.Compare("ECSS-X-ST-20", fromEdition: Older).Value!.Warnings, Is.Empty, "it holds that one");
            });
        }

        [Test]
        public void A_revision_that_only_the_newer_edition_has_is_named_as_between()
        {
            var answer = this.query.Compare("ECSS-X-ST-85", fromEdition: Older).Value!;

            Assert.That((answer.From, answer.To, answer.Warnings.Single()[..52]), Is.EqualTo(
                ("ECSS-X-ST-85C", "ECSS-X-ST-85C-Rev.2", "ECSS-X-ST-85C Rev.1 came between these two. 'change'")));
        }

        [Test]
        public void A_standard_whose_requirements_cannot_be_read_is_an_error_and_not_unchanged()
        {
            var file = this.provider.GetRequiredService<ISageLayout>().Requirements(EditionId.Parse(Older), StandardDesignation.Parse("ECSS-X-ST-30C")).FullName;
            File.Move(file, $"{file}.away");

            try
            {
                Assert.That(() => this.query.CompareEditions(Older), Throws.InstanceOf<KnowledgeUnreadableException>().With.Message.Contains("ECSS-X-ST-30C"));
            }
            finally
            {
                File.Move($"{file}.away", file);
            }
        }

        [Test]
        public void A_blank_older_edition_is_the_same_as_none() =>
            Assert.That(this.query.Compare("ECSS-X-ST-20C", fromEdition: " ").Value?.FromEdition, Is.EqualTo(Newer));

        [Test]
        public void The_same_edition_on_both_sides_needs_two_revisions()
        {
            var misses = new[] { this.query.Compare("ECSS-X-ST-20C", fromEdition: Newer).Miss!, this.query.Compare(Same, " ", fromEdition: Newer).Miss! };
            var answer = this.query.Compare("ECSS-X-ST-20C", "ECSS-X-ST-20C Rev.1", fromEdition: Newer).Value!;

            Assert.Multiple(() =>
            {
                Assert.That(misses.Select(miss => (miss.Reason, miss.Suggestions.Single())), Has.All.EqualTo((MissReason.Edition, Older)));
                Assert.That(misses.Select(miss => miss.Message), Has.All.StartsWith($"Both sides are edition {Newer}."));
                Assert.That((answer.FromEdition, answer.ToEdition, answer.To), Is.EqualTo((Newer, Newer, "ECSS-X-ST-20C-Rev.1")));
            });
        }

        [Test]
        public void A_cursor_is_of_both_editions()
        {
            const string To = "ECSS-X-ST-20C Rev.1";
            var cursor = this.query.Compare("ECSS-X-ST-20C", To, limit: 1, fromEdition: Older).Value!.NextCursor;

            Assert.Multiple(() =>
            {
                Assert.That(this.query.Compare("ECSS-X-ST-20C", To, cursor, fromEdition: Older).Value?.Position, Is.EqualTo(2));
                Assert.That(
                    this.query.Compare("ECSS-X-ST-20C", To, cursor).Miss?.Reason, Is.EqualTo(MissReason.Cursor), "that is within the newer edition, although as much differs");
            });
        }

        [Test]
        public void The_standards_that_differ_are_listed_with_counts()
        {
            var result = this.query.CompareEditions(Older);
            var answer = result.Value!;

            Assert.Multiple(() =>
            {
                Assert.That((answer.FromEdition, answer.ToEdition, answer.Total, answer.Unchanged), Is.EqualTo((Older, Newer, 17, 2)));
                Assert.That(
                    answer.Items.Select(item => $"{item.Designation} {string.Join('+', item.Differences)} {item.FromStatus}>{item.ToStatus} {item.SupersededBy}"),
                    Is.EqualTo(new[]
                    {
                        "ECSS-X-ST-10C Requirements Active>Active ",
                        "ECSS-X-ST-11C Requirements Active>Active ",
                        "ECSS-X-ST-12C Requirements Active>Active ",
                        "ECSS-X-ST-20C Status Active>Superseded ECSS-X-ST-20C-Rev.1",
                        "ECSS-X-ST-20C-Rev.1 Added >Active ",
                        "ECSS-X-ST-40C Removed Active> ",
                        "ECSS-X-ST-60C Status+Requirements Active>Superseded ",
                        "ECSS-X-ST-70C Requirements Active>Active ",
                        "ECSS-X-ST-80C Requirements Active>Active ",
                        "ECSS-X-ST-85C Status Active>Superseded ECSS-X-ST-85C-Rev.2",
                        "ECSS-X-ST-85C-Rev.1 Added >Superseded ECSS-X-ST-85C-Rev.2",
                        "ECSS-X-ST-85C-Rev.2 Added >Active ",
                        "ECSS-X-ST-90C Requirements Active>Active ",
                        "ECSS-X-ST-95C Status Active>Superseded ECSS-X-ST-95C-Rev.1",
                        "ECSS-X-ST-95C-Rev.1 Added >Active ",
                        "ECSS-X-ST-97C Removed Active> ",
                        "ECSS-X-ST-97C-Rev.1 Added >Active ",
                    }));
                Assert.That(
                    answer.Items.Select(item => item.Requirements).OfType<RequirementCounts>(),
                    Is.EqualTo(new RequirementCounts[]
                    {
                        new(2, 1, 1, 3), new(1, 0, 0, 0), new(0, 1, 0, 0), new(0, 0, 0, 1), new(0, 0, 0, 1), new(0, 0, 1, 0), new(0, 0, 0, 1),
                    }),
                    "one more or one less at the end counts too");
                Assert.That(
                    answer.Items.Where(item => item.Title is not null).Select(item => $"{item.Designation} {item.Title}"),
                    Is.EqualTo(new[] { "ECSS-X-ST-10C Gizmos", "ECSS-X-ST-40C Wibbles", "ECSS-X-ST-60C Cables" }),
                    "that of the newer edition, if it has one");
                Assert.That((result.Grounding?.Tier, result.Grounding?.Edition), Is.EqualTo((GroundingTier.Derived, Newer)));
            });
        }

        [TestCase("ecss-1999-01-01", null, "'ecss-1999-01-01'")]
        [TestCase(Older, "ecss-1999-01-01", "'ecss-1999-01-01'")]
        [TestCase(Older, "other-2026-01-01", "no ECSS edition 'other-2026-01-01'")]
        public void An_edition_that_is_not_installed_is_named(string older, string? newer, string expected)
        {
            var misses = new[] { this.query.Compare(Same, edition: newer, fromEdition: older).Miss, this.query.CompareEditions(older, newer).Miss };

            Assert.Multiple(() =>
            {
                Assert.That(misses.Select(miss => miss?.Reason), Has.All.EqualTo(MissReason.Edition));
                Assert.That(misses.Select(miss => miss?.Message), Has.All.Contains(expected));
                Assert.That(misses.Select(miss => miss?.Suggestions), Has.All.EquivalentTo(new[] { Older, Newer }));
            });
        }

        [Test]
        public void An_edition_that_lacks_the_standard_is_named()
        {
            Assert.Multiple(() =>
            {
                Assert.That(
                    this.query.Compare("ECSS-X-ST-20C Rev.1", fromEdition: Older).Miss?.Message,
                    Does.StartWith($"Edition {Older} does not hold ECSS-X-ST-20 as ECSS-X-ST-20C Rev.1"));
                Assert.That(this.query.Compare("ECSS-X-ST-40C", fromEdition: Older).Miss?.Message, Does.StartWith($"Edition {Newer} holds no standard ECSS-X-ST-40"));
            });
        }

        [Test]
        public void One_edition_has_nothing_to_compare_and_the_other_one_is_named()
        {
            var miss = this.query.CompareEditions(Newer).Miss!;

            Assert.That((miss.Reason, string.Join(' ', miss.Suggestions)), Is.EqualTo((MissReason.Edition, Older)));
        }

        [Test]
        public void The_newer_edition_as_the_older_one_and_a_blank_one_are_refused()
        {
            Assert.Multiple(() =>
            {
                Assert.That(
                    () => this.query.Compare(Same, edition: Older, fromEdition: Newer),
                    Throws.ArgumentException.With.Message.Contains($"Edition {Newer} is newer than {Older}"));
                Assert.That(() => this.query.CompareEditions(Newer, Older), Throws.ArgumentException.With.Message.Contains("'fromEdition'"));
                Assert.That(() => this.query.CompareEditions(" "), Throws.ArgumentException.With.Message.Contains("Name the older edition"));
            });
        }

        private static SyntheticEarm OlderCorpus() => new SyntheticEarm().DataSheet(
            "Current",
            SyntheticEarm.Row(Same, "5.1a", "A_01", "The gizmo is blue."),
            SyntheticEarm.Row(Same, "5.1b", "A_02", "The wibble is round."),
            SyntheticEarm.Row(Same, "5.1c", "A_03", "The door is flat.", "NOTE One."),
            SyntheticEarm.Row(Same, "5.1d", "A_04", "The lamp is lit."),
            SyntheticEarm.Row(Same, "5.1e", "A_05", "The shed is empty."),
            SyntheticEarm.Row(Same, "5.1f", "A_06", "The long spring of the wibble is new."),
            SyntheticEarm.Row(Same, "5.1h", "A_08", "The roof is old and wide."),
            SyntheticEarm.Row("ECSS-X-ST-20C", "5.1a", "B_01", "The crate is as in Table 5-1."),
            SyntheticEarm.Row("ECSS-X-ST-20C", "5.1b", "B_02", "The ladder is as in Table 5-2."),
            SyntheticEarm.Row("ECSS-X-ST-30C", "5.1a", "C_01", "The lever is long."),
            SyntheticEarm.Row("ECSS-X-ST-40C", "5.1a", "D_01", "The rope is long."),
            SyntheticEarm.Row("ECSS-X-ST-50C", "5.1a", "E_01", "The gizmo\u00A0is on\u2011board."),
            SyntheticEarm.Row("ECSS-X-ST-60C", "5.1a", "F_01", "The cable is thin."),
            SyntheticEarm.Row("ECSS-X-ST-70C", "5.1a", "G_01", "The bolt is short.", "NOTE One."),
            SyntheticEarm.Row("ECSS-X-ST-80C", "5.1a", "H_01", "The chain is short."),
            SyntheticEarm.Row("ECSS-X-ST-85C", "5.1a", "I_01", "The plate is flat."),
            SyntheticEarm.Row("ECSS-X-ST-90C", "5.1a", "J_01", "The wheel is round.", type: "Recommendation"),
            SyntheticEarm.Row("ECSS-X-ST-11C", "5.1a", "K_01", "The tray is flat."),
            SyntheticEarm.Row("ECSS-X-ST-12C", "5.1a", "L_01", "The tray is wide."),
            SyntheticEarm.Row("ECSS-X-ST-12C", "5.1b", "L_02", "The tray is deep."),
            SyntheticEarm.Row("ECSS-X-ST-95C", "5.1a", "M_01", "The panel is blue."),
            SyntheticEarm.Row("ECSS-X-ST-95C", "5.1b", "M_02", "The panel is green."),
            SyntheticEarm.Row("ECSS-X-ST-95C", "5.1c", "M_03", "The panel is red."),
            SyntheticEarm.Row("ECSS-X-ST-97C", "5.1a", "N_01", "The table is low."));

        private static SyntheticEarm NewerCorpus() => new SyntheticEarm()
            .DataSheet(
                "Current",
                SyntheticEarm.Row(Same, "5.1a", "A_01", "The gizmo is green."),
                SyntheticEarm.Row(Same, "5.2b", "A_02", "The wibble is round."),
                SyntheticEarm.Row(Same, "5.1c", "A_03", "The door is flat.", "NOTE Two."),
                SyntheticEarm.Row(Same, "5.1d", "A_04", "The lamp is lit.", change: "Normative Change"),
                SyntheticEarm.Row(Same, "5.1f", "A_07", "The long spring of the wibble is new."),
                SyntheticEarm.Row(Same, "5.1g", "A_06", "A hinge has two halves."),
                SyntheticEarm.Row(Same, "5.1h", "A_08", "A frobnicator hums.", change: "Created"),
                SyntheticEarm.Row(Same, "5.1i", "A_09", "Every chair stands."),
                SyntheticEarm.Row("ECSS-X-ST-20C Rev.1", "5.1a", "B_01", "The crate is as in Table 5-1.", change: "Normative Change"),
                SyntheticEarm.Row("ECSS-X-ST-20C Rev.1", "5.1b", "B_02", "The ladder is as in Table 5-2.", change: "Normative Change"),
                SyntheticEarm.Row("ECSS-X-ST-30C", "5.1a", "C_01", "The lever is long.", change: "Unchanged"),
                SyntheticEarm.Row("ECSS-X-ST-50C", "5.1a", "E_01", "The gizmo is on-board.", change: "Normative Change"),
                SyntheticEarm.Row("ECSS-X-ST-70C", "5.1a", "G_01", "The bolt is short.", "NOTE Two."),
                SyntheticEarm.Row("ECSS-X-ST-80C", "5.1b", "H_01", "The chain is short."),
                SyntheticEarm.Row("ECSS-X-ST-85C Rev.2", "5.1a", "I_01", "The plate is flat."),
                SyntheticEarm.Row("ECSS-X-ST-90C", "5.1a", "J_01", "The wheel is round."),
                SyntheticEarm.Row("ECSS-X-ST-11C", "5.1a", "K_01", "The tray is flat."),
                SyntheticEarm.Row("ECSS-X-ST-11C", "5.1b", "K_02", "The tray is heavy."),
                SyntheticEarm.Row("ECSS-X-ST-12C", "5.1a", "L_01", "The tray is wide."),
                SyntheticEarm.Row("ECSS-X-ST-95C Rev.1", "5.1a", "M_00", "The panel is blue."),
                SyntheticEarm.Row("ECSS-X-ST-95C Rev.1", "5.1b", "M_01", "The panel is green."),
                SyntheticEarm.Row("ECSS-X-ST-95C Rev.1", "5.1c", "M_02", "The panel is yellow.", change: "Normative Change"),
                SyntheticEarm.Row("ECSS-X-ST-97C Rev.1", "5.1a", "N_01", "The table is high.", change: "Normative Change"))
            .DataSheet(
                "Superseded",
                SyntheticEarm.Row("ECSS-X-ST-20C", "5.1a", "B_01", "The crate is as in Table 5-1.", project: "ECSS - Superseded v1.0"),
                SyntheticEarm.Row("ECSS-X-ST-20C", "5.1b", "B_02", "The ladder is as in Table 5-2.", project: "ECSS - Superseded v1.0"),
                SyntheticEarm.Row("ECSS-X-ST-60C", "5.1a", "F_01", "The cable is thick.", project: "ECSS - Superseded v1.0"),
                SyntheticEarm.Row("ECSS-X-ST-85C", "5.1a", "I_01", "The plate is flat.", project: "ECSS - Superseded v1.0"),
                SyntheticEarm.Row("ECSS-X-ST-85C Rev.1", "5.1a", "I_01", "The plate is flat.", project: "ECSS - Superseded v1.0"),
                SyntheticEarm.Row("ECSS-X-ST-95C", "5.1a", "M_00", "The panel is blue.", project: "ECSS - Superseded v1.0"),
                SyntheticEarm.Row("ECSS-X-ST-95C", "5.1b", "M_01", "The panel is green.", project: "ECSS - Superseded v1.0"),
                SyntheticEarm.Row("ECSS-X-ST-95C", "5.1c", "M_02", "The panel is red.", project: "ECSS - Superseded v1.0"));

        /// <summary>
        /// Adds what an import of Word files adds: a title in each edition, and in the newer one a glossary, which has no requirements.
        /// </summary>
        private void AddWhatWordFilesGive()
        {
            var layout = this.provider.GetRequiredService<ISageLayout>();

            foreach (var (edition, designation, title) in new[] { (Newer, Same, "Gizmos"), (Older, Same, "Old gizmos"), (Older, "ECSS-X-ST-40C", "Wibbles"), (Older, "ECSS-X-ST-60C", "Cables") })
            {
                var file = layout.Standards(EditionId.Parse(edition)).FullName;
                var document = JsonNode.Parse(File.ReadAllText(file))!;
                var standards = document["standards"]!.AsArray();
                standards.Single(standard => standard!["designation"]!.GetValue<string>() == designation)!["title"] = title;

                if (edition == Newer)
                {
                    var glossary = standards[0]!.DeepClone();
                    (glossary["designation"], glossary["standard"], glossary["counts"]) = ("ECSS-X-ST-00-01C", "ECSS-X-ST-00-01", new JsonObject());
                    standards.Add(glossary);
                }

                File.WriteAllText(file, document.ToJsonString());
            }
        }
    }
}
