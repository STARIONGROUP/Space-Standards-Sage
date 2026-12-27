// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    using static StandardsSage.Knowledge.Tests.SyntheticWord;

    /// <summary>
    /// Tests what <see cref="SageQuery"/> does with more tables than an answer has room for, and with tables that are not as
    /// they should be, each on a synthetic edition of its own.
    /// </summary>
    [TestFixture]
    public class SageQueryTableLimitsTests
    {
        private const string Address = "standardssage://ecss-2026-02-03/ECSS-X-ST-10C";

        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");
        private static readonly StandardDesignation Standard = StandardDesignation.Parse("ECSS-X-ST-10C");

        private DirectoryInfo home = null!;
        private ServiceProvider provider = null!;
        private ISageLayout layout = null!;
        private ISageQuery query = null!;

        [SetUp]
        public void SetUp()
        {
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-limits-{Guid.NewGuid():N}"));
            this.provider = new ServiceCollection().AddSageKnowledge(options => options.RepositoryRoot = this.home).BuildServiceProvider();
            this.layout = this.provider.GetRequiredService<ISageLayout>();
            this.query = this.provider.GetRequiredService<ISageQuery>();
        }

        [TearDown]
        public void TearDown()
        {
            this.provider.Dispose();
            this.home.Delete(recursive: true);
        }

        [Test]
        public async Task The_tables_of_one_answer_have_a_limit_and_the_last_ones_say_where_to_go_on()
        {
            var word = new SyntheticWord().Paragraph("heading 1", "Care");

            foreach (var number in Enumerable.Range(1, 5))
            {
                word.Paragraph("caption", $"Table 1-{number}: Sizes {number}")
                    .Table([Header("Number", "Size"), .. Enumerable.Range(1, 200).Select(row => Row($"{row}", new string('x', 100)))]);
            }

            await this.Build("The gizmo is as in Tables 1-1 to 1-5.", word);

            var tables = this.query.Requirement("ECSS-X-ST-10", "1a").Value!.Tables;
            var last = tables[^1];
            var rest = this.query.Resolve(last.Address, last.NextRow!.Value).Value!.Table!;

            Assert.Multiple(() =>
            {
                Assert.That(tables.Select(table => table.Number), Is.EqualTo(new[] { "1-1", "1-2", "1-3", "1-4", "1-5" }));
                Assert.That(
                    tables.Sum(table => table.Headings.Concat(table.Rows).Sum(row => row.Sum(cell => cell.Length))),
                    Is.InRange(SageQuery.LargestAnswer - 1_000, SageQuery.LargestAnswer + 200),
                    "it is full, and only the row that did not fit is over it");
                Assert.That((last.Headings.Count, last.Rows.Count, last.TotalRows, last.NextRow), Is.EqualTo((0, 0, 200, (int?)1)));
                Assert.That((last.Caption, last.Warnings.Count), Is.EqualTo(("Sizes 5", 0)));
                Assert.That((rest.Headings.Count, rest.Rows[0][0]), Is.EqualTo((1, "1")), "it can be read from there");
            });
        }

        [Test]
        public async Task A_table_can_be_only_a_caption_or_only_headings()
        {
            await this.Build(
                "The gizmo is as in Tables 1-1 and 1-2.",
                new SyntheticWord()
                    .Paragraph("heading 1", "Care")
                    .Paragraph("caption", "Table 1-1: Colours")
                    .Paragraph("caption", "Table 1-2: Shapes")
                    .Table(Header("Lever", "Round"), Header("Handle", "Square")));

            var tables = this.query.Requirement("ECSS-X-ST-10", "1a").Value!.Tables;

            Assert.Multiple(() =>
            {
                Assert.That((tables[0].Number, tables[0].TotalRows, tables[0].NextRow), Is.EqualTo(("1-1", 0, (int?)null)));
                Assert.That(tables[0].Warnings.Single(), Does.StartWith("Only the caption of this table is known"));
                Assert.That((tables[1].Number, tables[1].Headings.Count, tables[1].Warnings.Count), Is.EqualTo(("1-2", 0, 0)));
                Assert.That(tables[1].Rows, Is.EqualTo(new[] { new[] { "Lever", "Round" }, ["Handle", "Square"] }), "nothing is hidden among the headings");
            });
        }

        [Test]
        public async Task A_search_index_that_is_older_than_its_tables_is_refused()
        {
            await this.Build(
                "The gizmo is blue.",
                new SyntheticWord().Paragraph("heading 1", "Care").Paragraph("caption", "Table 1-1: Colours").Table(Row("Lever", "Turquoise")));

            var file = this.layout.Tables(Edition, Standard).FullName;
            var document = JsonNode.Parse(await File.ReadAllTextAsync(file))!;
            document["tables"]!.AsArray().Clear();
            await File.WriteAllTextAsync(file, document.ToJsonString());

            Assert.That(
                () => this.query.Search("turquoise"),
                Throws.InstanceOf<KnowledgeUnreadableException>().With.Message.Contains("does not belong to its tables"));
        }

        [TestCase("table/1.1", "table/1-1")]
        [TestCase("table/1\u20111", "table/1-1")]
        [TestCase("figure/1-1", "figure/1-1")]
        [TestCase("table/~2", "table/~2")]
        public async Task An_address_finds_its_table_or_figure(string asked, string expected)
        {
            await this.Build(
                "The gizmo is blue.",
                new SyntheticWord()
                    .Paragraph("heading 1", "Care")
                    .Paragraph("caption", "Table 1-1: Colours").Table(Row("Lever", "Blue"))
                    .Paragraph("Normal", "A text.")
                    .Table(Row("Handle", "Red"))
                    .Paragraph("Normal", "A text.")
                    .Paragraph("caption", "Figure 1-1: Photo"));

            Assert.That(this.query.Resolve($"{Address}/{asked}").Value?.Table?.Address, Is.EqualTo($"{Address}/{expected}"));
        }

        /// <summary>Generates an edition of one standard with one requirement.</summary>
        /// <param name="requirement">The text of the requirement, 1a.</param>
        /// <param name="word">The Word file of the standard.</param>
        private async Task Build(string requirement, SyntheticWord word)
        {
            this.layout.Sources(Edition).Create();
            new SyntheticEarm()
                .DataSheet("Current", SyntheticEarm.Row("ECSS-X-ST-10C", "1a", "X_01", requirement))
                .DataSheet("Superseded")
                .Save(Path.Combine(this.layout.Sources(Edition).FullName, EcssSource.WorkbookFileName));

            var folder = this.layout.Word(Edition, Standard);
            folder.Create();
            word.Save(Path.Combine(folder.FullName, "a.docx"));

            Assert.That((await this.provider.GetRequiredService<ISageBuilder>().BuildAsync(Edition)).Refusal, Is.Null);
            this.provider.GetRequiredService<IEditionManifestStore>().Write(EditionManifest.Empty.WithEdition(new InstalledEdition
            {
                Edition = Edition.ToString(),
                LicenceAcceptedOn = new DateOnly(2026, 12, 1),
                Source = new EditionFile { FileName = "earm.xlsx", Sha256 = new string('0', 64), Verified = false },
            }));
        }
    }
}
