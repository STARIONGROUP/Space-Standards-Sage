// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading.Tasks;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Tests <see cref="RequirementsGenerator"/> from a synthetic workbook to the files.
    /// </summary>
    [TestFixture]
    public class RequirementsGeneratorTests
    {
        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");

        private DirectoryInfo home = null!;
        private SageLayout layout = null!;
        private RequirementsGenerator generator = null!;

        [SetUp]
        public void SetUp()
        {
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-generate-{Guid.NewGuid():N}"));
            this.layout = new SageLayout(this.home);
            this.generator = new RequirementsGenerator(this.layout, new EarmReader(), new WordEnrichment(new WordFolderReader(this.layout, new WordReader())));
        }

        [TearDown]
        public void TearDown() => this.home.Delete(recursive: true);

        [Test]
        public async Task An_edition_is_generated_with_every_irregularity_accounted_for()
        {
            this.Install(Irregular());

            var result = await this.generator.GenerateAsync(Edition);

            using var report = Parse(this.layout.GenerationReport(Edition));
            using var requirements = Parse(this.layout.Requirements(Edition, StandardDesignation.Parse("ECSS-X-ST-10C Rev.1")));

            Assert.Multiple(() =>
            {
                Assert.That(result.Outcome, Is.EqualTo(GenerationOutcome.Generated));
                Assert.That(
                    result.Written.Select(file => Path.GetRelativePath(this.layout.Knowledge(Edition).FullName, file.FullName).Replace('\\', '/')),
                    Is.EqualTo(new[]
                    {
                        "standards/ECSS-X-ST-10C/requirements.json",
                        "standards/ECSS-X-ST-10C-Rev.1/requirements.json",
                        "standards/ECSS-X-ST-20C-Rev.1-Corr.1/requirements.json",
                        "generation-report.json",
                        "word-report.json",
                        "standards.json",
                    }));
                Assert.That(result.Written.Select(file => File.Exists(file.FullName)), Is.All.True);
                Assert.That(
                    report.RootElement.GetProperty("totals").GetRawText().Where(character => !char.IsWhiteSpace(character)),
                    Is.EqualTo("{\"rowsRead\":14,\"recordsWritten\":12,\"rowsMerged\":2,\"deleted\":2,\"flags\":{\"differing-duplicate\":1,"
                        + "\"marked-deleted\":1,\"no-number\":1,\"no-text\":1,\"shared-number\":2}}"));
                Assert.That(
                    requirements.RootElement.GetProperty("requirements").EnumerateArray().Select(record => record.GetProperty("number").GetString()),
                    Is.EqualTo(new[] { "5.1a", "5.1b", "5.1c", "5.1c", "5.1d", "5.1e", null, "5.1f", "A.2.1<5.2>a", "5.1g" }));
            });
        }

        [Test]
        public async Task The_text_in_a_file_can_be_read_by_a_person()
        {
            this.Install(new SyntheticEarm().DataSheet(
                "Data", SyntheticEarm.Row("ECSS-X-ST-10C", "A.2.1<5.2>a", "ECSS-X-ST-10_1", "The \u201Cgizmo\u201D is < 5 \u00B5m & on\u00ADboard.")));

            await this.generator.GenerateAsync(Edition);

            var json = await File.ReadAllTextAsync(this.layout.Requirements(Edition, StandardDesignation.Parse("ECSS-X-ST-10C")).FullName);

            Assert.Multiple(() =>
            {
                Assert.That(json, Does.Contain("\"text\": \"The \u201Cgizmo\u201D is < 5 \u00B5m & on-board.\""));
                Assert.That(json, Does.Contain("\"number\": \"A.2.1<5.2>a\""));
                Assert.That(json, Does.Not.Contain("\r").And.EndsWith("}\n"));
            });
        }

        [Test]
        public async Task Two_runs_give_the_same_bytes()
        {
            this.Install(Irregular());

            var first = Bytes(await this.generator.GenerateAsync(Edition));
            var second = Bytes(await this.generator.GenerateAsync(Edition));

            Assert.That(second, Is.EqualTo(first));
        }

        [Test]
        public async Task The_files_match_the_committed_schemas()
        {
            this.Install(Irregular());

            var result = await this.generator.GenerateAsync(Edition);

            Assert.Multiple(() =>
            {
                SchemaCheck.Matches("standards.schema.json", this.layout.Standards(Edition));
                SchemaCheck.Matches("word-report.schema.json", this.layout.WordReport(Edition));

                foreach (var file in result.Written.Where(file => file.Name == SageLayout.RequirementsFileName))
                {
                    SchemaCheck.Matches("requirements.schema.json", file);
                }
            });
        }

        [Test]
        public void The_schemas_know_every_value_the_records_can_have()
        {
            Assert.Multiple(() =>
            {
                Assert.That(SchemaCheck.Enumeration("requirements.schema.json", "requirement", "kind"), Is.EquivalentTo(Names<RequirementKind>()));
                Assert.That(SchemaCheck.Enumeration("requirements.schema.json", "requirement", "status"), Is.EquivalentTo(Names<StandardStatus>()));
                Assert.That(
                    SchemaCheck.Enumeration("requirements.schema.json", "requirement", "change"),
                    Is.EquivalentTo(Names<RequirementChange>().Append(null)));
                Assert.That(SchemaCheck.Enumeration("requirements.schema.json", "requirement", "flags"), Is.EquivalentTo(Names<RequirementFlag>()));
                Assert.That(SchemaCheck.Enumeration("standards.schema.json", "standard", "status"), Is.EquivalentTo(Names<StandardStatus>()));
                Assert.That(SchemaCheck.Keys("standards.schema.json", "standard", "counts"), Is.EquivalentTo(Names<RequirementKind>()));
            });
        }

        [Test]
        public async Task A_standard_that_is_gone_from_the_source_is_removed_and_other_files_stay()
        {
            this.Install(Irregular());
            await this.generator.GenerateAsync(Edition);

            var gone = this.layout.Requirements(Edition, StandardDesignation.Parse("ECSS-X-ST-20C Rev.1 Corr.1"));
            var other = Path.Combine(gone.DirectoryName!, "tables.json");
            await File.WriteAllTextAsync(other, "{}");

            this.Install(SyntheticEarm.Small());
            await this.generator.GenerateAsync(Edition);

            Assert.Multiple(() =>
            {
                Assert.That(File.Exists(gone.FullName), Is.False);
                Assert.That(File.Exists(other), Is.True);
                Assert.That(File.Exists(this.layout.Requirements(Edition, StandardDesignation.Parse("ECSS-X-ST-10C")).FullName), Is.True);
            });
        }

        [TestCase("ecss-2026-02-03")]
        [TestCase("other-2026-02-03")]
        public async Task Without_a_workbook_the_artifact_is_skipped(string edition)
        {
            var result = await this.generator.GenerateAsync(EditionId.Parse(edition));

            Assert.Multiple(() =>
            {
                Assert.That(result.Outcome, Is.EqualTo(GenerationOutcome.Skipped));
                Assert.That(result.Reason, Does.Contain(edition));
                Assert.That(this.home.GetFileSystemInfos(), Is.Empty);
            });
        }

        [Test]
        public void A_workbook_that_cannot_be_read_or_understood_is_refused_and_nothing_is_written()
        {
            this.Install(new SyntheticEarm().Sheet("Data"));
            this.Refuses("header");

            this.Install(new SyntheticEarm().DataSheet("Data", SyntheticEarm.Row("Nothing", "5.1a", "X_1", "The gizmo is blue.")));
            this.Refuses("row 3 of sheet 'Data'");

            Assert.That(this.layout.Knowledge(Edition).Exists, Is.False);
        }

        /// <summary>A workbook with each irregularity of the EARM.</summary>
        /// <returns>The workbook.</returns>
        private static SyntheticEarm Irregular()
        {
            IReadOnlyList<string?> duplicate = SyntheticEarm.Row(
                "ECSS-X-ST-10C Rev.1", "5.1a", "ECSS-X-ST-10_01", "The gizmo is on\u00ADboard.\u00A0", "NOTE 1\tOne.\nNOTE 2\tTwo.");

            return new SyntheticEarm()
                .DataSheet(
                    "Current",
                    duplicate,
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1b", "ECSS-X-ST-10_02", "The wibble is as in clause 5.1 and ECSS-X-ST-20."),
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1c", "ECSS-X-ST-10_03", "<<deleted>>", change: "Unchanged"),
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1c", "ECSS-X-ST-10_04", "The gizmo may be red.", type: "Permission"),
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1d", "ECSS-X-ST-10_05", "<<deleted, moved to 5.1b>>", change: "Deleted"),
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1e", "ECSS-X-ST-10_06", "The gizmo has a lid.", change: "Deleted"),
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", null, "ECSS-X-ST-10_07", "The gizmo has a handle."),
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1f", "ECSS-X-ST-10_08", null, "NOTE\tOne."),
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "A.2.1<5.2>a", "ECSS-X-ST-10_09", "The plan lists each gizmo.", type: "Recommendation"),
                    duplicate,
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1b", "ECSS-X-ST-10_02", "The wibble is as in clause 5.1."),
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1g", "ECSS-X-ST-60-13_10", "The gizmo is green.", change: "Informative Change"))
                .DataSheet(
                    "Superseded",
                    SyntheticEarm.Row("ECSS-X-ST-10C", "5.1a", "ECSS-X-ST-10_01", "The gizmo is red.", project: "ECSS - Superseded v1.0"),
                    SyntheticEarm.Row("ECSS-X-ST-20C Rev.1 Corr.1", "5a", "ECSS-X-ST-20_01", "The gizmo is flat.", project: "ECSS - Superseded v1.0"));
        }

        private static JsonDocument Parse(FileInfo file) => JsonDocument.Parse(File.ReadAllText(file.FullName));

        private static IReadOnlyList<string> Names<T>()
            where T : struct, Enum =>
            [.. Enum.GetValues<T>().Select(value => JsonSerializer.Serialize(value, new JsonSerializerOptions
            {
                Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
            }).Trim('"'))];

        private static IReadOnlyList<(string Name, string Content)> Bytes(GenerationResult result) =>
            [.. result.Written.Select(file => (file.FullName, Convert.ToBase64String(File.ReadAllBytes(file.FullName))))];

        private void Install(SyntheticEarm workbook)
        {
            var folder = this.layout.Sources(Edition);
            folder.Create();
            workbook.Save(Path.Combine(folder.FullName, EcssSource.WorkbookFileName));
        }

        private void Refuses(string reason) =>
            Assert.That(
                () => this.generator.GenerateAsync(Edition),
                Throws.InstanceOf<GenerationRefusedException>().With.Message.Contains(reason));
    }
}
