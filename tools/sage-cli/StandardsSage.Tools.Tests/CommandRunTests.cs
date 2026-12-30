// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Tests
{
    using System;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;
    using System.Text.Json;
    using System.Threading.Tasks;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Tests;
    using StandardsSage.Tools;

    /// <summary>
    /// Runs the commands on a made-up workbook, from the command line to what they print.
    /// </summary>
    [TestFixture]
    public class CommandRunTests
    {
        // Dates nothing was published on: under a known edition, a file with another hash is refused.
        private const string Edition = "ecss-2031-01-02";
        private const string Older = "ecss-2030-01-02";

        private const string Export = "EARM_ECSS_export(DOORS-v1.1_2Jan2031).xlsx";

        private DirectoryInfo workspace = null!;
        private FakeSite site = null!;
        private DirectoryInfo home = null!;
        private string workbook = null!;

        [SetUp]
        public void SetUp()
        {
            this.workspace = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-cli-{Guid.NewGuid():N}"));
            this.home = this.workspace.CreateSubdirectory("home");
            this.site = new FakeSite();
            this.workbook = new SyntheticEarm()
                .DataSheet(
                    "Current DOORS1.0",
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1a", "X_01", "The \u201Cgizmo\u201D is blue."),
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1b", "X_02", "The wibble is \u2265 5 \u03BCm."))
                .DataSheet("Superseded DOORS1.0")
                .Save(Path.Combine(this.workspace.FullName, "export.xlsx"))
                .FullName;
        }

        [TearDown]
        public void TearDown()
        {
            this.site.Dispose();
            this.workspace.Delete(recursive: true);
        }

        [Test]
        public async Task An_edition_is_installed_without_a_file()
        {
            this.site.List(Export).Publish(Export, new FileInfo(this.workbook));

            var install = await this.Run("install", "--edition", Edition, "--accept-licence");
            var status = await this.Json("list");
            var edition = status.Document.GetProperty("editions")[0];

            Assert.Multiple(() =>
            {
                Assert.That(install.ExitCode, Is.Zero, install.Output);
                Assert.That(install.Output, Does.Contain($"Installed {Edition}, which is now the default").And.Contain("could not be verified"));
                Assert.That(install.Output, Does.Not.Contain("HTTP"), "the requests are no news for a user");
                Assert.That(edition.GetProperty("source").GetProperty("fileName").GetString(), Is.EqualTo(Export));
            });
        }

        [Test]
        public async Task A_download_can_be_done_on_its_own()
        {
            this.site.List(Export).Publish(Export, new FileInfo(this.workbook));

            var refused = await this.Run("fetch", "--edition", Edition);
            var asked = this.site.Requests.Count;
            var fetch = await this.Run("fetch", "--edition", Edition, "--accept-licence");
            var generate = await this.Run("generate", "--edition", Edition);

            Assert.Multiple(() =>
            {
                Assert.That((refused.ExitCode, asked), Is.EqualTo((1, 0)));
                Assert.That(refused.Output, Does.Contain("licence").And.Contain("--accept-licence"));
                Assert.That((fetch.ExitCode, generate.ExitCode), Is.EqualTo((0, 0)), fetch.Output);
                Assert.That(fetch.Output, Does.Contain($"Downloaded {Edition}.").And.Contain("could not be verified").And.Contain($"generate --edition {Edition}"));
            });
        }

        [Test]
        public async Task What_is_offered_is_listed_and_compared_with_what_is_installed()
        {
            this.site.List(Export);

            var none = await this.Run("check");
            await this.Install(Older);
            var newer = await this.Run("check");
            await this.Install(Edition);
            var latest = await this.Run("check");
            var list = await this.Run("discover");
            var row = list.Output.Split('\n').Single(line => line.Contains(Edition, StringComparison.Ordinal));
            var (json, same) = (await this.Json("discover"), await this.Json("check"));
            var body = json.Document.GetProperty("bodies")[0];

            Assert.Multiple(() =>
            {
                Assert.That(new[] { none, newer, latest, list }.Select(run => run.ExitCode), Has.All.Zero);
                Assert.That(none.Output, Does.Contain($"No edition of ECSS is installed. The newest one offered is {Edition}."));
                Assert.That(newer.Output, Does.Contain($"ECSS offers {Edition}, which is newer than {Older}.").And.Contain($"install --edition {Edition} --accept-licence"));
                Assert.That(latest.Output, Does.Contain($"No newer edition of ECSS was found than {Edition}, which is installed.").And.Not.Contain("--accept-licence"));
                Assert.That(row, Does.Contain("yes").And.Contain("cannot be verified").And.Contain(Export));
                Assert.That(list.Output, Does.Contain("ecss-2026-02-03").And.Contain("known"));
                Assert.That(body.GetProperty("offered")[0].GetProperty("edition").GetString(), Is.EqualTo(Edition));
                Assert.That(same.Document.GetRawText(), Is.EqualTo(json.Document.GetRawText()));
            });
        }

        [TestCase("check")]
        [TestCase("discover")]
        public async Task Without_the_website_the_known_editions_are_given_with_a_warning(string command)
        {
            var run = await this.Run(command);

            Assert.That((run.ExitCode, run.Output), Is.EqualTo((0, run.Output)));
            Assert.That(run.Output, Does.Contain("ecss-2026-02-03").And.Contain("https://ecss.nl/earm/ could not be read: the site answered 404"));
        }

        [Test]
        public async Task An_install_followed_by_a_query_gives_a_requirement_with_its_citation()
        {
            var install = await this.Run("install", "--file", this.workbook, "--edition", Edition, "--accept-licence");
            var query = await this.Json("query", "requirement", "--standard", "ECSS-X-ST-10", "--number", "5.1a");
            var value = query.Document.GetProperty("value");

            Assert.Multiple(() =>
            {
                Assert.That(install.ExitCode, Is.Zero, install.Output);
                Assert.That(install.Output, Does.Contain($"Installed {Edition}, which is now the default").And.Contain("could not be verified"));
                Assert.That(query.ExitCode, Is.Zero);
                Assert.That(value.GetProperty("citation").GetString(), Is.EqualTo("ECSS-X-ST-10C Rev.1, requirement 5.1a"));
                Assert.That(value.GetProperty("text").GetString(), Is.EqualTo("The \u201Cgizmo\u201D is blue."));
                Assert.That(query.Document.GetProperty("grounding").GetProperty("tier").GetString(), Is.EqualTo("NORMATIVE"));
            });
        }

        [Test]
        public async Task Json_is_one_line_of_ascii_so_no_shell_can_change_it()
        {
            await this.Install(Edition);

            var output = (await this.Run("query", "requirement", "--standard", "ECSS-X-ST-10", "--number", "5.1b", "--json")).Output;

            Assert.Multiple(() =>
            {
                Assert.That(output.TrimEnd().Split('\n'), Has.Length.EqualTo(1));
                Assert.That(output.All(char.IsAscii), Is.True);
            });
        }

        [Test]
        public async Task Without_json_the_text_can_be_read_as_it_is()
        {
            await this.Install(Edition);

            var output = (await this.Run("query", "requirement", "--standard", "ECSS-X-ST-10", "--number", "5.1b")).Output;

            Assert.That(output, Does.Contain("The wibble is \u2265 5 \u03BCm.").And.Contain($"edition {Edition}"));
        }

        [TestCase("install")]
        [TestCase("import")]
        public async Task Without_the_licence_accepted_nothing_is_written(string command)
        {
            var run = await this.Run(command, "--file", this.workbook, "--edition", Edition);

            Assert.Multiple(() =>
            {
                Assert.That(run.ExitCode, Is.EqualTo(1));
                Assert.That(run.Output, Does.Contain("licence").And.Contain("--accept-licence"));
                Assert.That(this.home.GetDirectories(), Is.Empty);
            });
        }

        [Test]
        public async Task The_steps_of_an_install_can_be_done_one_at_a_time()
        {
            var import = await this.Run("import", "--file", this.workbook, "--edition", Edition, "--accept-licence");
            var early = await this.Run("query", "standards");
            var listed = await this.Run("list");
            var generate = await this.Run("generate");
            var query = await this.Run("query", "standards");

            Assert.Multiple(() =>
            {
                Assert.That((import.ExitCode, early.ExitCode, generate.ExitCode, query.ExitCode), Is.EqualTo((0, 1, 0, 0)));
                Assert.That(import.Output, Does.Contain($"generate --edition {Edition}"));
                Assert.That(listed.Output, Does.Contain("not requirements, tables, definitions, search-index"));
                Assert.That(generate.Output, Does.Contain("generated requirements").And.Contain("generated search-index").And.Contain("no tables, since no Word file").And.Contain("no definitions, since no Word file"));
            });
        }

        [Test]
        public async Task Word_files_are_imported_and_what_does_not_fit_is_said()
        {
            await this.Install(Edition);
            var file = new SyntheticWord()
                .Paragraph("require:level1", "The \u201Cgizmo\u201D is blue.")
                .Save(Path.Combine(this.workspace.FullName, "ECSS-X-ST-10C_Rev.1(1January2031).docx"));
            var other = new SyntheticWord().Paragraph("Normal", "A frobnicator.").Save(Path.Combine(this.workspace.FullName, "notes.docx"));

            var refused = await this.Run("import-word", "--file", file.FullName);
            var unknown = await this.Run("import-word", "--file", other.FullName, "--accept-licence");
            var run = await this.Run("import-word", "--file", file.FullName, "--accept-licence");

            Assert.Multiple(() =>
            {
                Assert.That((refused.ExitCode, unknown.ExitCode, run.ExitCode), Is.EqualTo((1, 1, 0)), run.Output);
                Assert.That(refused.Output, Does.Contain("--accept-licence"));
                Assert.That(unknown.Output, Does.Contain("'notes.docx' is not named after a standard"));
                Assert.That(run.Output, Does.Contain($"Imported 1 Word file into {Edition}"));
                Assert.That(run.Output, Does.Contain("1 of 2 requirements not found: 5.1b"));
            });
        }

        [Test]
        public async Task Of_a_package_the_files_that_are_not_imported_are_said_and_a_long_list_is_cut()
        {
            var earm = new SyntheticEarm()
                .DataSheet(
                    "Current DOORS1.0",
                    [
                        .. "abcdefgh".Select(letter => SyntheticEarm.Row("ECSS-X-ST-10C", $"5.1{letter}", $"X_{letter}", $"The gizmo {letter}{letter}{letter} is blue.")),
                        SyntheticEarm.Row("ECSS-X-ST-20C", "5.1a", "Y_01", "The wibble is £ 5 kg."),
                    ])
                .DataSheet("Superseded DOORS1.0")
                .Save(Path.Combine(this.workspace.FullName, "long.xlsx"));
            await this.Run("install", "--file", earm.FullName, "--edition", Edition, "--accept-licence");
            var package = Path.Combine(this.workspace.FullName, "package.zip");

            await using (var archive = await ZipFile.OpenAsync(package, ZipArchiveMode.Create))
            {
                foreach (var (name, text) in new[]
                {
                    ("ECSS-X-ST-10C.docx", "The gizmo aaa is blue."), ("ECSS-X-ST-20C.docx", "The wibble is ≤ 5 kg."), ("notes.docx", "A frobnicator."),
                })
                {
                    var file = new SyntheticWord().Paragraph("Normal", text).Save(Path.Combine(this.workspace.FullName, name));
                    await archive.CreateEntryFromFileAsync(file.FullName, name);
                }
            }

            var run = await this.Run("import-word", "--file", package, "--accept-licence");
            await File.WriteAllTextAsync(
                Directory.GetFiles(this.home.FullName, "ECSS-X-ST-10C.docx", SearchOption.AllDirectories).Single(), "damaged");
            await File.WriteAllTextAsync(
                Path.Combine(Path.GetDirectoryName(Directory.GetFiles(this.home.FullName, "ECSS-X-ST-20C.docx", SearchOption.AllDirectories).Single())!, "X Annex A.docx"),
                "damaged");
            var damaged = await this.Run("import-word", "--file", Path.Combine(this.workspace.FullName, "ECSS-X-ST-20C.docx"), "--accept-licence");

            Assert.Multiple(() =>
            {
                Assert.That((run.ExitCode, damaged.ExitCode), Is.EqualTo((0, 0)), run.Output);
                Assert.That(Flat(run.Output), Does.Contain($"Imported 2 Word files into {Edition}."));
                Assert.That(Flat(run.Output), Does.Contain("Not imported: 'notes.docx' is not named after a standard"));
                Assert.That(Flat(run.Output), Does.Contain("ECSS-X-ST-10C: 7 of 8 requirements not found: 5.1b, 5.1c, 5.1d, 5.1e, 5.1f and 2 more"));
                Assert.That(Flat(run.Output), Does.Contain("In the 2 standards with a Word file, 2 of 9 requirements are found. 0 current standards"));
                Assert.That(Flat(run.Output), Does.Contain("4 of their clauses have no title that is certain."), "5 and 5.1 in both");
                Assert.That(Flat(run.Output), Does.Contain("1 requirements lack a symbol that the Word file has."));
                Assert.That(Flat(damaged.Output), Does.Contain("ECSS-X-ST-20C: 'X Annex A.docx' cannot be read"));
                Assert.That(Flat(damaged.Output), Does.Not.Contain("ECSS-X-ST-10C:"), "only what was imported now is told");
            });

            static string Flat(string output) => string.Join(' ', output.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        }

        [Test]
        public async Task An_artifact_there_is_not_is_refused_in_words_for_a_user()
        {
            await this.Install(Edition);

            var run = await this.Run("generate", "nonsense");

            Assert.Multiple(() =>
            {
                Assert.That(run.ExitCode, Is.EqualTo(1));
                Assert.That(run.Output, Does.Contain("Nothing generates 'nonsense'").And.Not.Contain("Parameter"));
            });
        }

        [Test]
        public async Task The_installed_editions_are_listed_with_the_default_and_what_there_is()
        {
            var none = await this.Run("list");
            await this.Install(Older);
            await this.Install(Edition);

            var editions = (await this.Json("list")).Document.GetProperty("editions").EnumerateArray().ToList();

            Assert.Multiple(() =>
            {
                Assert.That((none.ExitCode, none.Output.Contains("No edition is installed", StringComparison.Ordinal)), Is.EqualTo((0, true)));
                Assert.That(
                    editions.Select(edition => (edition.GetProperty("edition").GetString(), edition.GetProperty("isDefault").GetBoolean())),
                    Is.EqualTo(new[] { (Edition, true), (Older, false) }));
                Assert.That(editions[0].GetProperty("artifacts").EnumerateArray().Select(each => each.GetProperty("isGenerated").GetBoolean()), Is.EqualTo(new[] { true, false, false, true }), "there is no Word file to take tables and definitions from");
                Assert.That(editions[0].GetProperty("totals").GetProperty("recordsWritten").GetInt32(), Is.EqualTo(2));
                Assert.That(editions[0].GetProperty("source").GetProperty("verified").GetBoolean(), Is.False);
            });
        }

        [Test]
        public async Task A_damaged_report_leaves_the_edition_in_the_list()
        {
            await this.Install(Edition);
            await File.WriteAllTextAsync(new SageLayout(this.home).GenerationReport(EditionId.Parse(Edition)).FullName, "{");

            var list = await this.Json("list");

            Assert.Multiple(() =>
            {
                Assert.That(list.ExitCode, Is.Zero);
                Assert.That(list.Document.GetProperty("editions")[0].GetProperty("totals").ValueKind, Is.EqualTo(JsonValueKind.Null));
            });
        }

        [Test]
        public async Task The_default_can_be_changed_and_another_edition_removed()
        {
            await this.Install(Older);
            await this.Install(Edition);

            var refused = await this.Run("remove", "--edition", Edition);
            var use = await this.Run("use", "--edition", Older);
            var remove = await this.Run("remove", "--edition", Edition);
            var last = await this.Run("remove", "--edition", Older);
            var forced = await this.Run("remove", "--edition", Older, "--force");

            Assert.Multiple(() =>
            {
                Assert.That((refused.ExitCode, refused.Output.Contains("is the default", StringComparison.Ordinal)), Is.EqualTo((1, true)));
                Assert.That((use.ExitCode, use.Output.Contains($"it was {Edition}", StringComparison.Ordinal)), Is.EqualTo((0, true)));
                Assert.That((remove.ExitCode, last.ExitCode, forced.ExitCode), Is.EqualTo((0, 1, 0)));
            });
        }

        [Test]
        public async Task An_install_can_leave_the_default_as_it_is()
        {
            await this.Install(Older);

            var install = await this.Run(
                "install", "--file", this.workbook, "--edition", Edition, "--accept-licence", "--keep-default");
            var standards = await this.Json("query", "standards");

            Assert.Multiple(() =>
            {
                Assert.That((install.ExitCode, install.Output.Contains("default", StringComparison.Ordinal)), Is.EqualTo((0, false)));
                Assert.That(standards.Document.GetProperty("grounding").GetProperty("edition").GetString(), Is.EqualTo(Older));
            });
        }

        [Test]
        public async Task Two_installs_at_once_leave_a_whole_installation()
        {
            var arguments = new[] { "--edition", Edition, "--file", this.workbook, "--accept-licence" };

            using var console = new RecordedConsole();
            var codes = await Task.WhenAll(
                Task.Run(() => Program.Main(["install", .. arguments, "--repository-root", this.home.FullName])),
                Task.Run(() => Program.Main(["install", .. arguments, "--repository-root", this.home.FullName])));
            var requirement = await Program.Main(
                ["query", "requirement", "--standard", "ECSS-X-ST-10", "--number", "5.1a", "--repository-root", this.home.FullName]);

            Assert.Multiple(() =>
            {
                // The second is refused, or comes after the first and does it again.
                Assert.That(codes, Has.Some.EqualTo(0).And.All.AnyOf(0, 1));
                Assert.That(requirement, Is.Zero);
            });
        }

        [Test]
        public async Task Every_option_of_finding_standards_is_used()
        {
            var two = new SyntheticEarm()
                .DataSheet(
                    "Current DOORS1.0",
                    SyntheticEarm.Row("ECSS-X-ST-10C", "5.1a", "X_01", "The gizmo of the gizmo is a gizmo."),
                    SyntheticEarm.Row("ECSS-Y-ST-20C", "5.1a", "Y_01", "The gizmo is on the blue wall of the old cellar."))
                .DataSheet("Superseded DOORS1.0")
                .Save(Path.Combine(this.workspace.FullName, "two.xlsx"));
            await this.Install(Edition);
            await this.Run("install", "--file", two.FullName, "--edition", Older, "--accept-licence", "--keep-default");

            var found = new[]
            {
                await Find(), await Find("--edition", Older), await Find("--edition", Older, "--limit", "1"),
                await Find("--edition", Older, "--branch", "Y"), await Find("--edition", Older, "--discipline", "Y-20"),
            };

            Assert.That(
                found,
                Is.EqualTo(new[] { "ECSS-X-ST-10C-Rev.1", "ECSS-X-ST-10C ECSS-Y-ST-20C", "ECSS-X-ST-10C", "ECSS-Y-ST-20C", "ECSS-Y-ST-20C" }));

            async Task<string> Find(params string[] options)
            {
                var answer = await this.Json(["query", "find", "--topic", "gizmo", .. options]);

                return string.Join(' ', answer.Document.GetProperty("value").GetProperty("standards").EnumerateArray().Select(each => each.GetProperty("standard").GetString()));
            }
        }

        [Test]
        public async Task Two_revisions_can_be_compared_with_every_option()
        {
            var revisions = new SyntheticEarm()
                .DataSheet(
                    "Current DOORS1.0",
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.2", "5.1a", "X_01", "The gizmo is blue."),
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.2", "5.1b", "X_02", "The wibble is round."))
                .DataSheet(
                    "Superseded DOORS1.0",
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1a", "X_01", "The gizmo is green.", project: "ECSS - Superseded v1.0"),
                    SyntheticEarm.Row("ECSS-X-ST-10C", "5.1a", "X_01", "The gizmo is red.", project: "ECSS - Superseded v1.0"))
                .Save(Path.Combine(this.workspace.FullName, "revisions.xlsx"));
            await this.Install(Edition);
            await this.Run("install", "--file", revisions.FullName, "--edition", Older, "--accept-licence", "--keep-default");
            string[] command = ["query", "compare", "--from", "ECSS-X-ST-10C", "--edition", Older];

            var whole = (await this.Json(command)).Document.GetProperty("value");
            var part = (await this.Json([.. command, "--to", "ECSS-X-ST-10C Rev.1"])).Document.GetProperty("value");
            var first = (await this.Json([.. command, "--limit", "1"])).Document.GetProperty("value");
            var second = (await this.Json([.. command, "--limit", "1", "--cursor", first.GetProperty("nextCursor").GetString()!])).Document.GetProperty("value");
            var elsewhere = await this.Run("query", "compare", "--from", "ECSS-X-ST-10C");
            var editions = (await this.Json(["query", "compare", "--from-edition", Older, "--edition", Edition])).Document.GetProperty("value");
            var usual = (await this.Json(["query", "compare", "--from-edition", Older])).Document.GetProperty("value");
            var same = await this.Run("query", "compare", "--from-edition", Older, "--edition", Older);
            var standard = (await this.Json(["query", "compare", "--from", "ECSS-X-ST-10C Rev.1", "--from-edition", Older])).Document.GetProperty("value");

            Assert.Multiple(() =>
            {
                Assert.That((whole.GetProperty("to").GetString(), whole.GetProperty("total").GetInt32()), Is.EqualTo(("ECSS-X-ST-10C-Rev.2", 2)));
                Assert.That((part.GetProperty("to").GetString(), part.GetProperty("total").GetInt32()), Is.EqualTo(("ECSS-X-ST-10C-Rev.1", 1)));
                Assert.That((first.GetProperty("items").GetArrayLength(), second.GetProperty("position").GetInt32()), Is.EqualTo((1, 2)));
                Assert.That(elsewhere.ExitCode, Is.EqualTo(1), "the default edition has only one revision");
                Assert.That((editions.GetProperty("fromEdition").GetString(), editions.GetProperty("toEdition").GetString()), Is.EqualTo((Older, Edition)));
                Assert.That(usual.GetRawText(), Is.EqualTo(editions.GetRawText()), "that is the default edition");
                Assert.That(same.ExitCode, Is.EqualTo(1));
                Assert.That(same.Output, Does.Contain("Both sides are edition"));
                Assert.That((standard.GetProperty("fromEdition").GetString(), standard.GetProperty("toEdition").GetString()), Is.EqualTo((Older, Edition)));
            });
        }

        [Test]
        public async Task Every_question_can_be_asked()
        {
            await this.Install(Edition);
            var review = Path.Combine(this.workspace.FullName, "review.json");
            await File.WriteAllTextAsync(review, """[{"requirement":"5.1a","verdict":"partly-met","quote":"is blue"}]""");

            var standard = await this.Json("query", "standard", "--standard", "ECSS-X-ST-10");
            var search = await this.Json("query", "search", "--text", "gizmo", "--kind", "requirement");
            var filtered = await this.Json("query", "search", "--text", "gizmo", "--kind", "permission");
            var find = await this.Json("query", "find", "--topic", "gizmo", "--branch", "X", "--discipline", "X-10", "--limit", "1", "--edition", Edition);
            var elsewhere = await this.Run("query", "find", "--topic", "gizmo", "--discipline", "X-99");
            var checklist = await this.Json("query", "checklist", "--standard", "ECSS-X-ST-10", "--clause", "5", "--limit", "1");
            var cursor = checklist.Document.GetProperty("value").GetProperty("nextCursor").GetString()!;
            var rest = await this.Json("query", "checklist", "--standard", "ECSS-X-ST-10", "--clause", "5", "--limit", "1", "--cursor", cursor);
            var verify = await this.Json("query", "verify", "--standard", "ECSS-X-ST-10", "--review", review);
            var address = standard.Document.GetProperty("value").GetProperty("address").GetString()!;
            var resolve = await this.Json("query", "resolve", "--address", address);

            Assert.Multiple(() =>
            {
                Assert.That(
                    new[] { standard, search, filtered, find, checklist, rest, verify, resolve }.Select(answer => answer.ExitCode), Has.All.Zero);
                Assert.That(search.Document.ToString(), Does.Contain("5.1a"));
                Assert.That(filtered.Document.ToString(), Does.Not.Contain("5.1a"));
                Assert.That(find.Document.ToString(), Does.Contain("ECSS-X-ST-10C").And.Contain("/clause/5"));
                Assert.That(elsewhere.ExitCode, Is.EqualTo(1), "no standard is of that discipline");
                Assert.That(checklist.Document.ToString(), Does.Contain("5.1a").And.Not.Contain("5.1b"));
                Assert.That(rest.Document.ToString(), Does.Contain("5.1b").And.Not.Contain("5.1a"));
                Assert.That(verify.Document.ToString(), Does.Contain("5.1b"), "the requirement the review left out");
            });
        }

        [Test]
        public async Task The_rest_of_a_table_can_be_asked()
        {
            await this.Install(Edition);
            var file = new SyntheticWord()
                .Paragraph("heading 1", "Care")
                .Paragraph("caption", "Table 1-1: Colours")
                .Table(SyntheticWord.Row("Lever", "Turquoise"), SyntheticWord.Row("Handle", "Red"))
                .Save(Path.Combine(this.workspace.FullName, "ECSS-X-ST-10C_Rev.1(1January2031).docx"));
            var import = await this.Run("import-word", "--file", file.FullName, "--accept-licence");
            var address = $"standardssage://{Edition}/ECSS-X-ST-10C-Rev.1/table/1-1";

            var whole = await this.Json("query", "resolve", "--address", address);
            var rest = await this.Json("query", "resolve", "--address", address, "--row", "2");

            Assert.Multiple(() =>
            {
                Assert.That((import.ExitCode, whole.ExitCode, rest.ExitCode), Is.EqualTo((0, 0, 0)), import.Output);
                Assert.That(whole.Document.ToString(), Does.Contain("Turquoise").And.Contain("Handle"));
                Assert.That(rest.Document.ToString(), Does.Contain("Handle").And.Not.Contain("Turquoise"));
            });
        }

        [Test]
        public async Task The_meaning_of_a_term_can_be_asked()
        {
            await this.Install(Edition);
            var early = await this.Json("query", "definition", "--term", "wibble");
            var file = new SyntheticWord()
                .Paragraph("heading 1", "Terms")
                .Paragraph("heading 2", "Terms of this standard")
                .Paragraph("Definition1", "wibble")
                .Paragraph("paragraph", "thing that wobbles")
                .Save(Path.Combine(this.workspace.FullName, "ECSS-S-ST-00-01C(1January2031).docx"));
            var import = await this.Run("import-word", "--file", file.FullName, "--accept-licence");

            var every = await this.Json("query", "definition", "--term", "wibbles");
            var one = await this.Json("query", "definition", "--term", "wibble", "--standard", "ECSS-S-ST-00-01", "--issue", "C", "--revision", "0", "--edition", Edition);
            var none = await this.Json("query", "definition", "--term", "gizmo");

            Assert.Multiple(() =>
            {
                Assert.That((early.ExitCode, import.ExitCode, every.ExitCode, one.ExitCode, none.ExitCode), Is.EqualTo((1, 0, 0, 0, 1)), import.Output);
                Assert.That(early.Document.ToString(), Does.Contain("import-word"));
                Assert.That(every.Document.ToString(), Does.Contain("thing that wobbles"));
                Assert.That(one.Document.ToString(), Does.Contain("ECSS-S-ST-00-01C, definition 1.1.1"));
                Assert.That(none.Document.ToString(), Does.Contain("No active standard defines").And.Contain("asked: 1."));
            });
        }

        [Test]
        public async Task What_is_not_there_gives_exit_code_1_and_says_why()
        {
            await this.Install(Edition);

            var text = await this.Run("query", "requirement", "--standard", "ECSS-X-ST-10", "--number", "9.9a");
            var json = await this.Json("query", "requirement", "--standard", "ECSS-X-ST-10", "--number", "9.9a");

            Assert.Multiple(() =>
            {
                Assert.That((text.ExitCode, json.ExitCode), Is.EqualTo((1, 1)));
                Assert.That(text.Output, Does.Contain("has no requirement 9.9a"));
                Assert.That(json.Document.GetProperty("miss").GetProperty("message").GetString(), Does.Contain("has no requirement 9.9a"));
            });
        }

        [TestCase("not json")]
        [TestCase("null")]
        [TestCase("""[{"requirement":"5.1a","verdict":"fine","quote":null}]""")]
        public async Task A_file_that_is_no_review_is_refused(string content)
        {
            await this.Install(Edition);
            var review = Path.Combine(this.workspace.FullName, "review.json");
            await File.WriteAllTextAsync(review, content);

            var run = await this.Json("query", "verify", "--standard", "ECSS-X-ST-10", "--review", review);

            Assert.That((run.ExitCode, run.Error?.Contains("review.json", StringComparison.Ordinal)), Is.EqualTo((1, true)));
        }

        [Test]
        public async Task A_failure_is_json_too_when_json_is_asked_for()
        {
            var manifest = new SageLayout(this.home).EditionManifest;
            manifest.Directory!.Create();
            await File.WriteAllTextAsync(manifest.FullName, "{");

            var mistake = await this.Json("query", "requirement", "--standard", "ECSS-X-ST-10");
            var damaged = await this.Json("list");

            Assert.Multiple(() =>
            {
                Assert.That((mistake.ExitCode, damaged.ExitCode), Is.EqualTo((1, 1)));
                Assert.That(mistake.Error, Does.Contain("--number"));
                Assert.That(damaged.Error, Does.Contain("editions.json"));
            });
        }

        private async Task Install(string edition)
        {
            var install = await this.Run("install", "--file", this.workbook, "--edition", edition, "--accept-licence");

            Assert.That(install.ExitCode, Is.Zero, install.Output);
        }

        private async Task<(int ExitCode, string Output)> Run(params string[] arguments)
        {
            using var console = new RecordedConsole();
            var exitCode = await Program.RunAsync([.. arguments, "--repository-root", this.home.FullName], this.site.Register);

            return (exitCode, console.Output);
        }

        private async Task<(int ExitCode, JsonElement Document, string? Error)> Json(params string[] arguments)
        {
            var (exitCode, output) = await this.Run([.. arguments, "--json"]);
            var document = JsonDocument.Parse(output).RootElement;

            return (exitCode, document, document.TryGetProperty("error", out var error) ? error.GetString() : null);
        }
    }
}
