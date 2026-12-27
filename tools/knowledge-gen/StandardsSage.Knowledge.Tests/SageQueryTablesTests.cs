// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;

    using DocumentFormat.OpenXml.Drawing.Wordprocessing;
    using DocumentFormat.OpenXml.Wordprocessing;

    using Microsoft.Extensions.DependencyInjection;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    using static StandardsSage.Knowledge.Tests.SyntheticWord;

    using Path = System.IO.Path;

    /// <summary>
    /// Tests the tables and figures in the answers of <see cref="SageQuery"/>, on a synthetic edition with a Word file of one
    /// of its three standards.
    /// </summary>
    [TestFixture]
    public class SageQueryTablesTests
    {
        private const string Address = "standardssage://ecss-2026-02-03/ECSS-X-ST-10C";

        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");

        private DirectoryInfo home = null!;
        private ServiceProvider provider = null!;
        private ISageQuery query = null!;

        [OneTimeSetUp]
        public async Task OneTimeSetUp()
        {
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-tables-{Guid.NewGuid():N}"));
            this.provider = new ServiceCollection().AddSageKnowledge(options => options.RepositoryRoot = this.home).BuildServiceProvider();
            this.query = this.provider.GetRequiredService<ISageQuery>();

            var layout = this.provider.GetRequiredService<ISageLayout>();
            layout.Sources(Edition).Create();
            new SyntheticEarm()
                .DataSheet(
                    "Current",
                    SyntheticEarm.Row("ECSS-X-ST-10C", "1a", "X_01", "The gizmo is as in Table 1-1."),
                    SyntheticEarm.Row("ECSS-X-ST-10C", "1b", "X_02", "The wibble is as in Table 1-1, Table 1-2 and Figure 1-1."),
                    SyntheticEarm.Row("ECSS-X-ST-10C", "1c", "X_03", "The frobnicator has these parts."),
                    SyntheticEarm.Row("ECSS-X-ST-10C", "1d", "X_04", "The lever is as in Table 9-9, and in Table 2 of ISO 12345."),
                    SyntheticEarm.Row("ECSS-X-ST-10C", "1e", "X_05", "The handle is long.", notes: "NOTE It has 5 MW. This note is a little longer than the words around a symbol, and £ 7 kg."),
                    SyntheticEarm.Row("ECSS-X-ST-20C", "1a", "X_11", "The gizmo is as in Table 1-1."))
                .DataSheet("Superseded", SyntheticEarm.Row("ECSS-X-ST-10B", "1a", "X_01", "The gizmo is green.", project: "ECSS - Superseded v1.0"))
                .Save(Path.Combine(layout.Sources(Edition).FullName, EcssSource.WorkbookFileName));

            var word = layout.Word(Edition, StandardDesignation.Parse("ECSS-X-ST-10C"));
            word.Create();
            new SyntheticWord()
                .Paragraph("Subtitle", "Workshop")
                .Paragraph("heading 1", "Care")
                .Paragraph("require:level1", "The gizmo is as in Table 1-1.")
                .Paragraph("caption", "Table 1-1: Colours of a gizmo")
                .Table(Header("Part", "Colour"), Row(Cell("Lever", merge: MergedCellValues.Restart), Cell("Turquoise")), Row(Cell(string.Empty, merge: MergedCellValues.Continue), Cell("Red")))
                .Paragraph("require:level1", "The wibble is as in Table 1-1, Table 1-2 and Figure 1-1.")
                .Paragraph("caption", "Table 1-2: Sizes")
                .Table([Header("Number", "Size"), .. Enumerable.Range(1, 400).Select(number => Row($"{number}", number == 390 ? "gargantuan" : new string('x', 100)))])
                .Paragraph("caption", "Figure 1-1: Photo of a wibble")
                .Paragraph("require:level1", "The frobnicator has these parts.")
                .Table(Row("Spring", "Bolt"), Row(Cell("Nut"), Cell(new Paragraph(new Run(new Drawing(new Inline(new DocumentFormat.OpenXml.Drawing.Blip())))))))
                .Paragraph("require:level1", "The lever is as in Table 9-9, and in Table 2 of ISO 12345.")
                .Paragraph("caption", "Table 1-3: Shapes").Table(Row("Lever", "Round"))
                .Paragraph("caption", "Table 1-3: Weights").Table(Row("Lever", "Heavy"))
                .Paragraph("require:level1", "The handle is long.")
                .Paragraph("NOTE", "It has 5 MΩ. This note is a little longer than the words around a symbol, and ≤ 7 kg.")
                .Save(Path.Combine(word.FullName, "a.docx"));

            Assert.That((await this.provider.GetRequiredService<ISageBuilder>().BuildAsync(Edition)).Refusal, Is.Null);
            this.provider.GetRequiredService<IEditionManifestStore>().Write(EditionManifest.Empty.WithEdition(new InstalledEdition
            {
                Edition = Edition.ToString(),
                LicenceAcceptedOn = new DateOnly(2026, 12, 1),
                Source = new EditionFile { FileName = "earm.xlsx", Sha256 = new string('0', 64), Verified = false },
            }));
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            this.provider.Dispose();
            this.home.Delete(recursive: true);
        }

        [Test]
        public void A_requirement_that_lost_a_symbol_says_what_the_word_file_has()
        {
            var answer = this.query.Requirement("ECSS-X-ST-10", "1e").Value!;
            var items = this.query.Checklist(new ReviewScope { Standard = "ECSS-X-ST-10" }).Value!.Items;

            Assert.Multiple(() =>
            {
                Assert.That(answer.Notes, Has.One.StartsWith("NOTE It has 5 MW."), "the text stays as the source has it");
                Assert.That(answer.Flags, Is.EqualTo(new[] { RequirementFlag.DifferingSymbols }));
                Assert.That(answer.Warnings.Single(), Does.Match("5 MW[^']*' is '[^']* 5 MΩ[^']*' there; '[^']*£ 7 kg.' is '[^']*≤ 7 kg.' there").And.Contain("in the standard itself"));
                Assert.That(items[^1].Flags, Is.EqualTo(new[] { RequirementFlag.DifferingSymbols }));
                Assert.That(items[^1].SymbolDifferences.Select(each => each.Word), Is.EqualTo(new[] { "long. It has 5 MΩ. This note is", "a symbol, and ≤ 7 kg." }));
                Assert.That(items.SkipLast(1).SelectMany(item => item.SymbolDifferences), Is.Empty);
            });
        }

        [Test]
        public void A_requirement_comes_with_the_table_it_refers_to()
        {
            var answer = this.query.Requirement("ECSS-X-ST-10", "1a").Value!;
            var table = answer.Tables.Single();

            Assert.Multiple(() =>
            {
                Assert.That(answer.Warnings, Is.Empty);
                Assert.That((table.Citation, table.Address), Is.EqualTo(("ECSS-X-ST-10C, Table 1-1", $"{Address}/table/1-1")));
                Assert.That((table.Kind, table.Number, table.Caption, table.Clause), Is.EqualTo((TableKind.Table, "1-1", "Colours of a gizmo", "1")));
                Assert.That(table.Headings, Is.EqualTo(new[] { new[] { "Part", "Colour" } }));
                Assert.That(table.Rows, Is.EqualTo(new[] { new[] { "Lever", "Turquoise" }, ["Lever", "Red"] }));
                Assert.That((table.TotalRows, table.NextRow), Is.EqualTo((2, (int?)null)));
                Assert.That(table.Warnings, Is.Empty);
                Assert.That(table.Copyright, Is.EqualTo(answer.Copyright));
            });
        }

        [Test]
        public void A_large_table_comes_in_parts_that_together_are_the_whole()
        {
            var first = this.query.Requirement("ECSS-X-ST-10", "1b").Value!.Tables.Single(table => table.Number == "1-2");
            var rows = first.Rows.ToList();
            var next = first.NextRow;
            var parts = 1;

            while (next is { } row)
            {
                var part = this.query.Resolve(first.Address, row).Value!.Table!;
                rows.AddRange(part.Rows);
                next = part.NextRow;
                parts++;

                Assert.That(part.Headings, Is.EqualTo(first.Headings), "each part can be read on its own");
            }

            Assert.Multiple(() =>
            {
                Assert.That(first.Rows.Sum(row => row.Sum(cell => cell.Length)), Is.InRange(9_000, SageQuery.LargestTable));
                Assert.That(parts, Is.EqualTo(3));
                Assert.That(rows.Select(row => row[0]), Is.EqualTo(Enumerable.Range(1, 400).Select(number => $"{number}")));
                Assert.That(this.query.Resolve(first.Address, 401).Miss!.Message, Does.Contain("400 rows"));
                Assert.That(() => this.query.Resolve(first.Address, 0), Throws.InstanceOf<ArgumentOutOfRangeException>());
            });
        }

        [Test]
        public void What_is_missing_from_a_table_or_figure_is_said()
        {
            var figure = this.query.Requirement("ECSS-X-ST-10", "1b").Value!.Tables.Single(table => table.Kind == TableKind.Figure);
            var picture = this.query.Requirement("ECSS-X-ST-10", "1c").Value!.Tables.Single();

            Assert.Multiple(() =>
            {
                Assert.That((figure.Address, figure.Caption, figure.TotalRows), Is.EqualTo(($"{Address}/figure/1-1", "Photo of a wibble", 0)));
                Assert.That(figure.Warnings.Single(), Does.Contain("Only the caption"));
                Assert.That((picture.Number, picture.Address), Is.EqualTo(((string?)null, $"{Address}/table/~4")), "it stands right after the requirement");
                Assert.That(picture.Citation, Is.EqualTo("ECSS-X-ST-10C, table without a number in 1"));
                Assert.That(picture.Rows[1], Is.EqualTo(new[] { "Nut", "[picture]" }));
                Assert.That(picture.Warnings.Single(), Does.Contain("could not be read"));
            });
        }

        [Test]
        public void A_table_that_is_not_here_is_named()
        {
            var elsewhere = this.query.Requirement("ECSS-X-ST-10", "1d").Value!;
            var unread = this.query.Requirement("ECSS-X-ST-20", "1a").Value!;

            Assert.Multiple(() =>
            {
                Assert.That(elsewhere.Tables, Is.Empty);
                Assert.That(elsewhere.Warnings.Single(), Does.Contain("Table 9-9, Table 2 of ISO 12345").And.Contain("not found in the Word file"));
                Assert.That(unread.Tables, Is.Empty);
                Assert.That(unread.Warnings.Single(), Does.Contain("Table 1-1").And.Contain("no Word file"));
                Assert.That(this.query.Requirement("ECSS-X-ST-10", "1a").Value!.Warnings, Is.Empty, "its table is here");
            });
        }

        [Test]
        public void A_page_of_a_checklist_has_each_table_once()
        {
            var page = this.query.Checklist(new ReviewScope { Standard = "ECSS-X-ST-10" }).Value!;
            var unread = this.query.Checklist(new ReviewScope { Standard = "ECSS-X-ST-20" }).Value!;
            var last = this.query.Checklist(new ReviewScope { Standard = "ECSS-X-ST-10" }, limit: 1).Value!;

            Assert.Multiple(() =>
            {
                Assert.That(page.Tables.Select(table => table.Address), Is.EqualTo(new[]
                {
                    $"{Address}/table/1-1", $"{Address}/table/1-2", $"{Address}/figure/1-1", $"{Address}/table/~4",
                }));
                Assert.That(page.Items[1].Tables, Is.EqualTo(page.Tables.Take(3).Select(table => table.Address)));
                Assert.That(page.Items[3].MissingTables, Is.EqualTo(new[] { "Table 9-9", "Table 2 of ISO 12345" }));
                Assert.That(page.Warnings.Single(), Does.Contain("Table 9-9"));
                Assert.That(last.Tables, Has.Count.EqualTo(1), "only those of the page");
                Assert.That((unread.Items[0].Tables.Count, unread.Items[0].MissingTables.Single()), Is.EqualTo((0, "Table 1-1")));
                Assert.That(unread.Warnings.Single(), Does.Contain("no Word file"));
            });
        }

        [Test]
        public void Two_tables_with_one_number_each_have_an_address()
        {
            var first = this.query.Resolve($"{Address}/table/1-3");
            var second = this.query.Resolve($"{Address}/table/~6").Value!.Table!;

            Assert.Multiple(() =>
            {
                Assert.That((first.Value!.Kind, first.Value.Table!.Caption, first.Grounding!.Tier), Is.EqualTo((SageAddressKind.Table, "Shapes", GroundingTier.Normative)));
                Assert.That(first.Value.Table!.Warnings.Single(), Does.Contain($"{Address}/table/~6"));
                Assert.That((second.Caption, second.Address), Is.EqualTo(("Weights", $"{Address}/table/~6")));
                Assert.That(second.Warnings.Single(), Does.Contain($"{Address}/table/1-3"));
            });
        }

        [Test]
        public void A_table_that_is_not_there_is_a_miss_and_one_that_was_not_read_is_unavailable()
        {
            var near = this.query.Resolve($"{Address}/table/1-9").Miss!;
            var far = this.query.Resolve($"{Address}/figure/7-1").Miss!;
            var unread = this.query.Resolve("standardssage://ecss-2026-02-03/ECSS-X-ST-20C/table/1-1");

            Assert.Multiple(() =>
            {
                Assert.That((near.Reason, near.Message), Is.EqualTo((MissReason.Table, "ECSS-X-ST-10C has no Table 1-9.")));
                Assert.That(near.Suggestions, Is.EqualTo(new[] { "1-1", "1-2", "1-3" }));
                Assert.That(far.Suggestions, Is.EqualTo(new[] { "1-1" }));
                Assert.That((unread.Value, unread.Miss), Is.EqualTo(((ResolvedAddress?)null, (Miss?)null)));
                Assert.That(unread.Unavailable, Does.Contain("no Word file"));
            });
        }

        [TestCase("turquoise", "1-1", "Lever | Turquoise")]
        [TestCase("colours of a gizmo", "1-1", null)]
        [TestCase("gargantuan size", "1-2", "390 | gargantuan")]
        public void A_search_finds_a_table_by_a_cell_or_its_caption(string question, string number, string? excerpt)
        {
            var answer = this.query.Search(question).Value!;
            var hit = answer.Tables[0];

            Assert.Multiple(() =>
            {
                Assert.That((hit.Standard, hit.StandardTitle, hit.Number, hit.Address), Is.EqualTo(("ECSS-X-ST-10C", "Workshop", number, $"{Address}/table/{number}")));
                Assert.That(hit.Excerpt, excerpt is null ? Is.Not.Empty : Is.EqualTo(excerpt));
                Assert.That(hit.Matched, Is.Not.Empty);
                Assert.That((answer.Unmatched.Count, answer.WithoutTables), Is.EqualTo((0, 1)));
                Assert.That(answer.Coverage, Is.Null, "a word that only a table has is found");
            });
        }

        [Test]
        public void A_search_finds_a_figure_by_its_caption()
        {
            var answer = this.query.Search("photo").Value!;
            var hit = answer.Tables.Single();

            Assert.Multiple(() =>
            {
                Assert.That((hit.Kind, hit.Address, hit.Caption), Is.EqualTo((TableKind.Figure, $"{Address}/figure/1-1", "Photo of a wibble")));
                Assert.That((hit.Excerpt, hit.Matched.Single()), Is.EqualTo((string.Empty, "photo")), "it has no rows to take an excerpt from");
                Assert.That(hit.ReferredBy, Is.EqualTo(new[] { "1b" }));
                Assert.That((answer.Hits.Count, answer.Coverage), Is.EqualTo((0, (SearchCoverage?)null)));
            });
        }

        [Test]
        public void A_table_in_a_search_names_the_requirements_that_refer_to_it()
        {
            Assert.Multiple(() =>
            {
                Assert.That(this.query.Search("turquoise").Value!.Tables.Single().ReferredBy, Is.EqualTo(new[] { "1a", "1b" }));
                Assert.That(this.query.Search("bolt").Value!.Tables.Single().ReferredBy, Is.EqualTo(new[] { "1c" }));
            });
        }

        [Test]
        public void The_filters_hold_for_tables_too()
        {
            Assert.Multiple(() =>
            {
                Assert.That(Numbers(new SearchFilter { Standard = "ECSS-X-ST-10" }), Is.EqualTo(new[] { "1-1" }));
                Assert.That(Numbers(new SearchFilter { Branch = "X" }), Is.EqualTo(new[] { "1-1" }));
                Assert.That(Numbers(new SearchFilter { Discipline = "X-10" }), Is.EqualTo(new[] { "1-1" }));
                Assert.That(Numbers(new SearchFilter { Discipline = "X-20" }), Is.Empty);
                Assert.That(Numbers(new SearchFilter { Status = SearchStatus.Superseded }), Is.Empty);
                Assert.That(Numbers(new SearchFilter { Kind = RequirementKind.Requirement }), Is.Empty, "a table is no kind of requirement");
                Assert.That(this.query.Search("turquoise", new SearchFilter { Kind = RequirementKind.Requirement }).Value!.WithoutTables, Is.Zero);
                Assert.That(
                    this.query.Search("gizmo", new SearchFilter { Standard = "ECSS-X-ST-20" }).Value!.Warnings.Single(),
                    Does.Contain("No tables, figures or definitions were searched"));
            });

            IEnumerable<string?> Numbers(SearchFilter filter) => this.query.Search("turquoise", filter).Value!.Tables.Select(table => table.Number);
        }

        [Test]
        public void Without_the_glossary_a_term_that_is_not_found_says_so()
        {
            var miss = this.query.Definition("gizmo").Miss!;

            Assert.That(miss.Message, Does.Contain("The glossary ECSS-S-ST-00-01 is not imported.").And.Contain("import-word"));
        }

        [Test]
        public void The_status_says_that_there_are_tables()
        {
            Assert.That(
                this.query.Status().Editions.Single().Artifacts.Select(artifact => (artifact.Artifact, artifact.IsGenerated)),
                Is.EqualTo(new[] { ("requirements", true), ("tables", true), ("definitions", true), ("search-index", true) }));
        }
    }
}
