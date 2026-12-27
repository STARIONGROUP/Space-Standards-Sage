// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Tests <see cref="SearchIndexGenerator"/> on generated requirements.
    /// </summary>
    [TestFixture]
    public class SearchIndexGeneratorTests
    {
        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");

        private DirectoryInfo home = null!;
        private SageLayout layout = null!;
        private SearchIndexGenerator generator = null!;

        [SetUp]
        public async Task SetUp()
        {
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-index-{Guid.NewGuid():N}"));
            this.layout = new SageLayout(this.home);
            this.generator = new SearchIndexGenerator(this.layout);

            var sources = this.layout.Sources(Edition);
            sources.Create();
            new SyntheticEarm()
                .DataSheet(
                    "Current",
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1a", "X_01", "The gizmo and the gizmo.", "NOTE One wibble."),
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1b", "X_02", "<<deleted>>", change: "Deleted"),
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1c", "X_03", null),
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1d", "X_04", "The wibble as in ECSS-X-ST-20.", type: "Recommendation"))
                .DataSheet(
                    "Superseded",
                    SyntheticEarm.Row("ECSS-X-ST-10C", "5.1a", "X_01", "The gizmo.", project: "ECSS - Superseded v1.0"))
                .Save(Path.Combine(sources.FullName, EcssSource.WorkbookFileName));

            await new RequirementsGenerator(this.layout, new EarmReader(), new WordEnrichment(new WordFolderReader(this.layout, new WordReader()))).GenerateAsync(Edition);
        }

        [TearDown]
        public void TearDown() => this.home.Delete(recursive: true);

        [Test]
        public async Task The_index_holds_each_requirement_with_text_and_where_each_term_is()
        {
            var result = await this.generator.GenerateAsync(Edition);

            Assert.Multiple(() =>
            {
                Assert.That(result.Written.Single().FullName, Is.EqualTo(this.layout.SearchIndex(Edition).FullName));
                Assert.That(File.ReadAllText(result.Written.Single().FullName), Is.EqualTo(
                    "{\"schemaVersion\":\"1.0.0\",\"edition\":\"ecss-2026-02-03\",\"standards\":["
                    + "{\"designation\":\"ECSS-X-ST-10C\",\"documents\":[{\"id\":\"X_01\",\"kind\":\"requirement\",\"length\":1,\"clause\":0}],\"tables\":null,\"definitions\":null},"
                    + "{\"designation\":\"ECSS-X-ST-10C-Rev.1\",\"documents\":[{\"id\":\"X_01\",\"kind\":\"requirement\",\"length\":5,\"clause\":1},"
                    + "{\"id\":\"X_04\",\"kind\":\"recommendation\",\"length\":2,\"clause\":1}],\"tables\":null,\"definitions\":null}],\"abbreviations\":{},"
                    + "\"terms\":{\"ecss-x-st-10\":[0,1,1,1,1,1],\"ecss-x-st-20\":[2,1],\"gismo\":[0,1,1,2],\"note\":[1,1],\"one\":[1,1],"
                    + "\"wibbl\":[1,1,1,1]},\"titleTerms\":{},\"titleLengths\":[0,0],\"tableTerms\":{},\"definitionTerms\":{}}\n"));
            });
        }

        [Test]
        public async Task The_index_holds_the_titles_above_each_clause()
        {
            var word = this.layout.Word(Edition, StandardDesignation.Parse("ECSS-X-ST-10C-Rev.1"));
            word.Create();
            new SyntheticWord()
                .Paragraph("Subtitle", "Gizmo care")
                .Paragraph("heading 1", "Scope")
                .Paragraph("heading 1", "References")
                .Paragraph("heading 1", "Terms")
                .Paragraph("heading 1", "Symbols")
                .Paragraph("heading 1", "Wibbles")
                .Paragraph("heading 2", "A gizmo")
                .Paragraph("require:level1", "The gizmo and the gizmo.")
                .Save(Path.Combine(word.FullName, "a.docx"));
            await new RequirementsGenerator(this.layout, new EarmReader(), new WordEnrichment(new WordFolderReader(this.layout, new WordReader()))).GenerateAsync(Edition);

            var result = await this.generator.GenerateAsync(Edition);

            Assert.That(await File.ReadAllTextAsync(result.Written.Single().FullName), Does.EndWith(
                "\"titleTerms\":{\"care\":[1,1],\"gismo\":[1,2],\"wibbl\":[1,1]},\"titleLengths\":[0,4],\"tableTerms\":{},\"definitionTerms\":{}}\n"));
        }

        [Test]
        public async Task The_index_holds_the_tables_in_parts()
        {
            var word = this.layout.Word(Edition, StandardDesignation.Parse("ECSS-X-ST-10C-Rev.1"));
            word.Create();
            new SyntheticWord()
                .Paragraph("heading 1", "Care")
                .Paragraph("caption", "Table 1-1: Gizmo")
                .Table([SyntheticWord.Header("Wibble"), .. Enumerable.Range(1, 100).Select(number => SyntheticWord.Row($"{number} lever"))])
                .Paragraph("caption", "Figure 1-1: Frobnicator")
                .Save(Path.Combine(word.FullName, "a.docx"));
            await new TablesGenerator(this.layout, new WordFolderReader(this.layout, new WordReader())).GenerateAsync(Edition);

            var file = (await this.generator.GenerateAsync(Edition)).Written.Single();
            using var index = JsonDocument.Parse(await File.ReadAllTextAsync(file.FullName));
            var tables = index.RootElement.GetProperty("standards").EnumerateArray().Select(standard => standard.GetProperty("tables")).ToList();
            var terms = index.RootElement.GetProperty("tableTerms");

            Assert.Multiple(() =>
            {
                Assert.That(tables[0].ValueKind, Is.EqualTo(JsonValueKind.Null), "no Word file of it was read");
                Assert.That(
                    tables[1].EnumerateArray().Select(part => (part.GetProperty("table").GetInt32(), part.GetProperty("length").GetInt32())),
                    Is.EqualTo(new[] { (1, 154), (1, 54), (2, 3) }));
                Assert.That(Pairs("gismo"), Is.EqualTo(new[] { 0, 3, 1, 3 }), "the caption is with each part, and counts more");
                Assert.That(Pairs("wibbl"), Is.EqualTo(new[] { 0, 1, 1, 1 }), "so are the headings");
                Assert.That(Pairs("lever"), Is.EqualTo(new[] { 0, 75, 1, 25 }));
                Assert.That(index.RootElement.GetProperty("terms").TryGetProperty("lever", out _), Is.False, "the requirements are ranked without them");
            });

            IEnumerable<int> Pairs(string term) => terms.GetProperty(term).EnumerateArray().Select(value => value.GetInt32());
        }

        [Test]
        public async Task Two_runs_give_the_same_bytes()
        {
            var file = (await this.generator.GenerateAsync(Edition)).Written.Single();
            var first = await File.ReadAllBytesAsync(file.FullName);

            await this.generator.GenerateAsync(Edition);

            Assert.That(await File.ReadAllBytesAsync(file.FullName), Is.EqualTo(first));
        }

        [Test]
        public async Task Without_requirements_the_artifact_is_skipped()
        {
            var result = await this.generator.GenerateAsync(EditionId.Parse("ecss-2025-01-01"));

            Assert.That((result.Outcome, result.Reason), Is.EqualTo((GenerationOutcome.Skipped, "the requirements of ecss-2025-01-01 are not generated")));
        }

        [Test]
        public void A_missing_or_damaged_requirements_file_is_refused_and_nothing_is_written()
        {
            var file = this.layout.Requirements(Edition, StandardDesignation.Parse("ECSS-X-ST-10C"));

            File.WriteAllText(file.FullName, "{");
            Assert.That(() => this.generator.GenerateAsync(Edition), Throws.InstanceOf<GenerationRefusedException>().With.Message.Contains(file.FullName));

            File.Delete(file.FullName);
            Assert.That(() => this.generator.GenerateAsync(Edition), Throws.InstanceOf<GenerationRefusedException>().With.Message.Contains(file.FullName));

            Assert.That(File.Exists(this.layout.SearchIndex(Edition).FullName), Is.False);
        }

        [Test]
        public void A_cancelled_run_writes_nothing()
        {
            Assert.Multiple(() =>
            {
                Assert.That(
                    () => this.generator.GenerateAsync(Edition, new CancellationToken(canceled: true)),
                    Throws.InstanceOf<OperationCanceledException>());
                Assert.That(File.Exists(this.layout.SearchIndex(Edition).FullName), Is.False);
            });
        }
    }
}
