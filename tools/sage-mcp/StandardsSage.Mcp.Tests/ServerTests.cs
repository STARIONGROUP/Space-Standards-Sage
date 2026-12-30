// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Mcp.Tests
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging;

    using ModelContextProtocol;
    using ModelContextProtocol.Protocol;

    using NUnit.Framework;

    using StandardsSage.Knowledge;
    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Tests;

    /// <summary>
    /// Tests each tool as a client calls it: over the protocol, on a made-up workbook the server itself installed.
    /// </summary>
    [TestFixture]
    public class ServerTests
    {
        // A date nothing was published on: under a known edition, a file with another hash is refused.
        private const string Edition = "ecss-2031-01-02";
        private const string Standard = "ECSS-X-ST-10C-Rev.1";

        private DirectoryInfo workspace = null!;
        private string workbook = null!;
        private InMemoryServer server = null!;
        private RecordedLog log = null!;

        [OneTimeSetUp]
        public async Task OneTimeSetUp()
        {
            this.workspace = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-mcp-{Guid.NewGuid():N}"));
            this.workbook = new SyntheticEarm()
                .DataSheet(
                    "Current DOORS1.0",
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1a", "X_01", "The \u201Cgizmo\u201D is blue."),
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1b", "X_02", "The wibble is round.", type: "Recommendation"),
                    SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "6.1a", "X_03", "The frobnicator is loud."))
                .DataSheet(
                    "Superseded DOORS1.0",
                    SyntheticEarm.Row("ECSS-X-ST-10C", "5.1a", "X_01", "The gizmo is red.", project: "ECSS - Superseded v1.0"))
                .Save(Path.Combine(this.workspace.FullName, "export.xlsx"))
                .FullName;
            this.log = new RecordedLog();
            this.server = await InMemoryServer.StartAsync(this.workspace.CreateSubdirectory("home"), this.log);

            await this.server.AskAsync("standardssage_install", new { file = this.workbook, acceptLicence = true, edition = Edition });
        }

        [OneTimeTearDown]
        public async Task OneTimeTearDown()
        {
            await this.server.DisposeAsync();
            this.log.Dispose();
            this.workspace.Delete(recursive: true);
        }

        [SetUp]
        public void SetUp() => this.log.Lines.Clear();

        [Test]
        public void The_client_gets_the_name_and_the_instructions()
        {
            Assert.Multiple(() =>
            {
                Assert.That(this.server.Client.ServerInfo?.Name, Is.EqualTo("standardssage"));
                Assert.That(this.server.Client.ServerInstructions, Is.EqualTo(ServerInstructions.Text));
            });
        }

        [Test]
        public async Task The_status_names_what_is_installed()
        {
            var edition = (await this.server.AskAsync("standardssage_status", new { })).GetProperty("editions")[0];

            Assert.That(
                (edition.GetProperty("edition").GetString(), edition.GetProperty("isDefault").GetBoolean()), Is.EqualTo((Edition, true)));
        }

        [Test]
        public async Task The_standards_are_listed_or_one_is_described()
        {
            var active = await this.server.AskAsync("standardssage_standard", new { });
            var all = await this.server.AskAsync("standardssage_standard", new { status = "any", branch = "X" });
            var one = await this.server.AskAsync("standardssage_standard", new { standard = "ECSS-X-ST-10" });

            Assert.Multiple(() =>
            {
                Assert.That(active.GetProperty("value").GetArrayLength(), Is.EqualTo(1));
                Assert.That(all.GetProperty("value").GetArrayLength(), Is.EqualTo(2));
                Assert.That(one.GetProperty("value").GetRawText(), Does.Contain(Standard));
            });
        }

        [Test]
        public async Task A_requirement_is_given_with_its_exact_text_citation_and_grounding()
        {
            var answer = await this.server.AskAsync("standardssage_lookup", new { standard = "ECSS-X-ST-10", number = "5.1a" });
            var value = answer.GetProperty("value");

            Assert.Multiple(() =>
            {
                Assert.That(value.GetProperty("text").GetString(), Is.EqualTo("The \u201Cgizmo\u201D is blue."));
                Assert.That(value.GetProperty("citation").GetString(), Is.EqualTo("ECSS-X-ST-10C Rev.1, requirement 5.1a"));
                Assert.That(answer.GetProperty("grounding").GetProperty("tier").GetString(), Is.EqualTo("NORMATIVE"));
            });
        }

        [Test]
        public async Task A_search_uses_every_filter()
        {
            var all = await this.server.AskAsync("standardssage_search", new { text = "gizmo wibble frobnicator" });
            var one = await this.server.AskAsync("standardssage_search", new { text = "gizmo wibble frobnicator", limit = 1 });
            var kind = await this.server.AskAsync("standardssage_search", new { text = "gizmo wibble frobnicator", kind = "recommendation" });
            var old = await this.server.AskAsync("standardssage_search", new { text = "gizmo", status = "superseded" });
            var named = await this.server.AskAsync("standardssage_search", new { text = "gizmo", standard = "ECSS-X-ST-10C" });
            var none = await this.server.AskAsync("standardssage_search", new { text = "gizmo", branch = "Q" });
            var discipline = await this.server.AskAsync("standardssage_search", new { text = "gizmo", discipline = "Q-10" });

            Assert.Multiple(() =>
            {
                Assert.That(Hits(all), Is.EquivalentTo(new[] { "5.1a", "5.1b", "6.1a" }));
                Assert.That(Hits(one), Has.Count.EqualTo(1));
                Assert.That(Hits(kind), Is.EqualTo(new[] { "5.1b" }));
                Assert.That(old.GetRawText(), Does.Contain("The gizmo is red"));
                Assert.That(named.GetRawText(), Does.Contain("gizmo"));
                Assert.That(none.GetProperty("miss").GetProperty("reason").GetString(), Is.EqualTo("filter"));
                Assert.That(discipline.GetProperty("miss").GetProperty("reason").GetString(), Is.EqualTo("filter"));
            });
        }

        [Test]
        public async Task A_checklist_comes_in_pages_and_a_review_is_checked_against_it()
        {
            var scope = new { standard = "ECSS-X-ST-10", clauses = new[] { "5" }, limit = 1 };
            var first = (await this.server.AskAsync("standardssage_checklist", scope)).GetProperty("value");
            var second = (await this.server.AskAsync(
                "standardssage_checklist",
                new { scope.standard, scope.clauses, scope.limit, cursor = first.GetProperty("nextCursor").GetString() })).GetProperty("value");
            var kinds = (await this.server.AskAsync(
                "standardssage_checklist", new { scope.standard, kinds = new[] { "recommendation" } })).GetProperty("value");
            var check = (await this.server.AskAsync(
                "standardssage_verify",
                new
                {
                    scope.standard,
                    scope.clauses,
                    items = new object[]
                    {
                        new { requirement = "5.1a", verdict = "partly-met", quote = "The \u201Cgizmo\u201D is blue." },
                        new { requirement = "5.1b", verdict = "cannot-tell", quote = "The wibble is square." },
                    },
                })).GetProperty("value");

            Assert.Multiple(() =>
            {
                Assert.That(first.GetProperty("total").GetInt32(), Is.EqualTo(2));
                Assert.That(Numbers(first).Concat(Numbers(second)), Is.EqualTo(new[] { "5.1a", "5.1b" }));
                Assert.That(second.GetProperty("nextCursor").ValueKind, Is.EqualTo(JsonValueKind.Null));
                Assert.That(Numbers(kinds), Is.EqualTo(new[] { "5.1b" }));
                Assert.That(check.GetProperty("findings").GetArrayLength(), Is.EqualTo(1), "only the changed quotation");
                Assert.That(check.GetProperty("tally").GetProperty("partly-met").GetInt32(), Is.EqualTo(1));
            });
        }

        [Test]
        public async Task Finding_standards_uses_every_argument()
        {
            var all = await this.server.AskAsync("standardssage_find", new { topic = "gizmo frobnicator" });
            var one = await this.server.AskAsync("standardssage_find", new { topic = "gizmo frobnicator", branch = "X", discipline = "X-10", limit = 1, edition = Edition });
            var branch = await this.server.AskAsync("standardssage_find", new { topic = "gizmo", branch = "Q" });
            var discipline = await this.server.AskAsync("standardssage_find", new { topic = "gizmo", discipline = "Q-10" });
            var limit = await this.server.CallAsync("standardssage_find", new { topic = "gizmo", limit = 51 });
            var edition = await this.server.CallAsync("standardssage_find", new { topic = "gizmo", edition = "ecss-1999-01-01" });
            var first = all.GetProperty("value").GetProperty("standards")[0];

            Assert.Multiple(() =>
            {
                Assert.That(first.GetProperty("standard").GetString(), Is.EqualTo("ECSS-X-ST-10C-Rev.1"));
                Assert.That(first.GetProperty("clauses")[0].GetProperty("address").GetString(), Does.Contain("/clause/"));
                Assert.That(one.GetProperty("value").GetProperty("standards").GetArrayLength(), Is.EqualTo(1));
                Assert.That(branch.GetProperty("miss").GetProperty("reason").GetString(), Is.EqualTo("filter"));
                Assert.That(discipline.GetProperty("miss").GetProperty("reason").GetString(), Is.EqualTo("filter"));
                Assert.That((limit.IsError, edition.IsError), Is.EqualTo((true, true)));
            });
        }

        [Test]
        public async Task Finding_standards_gives_no_text_of_requirements()
        {
            const string Words = "gizmo wibble frobnicator";
            var texts = new[] { "is blue", "is round", "is loud" };

            var find = (await this.server.AskAsync("standardssage_find", new { topic = Words })).GetRawText();
            var search = (await this.server.AskAsync("standardssage_search", new { text = Words })).GetRawText();

            Assert.Multiple(() =>
            {
                Assert.That(texts.Where(text => find.Contains(text, StringComparison.Ordinal)), Is.Empty);
                Assert.That(texts.Where(text => search.Contains(text, StringComparison.Ordinal)), Is.EqualTo(texts), "a search does give them");
            });
        }

        [Test]
        public async Task Comparing_two_revisions_uses_every_argument()
        {
            const string From = "ECSS-X-ST-10C";
            var first = (await this.server.AskAsync("standardssage_compare", new { from = From, to = "ECSS-X-ST-10C Rev.1", limit = 2, edition = Edition })).GetProperty("value");
            var second = (await this.server.AskAsync("standardssage_compare", new { from = From, limit = 2, cursor = first.GetProperty("nextCursor").GetString() })).GetProperty("value");
            var same = await this.server.AskAsync("standardssage_compare", new { from = From, to = From });
            var edition = await this.server.CallAsync("standardssage_compare", new { from = From, edition = "ecss-1999-01-01" });
            var reversed = await this.server.CallAsync("standardssage_compare", new { from = "ECSS-X-ST-10C Rev.1", to = From });
            var changed = first.GetProperty("items")[0];

            Assert.Multiple(() =>
            {
                Assert.That(first.GetProperty("total").GetInt32(), Is.EqualTo(3));
                Assert.That(changed.GetProperty("differences")[0].GetString(), Is.EqualTo("text"));
                Assert.That(changed.GetProperty("pairedBy").GetString(), Is.EqualTo("source-id"));
                Assert.That(changed.GetProperty("from").GetProperty("text").GetString(), Is.EqualTo("The gizmo is red."));
                Assert.That((second.GetProperty("position").GetInt32(), second.GetProperty("items").GetArrayLength()), Is.EqualTo((3, 1)));
                Assert.That(same.GetProperty("miss").GetProperty("reason").GetString(), Is.EqualTo("revision"));
                Assert.That((edition.IsError, reversed.IsError), Is.EqualTo((true, true)));
                Assert.That(reversed.Text, Does.Contain("is newer than"));
            });
        }

        [Test]
        public async Task A_second_edition_answers_beside_the_first_until_it_is_removed()
        {
            const string Older = "ecss-2030-01-02";
            var file = new SyntheticEarm()
                .DataSheet("Current DOORS1.0", SyntheticEarm.Row("ECSS-X-ST-10C Rev.1", "5.1a", "X_01", "The gizmo is green."))
                .Save(Path.Combine(this.workspace.FullName, "older.xlsx"))
                .FullName;
            await using var both = await InMemoryServer.StartAsync(this.workspace.CreateSubdirectory("both"));
            await both.AskAsync("standardssage_install", new { file, acceptLicence = true, edition = Older });
            await both.AskAsync("standardssage_install", new { file = this.workbook, acceptLicence = true, edition = Edition });

            var named = await TextOf(new { standard = "ECSS-X-ST-10", number = "5.1a", edition = Older });
            var one = (await both.AskAsync("standardssage_compare", new { from = Standard, fromEdition = Older })).GetProperty("value");
            var whole = (await both.AskAsync("standardssage_compare", new { fromEdition = Older, edition = Edition })).GetProperty("value");
            var blank = (await both.AskAsync("standardssage_compare", new { from = " ", to = "", cursor = "", fromEdition = Older })).GetProperty("value");
            var refused = await both.CallAsync("standardssage_remove", new { edition = Edition });
            var used = await both.AskAsync("standardssage_use", new { edition = $" {Older} " });
            var usual = await TextOf(new { standard = "ECSS-X-ST-10", number = "5.1a" });
            var removed = await both.AskAsync("standardssage_remove", new { edition = Edition });
            var gone = await both.CallAsync("standardssage_compare", new { from = Standard, fromEdition = Older, edition = Edition });
            var last = await both.CallAsync("standardssage_remove", new { edition = Older });
            var forced = await both.CallAsync("standardssage_remove", new { edition = Older, force = true });
            var left = await both.AskAsync("standardssage_status", new { });

            Assert.Multiple(() =>
            {
                Assert.That((named, usual), Is.EqualTo(("The gizmo is green.", "The gizmo is green.")));
                Assert.That((one.GetProperty("fromEdition").GetString(), one.GetProperty("toEdition").GetString()), Is.EqualTo((Older, Edition)));
                Assert.That((one.GetProperty("total").GetInt32(), one.GetProperty("added").GetInt32()), Is.EqualTo((3, 2)));
                Assert.That(
                    whole.GetProperty("items").EnumerateArray().Select(item => $"{item.GetProperty("designation")} {item.GetProperty("differences")[0]}"),
                    Is.EqualTo(new[] { "ECSS-X-ST-10C added", $"{Standard} requirements" }));
                Assert.That(whole.GetRawText(), Does.Not.Contain("gizmo"), "it gives no text");
                Assert.That(blank.GetRawText(), Is.EqualTo(whole.GetRawText()), "a blank argument is none");
                Assert.That((refused.IsError, last.IsError, forced.IsError), Is.EqualTo((true, true, false)));
                Assert.That(refused.Text, Does.Contain("default edition"));
                Assert.That((used.GetProperty("default").GetString(), used.GetProperty("previous").GetString()), Is.EqualTo((Older, Edition)));
                Assert.That(removed.GetProperty("removed").GetString(), Is.EqualTo(Edition));
                Assert.That(gone.IsError, Is.True);
                Assert.That(gone.Text, Does.Contain($"'{Edition}'").And.Contain(Older));
                Assert.That(left.GetProperty("editions").GetArrayLength(), Is.Zero);
            });

            async Task<string?> TextOf(object arguments) =>
                (await both.AskAsync("standardssage_lookup", arguments)).GetProperty("value").GetProperty("text").GetString();
        }

        [Test]
        public async Task A_comparison_says_what_it_needs()
        {
            var nothing = await this.server.CallAsync("standardssage_compare", new { });
            var blank = await this.server.CallAsync("standardssage_compare", new { fromEdition = " " });
            var to = await this.server.CallAsync("standardssage_compare", new { to = Standard, fromEdition = Edition });
            var cursor = await this.server.CallAsync("standardssage_compare", new { cursor = "1-abc", fromEdition = Edition });
            var same = await this.server.CallAsync("standardssage_compare", new { fromEdition = Edition });

            Assert.Multiple(() =>
            {
                Assert.That(new[] { nothing, to, cursor, same }.Select(call => call.IsError), Has.All.True);
                Assert.That(nothing.Text, Does.Contain("'from'").And.Contain("'fromEdition'"));
                Assert.That((blank.IsError, blank.Text), Is.EqualTo((true, nothing.Text)));
                Assert.That(new[] { to.Text, cursor.Text }, Has.All.Contains("no 'to' and no pages"));
                Assert.That(same.Text, Does.Contain("only ECSS edition installed"));
            });
        }

        [TestCase("standardssage_use")]
        [TestCase("standardssage_remove")]
        public async Task An_edition_that_is_not_there_cannot_be_used_or_removed(string tool)
        {
            var other = await this.server.CallAsync(tool, new { edition = "ecss-1999-01-01" });
            var wrong = await this.server.CallAsync(tool, new { edition = "today" });

            Assert.Multiple(() =>
            {
                Assert.That((other.IsError, wrong.IsError), Is.EqualTo((true, true)));
                Assert.That(other.Text, Does.Contain("not installed").And.Contain(Edition));
                Assert.That(wrong.Text, Does.Contain("'today' is not an edition"));
            });
        }

        [Test]
        public async Task Every_answer_that_carries_text_carries_the_copyright_notice()
        {
            var answers = new[]
            {
                await this.server.AskAsync("standardssage_lookup", new { standard = "ECSS-X-ST-10", number = "5.1a" }),
                await this.server.AskAsync("standardssage_search", new { text = "gizmo" }),
                await this.server.AskAsync("standardssage_checklist", new { standard = "ECSS-X-ST-10" }),
                await this.server.AskAsync("standardssage_compare", new { from = "ECSS-X-ST-10C" }),
                await this.server.AskAsync("standardssage_verify", new { standard = "ECSS-X-ST-10", items = Array.Empty<object>() }),
            };

            Assert.That(
                answers.Select(answer => answer.GetProperty("value").GetProperty("copyright").GetString()),
                Has.All.Contains("European Space Agency"));
        }

        [Test]
        public async Task The_issue_the_revision_and_the_edition_are_used()
        {
            var old = await this.server.AskAsync("standardssage_lookup", new { standard = "ECSS-X-ST-10", number = "5.1a", issue = "C", revision = 0, edition = Edition });
            var described = await this.server.AskAsync("standardssage_standard", new { standard = "ECSS-X-ST-10", issue = "C", revision = 0, edition = Edition });
            var list = await this.server.AskAsync("standardssage_checklist", new { standard = "ECSS-X-ST-10", issue = "C", revision = 0, edition = Edition });
            var check = await this.server.AskAsync(
                "standardssage_verify",
                new { standard = "ECSS-X-ST-10", issue = "C", revision = 0, kinds = new[] { "requirement" }, edition = Edition, items = Array.Empty<object>() });

            Assert.Multiple(() =>
            {
                Assert.That(old.GetProperty("value").GetProperty("text").GetString(), Is.EqualTo("The gizmo is red."));
                Assert.That(old.GetProperty("value").GetProperty("warnings").GetArrayLength(), Is.EqualTo(1));
                Assert.That(described.GetProperty("value").GetRawText(), Does.Contain("\"superseded\""));
                Assert.That(
                    new[] { list, check }.Select(answer => answer.GetProperty("value").GetProperty("standard").GetString()),
                    Has.All.EqualTo("ECSS-X-ST-10C"));
            });
        }

        [Test]
        public async Task What_is_not_found_is_an_answer_that_says_what_is_near()
        {
            var answer = await this.server.AskAsync("standardssage_lookup", new { standard = "ECSS-X-ST-10", number = "9.9z" });

            Assert.That(answer.GetProperty("miss").GetProperty("message").GetString(), Does.Contain("no requirement 9.9z"));
        }

        [Test]
        public async Task Without_the_edition_every_tool_says_how_to_install_one()
        {
            await using var empty = await InMemoryServer.StartAsync(this.workspace.CreateSubdirectory("empty"));
            var standard = "ECSS-X-ST-10";
            var calls = new[]
            {
                await empty.CallAsync("standardssage_standard", new { }),
                await empty.CallAsync("standardssage_standard", new { standard }),
                await empty.CallAsync("standardssage_lookup", new { standard, number = "5.1a" }),
                await empty.CallAsync("standardssage_search", new { text = "gizmo" }),
                await empty.CallAsync("standardssage_find", new { topic = "gizmo" }),
                await empty.CallAsync("standardssage_compare", new { from = "ECSS-X-ST-10C" }),
                await empty.CallAsync("standardssage_checklist", new { standard }),
                await empty.CallAsync("standardssage_verify", new { standard, items = Array.Empty<object>() }),
                await this.server.CallAsync("standardssage_search", new { text = "gizmo", edition = "ecss-1999-01-01" }),
            };

            Assert.Multiple(() =>
            {
                Assert.That(calls.Select(call => call.IsError), Has.All.True);
                Assert.That(calls.Select(call => call.Text), Has.All.Contains("standardssage_install").And.All.Contains("https://ecss.nl/earm/"));
            });
        }

        [Test]
        public async Task An_edition_that_is_offered_can_be_installed_without_a_file()
        {
            const string Export = "EARM_ECSS_export(DOORS-v1.1_2Jan2031).xlsx";
            using var site = new FakeSite();
            site.List(Export).Publish(Export, new FileInfo(this.workbook));
            await using var fresh = await InMemoryServer.StartAsync(this.workspace.CreateSubdirectory("fresh"), configure: site.Register);

            var before = (await fresh.AskAsync("standardssage_editions", new { })).GetProperty("bodies")[0];
            var refused = await fresh.CallAsync("standardssage_install", new { acceptLicence = false, edition = Edition });
            var asked = site.Requests.Count;
            var installed = await fresh.AskAsync("standardssage_install", new { acceptLicence = true, file = " ", edition = Edition });
            var after = (await fresh.AskAsync("standardssage_editions", new { })).GetProperty("bodies")[0];

            Assert.Multiple(() =>
            {
                Assert.That((before.GetProperty("body").GetString(), before.GetProperty("newer").GetString()), Is.EqualTo(("ecss", Edition)));
                Assert.That(before.GetProperty("offered")[0].GetProperty("fileName").GetString(), Is.EqualTo(Export));
                Assert.That(before.GetProperty("warnings").GetArrayLength(), Is.Zero);
                Assert.That((refused.IsError, asked), Is.EqualTo((true, 1)), "only the page was asked for");
                Assert.That(refused.Text, Does.Contain("licence"));
                Assert.That(installed.GetProperty("edition").GetProperty("source").GetProperty("verified").GetBoolean(), Is.False);
                Assert.That(after.GetProperty("newer").ValueKind, Is.EqualTo(JsonValueKind.Null));
                Assert.That(after.GetProperty("default").GetString(), Is.EqualTo(Edition));
            });
        }

        [Test]
        public async Task A_download_that_fails_is_an_error_that_gives_another_way()
        {
            using var site = new FakeSite();
            await using var fresh = await InMemoryServer.StartAsync(this.workspace.CreateSubdirectory("offline"), configure: site.Register);

            var known = await fresh.CallAsync("standardssage_install", new { acceptLicence = true });
            var offered = (await fresh.AskAsync("standardssage_editions", new { })).GetProperty("bodies")[0];

            Assert.Multiple(() =>
            {
                Assert.That(known.IsError, Is.True);
                Assert.That(known.Text, Does.Contain("404").And.Contain("https://ecss.nl/earm/"));
                Assert.That(offered.GetProperty("warnings")[0].GetString(), Does.Contain("there can be newer ones"));
            });
        }

        [Test]
        public async Task An_install_needs_the_licence_a_full_path_and_an_edition()
        {
            var calls = new[]
            {
                await this.server.CallAsync("standardssage_install", new { file = this.workbook, acceptLicence = false, edition = Edition }),
                await this.server.CallAsync("standardssage_install", new { file = "export.xlsx", acceptLicence = true }),
                await this.server.CallAsync("standardssage_install", new { file = this.workbook, acceptLicence = true, edition = "today" }),
                await this.server.CallAsync("standardssage_install", new { file = this.workbook + "x", acceptLicence = true, edition = Edition }),
            };

            Assert.Multiple(() =>
            {
                Assert.That(calls.Select(call => call.IsError), Has.All.True);
                Assert.That(calls[0].Text, Does.Contain("licence"));
                Assert.That(calls[1].Text, Does.Contain("not a full path"));
                Assert.That(calls[2].Text, Does.Contain("today").And.Not.Contain("Parameter"));
                Assert.That(calls[3].Text, Does.Contain("export.xlsxx"));
            });
        }

        [Test]
        public async Task An_install_reports_progress_and_can_leave_the_default_alone()
        {
            const string other = "ecss-2032-01-02";
            var reported = new ConcurrentQueue<float>();
            await using var second = await InMemoryServer.StartAsync(this.workspace.CreateSubdirectory("second"));
            await second.AskAsync("standardssage_install", new { file = this.workbook, acceptLicence = true, edition = Edition });

            // For the whole connection: the client can handle the last notification after the answer.
            await using var listening = second.Client.RegisterNotificationHandler(
                NotificationMethods.ProgressNotification,
                (notification, _) =>
                {
                    reported.Enqueue(notification.Params!["progress"]!.GetValue<float>());

                    return ValueTask.CompletedTask;
                });

            var (isError, text) = await second.CallAsync(
                "standardssage_install",
                new { file = this.workbook, acceptLicence = true, edition = other, makeDefault = false },
                new Progress<ProgressNotificationValue>());
            var answer = JsonDocument.Parse(text).RootElement;

            Assert.Multiple(() =>
            {
                Assert.That(isError, Is.False);
                Assert.That(answer.GetProperty("edition").GetProperty("edition").GetString(), Is.EqualTo(other));
                Assert.That(answer.GetProperty("isDefault").GetBoolean(), Is.False);
            });
            Assert.That(() => reported, Is.EquivalentTo(new[] { 0f, 1f, 2f, 3f, 4f }).After(10).Seconds.PollEvery(20).MilliSeconds);
        }

        [Test]
        public async Task An_address_gives_what_it_names()
        {
            var lookup = await this.server.AskAsync("standardssage_lookup", new { standard = "ECSS-X-ST-10", number = "5.1a" });
            var address = lookup.GetProperty("value").GetProperty("address").GetString()!;
            var resolved = await this.server.AskAsync("standardssage_resolve", new { address });
            var table = await this.server.AskAsync("standardssage_resolve", new { address = address.Replace("/req/5.1a", "/table/5-1", StringComparison.Ordinal), row = 2 });

            Assert.Multiple(() =>
            {
                Assert.That(resolved.GetProperty("value").GetProperty("requirement").GetRawText(), Is.EqualTo(lookup.GetProperty("value").GetRawText()));
                Assert.That(table.GetProperty("unavailable").GetString(), Does.Contain("import-word"), "no Word file is imported");
            });
        }

        [Test]
        public async Task A_term_is_asked_for_with_its_standard()
        {
            var every = await this.server.AskAsync("standardssage_term", new { term = "gizmo" });
            var one = await this.server.AskAsync("standardssage_term", new { term = "gizmo", standard = "ECSS-X-ST-10", issue = "C", revision = 0, edition = Edition });
            var none = await this.server.AskAsync("standardssage_term", new { term = "gizmo", standard = "ECSS-X-ST-99" });

            Assert.Multiple(() =>
            {
                Assert.That(every.GetProperty("unavailable").GetString(), Does.Contain("import-word"), "no Word file is imported");
                Assert.That(one.GetProperty("unavailable").GetString(), Does.Contain("this standard"));
                Assert.That(none.GetProperty("miss").GetProperty("reason").GetString(), Is.EqualTo("standard"));
            });
        }

        [Test]
        public async Task The_meaning_of_a_term_is_that_of_the_issue_and_the_revision_asked_for()
        {
            var folder = this.workspace.CreateSubdirectory("terms");
            await using var own = await InMemoryServer.StartAsync(folder);
            await own.AskAsync("standardssage_install", new { file = this.workbook, acceptLicence = true, edition = Edition });
            await using var provider = new ServiceCollection().AddSageKnowledge(options => options.RepositoryRoot = folder).BuildServiceProvider();
            var edition = EditionId.Parse(Edition);

            foreach (var (standard, meaning) in new[] { (Standard, "blue thing"), ("ECSS-X-ST-10C", "red thing") })
            {
                var word = provider.GetRequiredService<ISageLayout>().Word(edition, StandardDesignation.Parse(standard));
                word.Create();
                new SyntheticWord()
                    .Paragraph("heading 1", "Terms").Paragraph("heading 2", "Terms of this standard")
                    .Paragraph("Definition1", "gizmo").Paragraph("paragraph", meaning)
                    .Save(Path.Combine(word.FullName, "a.docx"));
            }

            await provider.GetRequiredService<ISageBuilder>().BuildAsync(edition);

            var active = await own.AskAsync("standardssage_term", new { term = "gizmo", standard = "ECSS-X-ST-10" });
            var old = await own.AskAsync("standardssage_term", new { term = "gizmo", standard = "ECSS-X-ST-10", issue = "C", revision = 0, edition = Edition });

            Assert.That(
                new[] { active, old }.Select(answer => answer.GetProperty("value").GetProperty("definitions")[0])
                    .Select(each => (each.GetProperty("citation").GetString(), each.GetProperty("text").GetString())),
                Is.EqualTo(new[] { ("ECSS-X-ST-10C Rev.1, definition 1.1.1", "blue thing"), ("ECSS-X-ST-10C, definition 1.1.1", "red thing") }));
        }

        [Test]
        public async Task A_wrong_argument_is_explained()
        {
            var calls = new[]
            {
                await this.server.CallAsync("standardssage_search", new { text = "gizmo", limit = 1000 }),
                await this.server.CallAsync("standardssage_search", new { text = "gizmo", kind = "wish" }),
                await this.server.CallAsync(
                    "standardssage_verify",
                    new { standard = "ECSS-X-ST-10", items = new[] { new { requirement = "5.1a", verdict = "fine", quote = "x" } } }),
                await this.server.CallAsync("standardssage_lookup", new { standard = "ECSS-X-ST-10" }),
                await this.server.CallAsync("standardssage_lookup", new { standard = " ", number = "5.1a" }),
                await this.server.CallAsync("standardssage_resolve", new { address = "standardssage://ecss-2026-02-03/ECSS-X-ST-10C", row = 0 }),
            };

            Assert.Multiple(() =>
            {
                Assert.That(calls.Select(call => call.IsError), Has.All.True);
                Assert.That(calls.Select(call => call.Text), Has.None.Contains("An error occurred invoking"));
                Assert.That(calls[0].Text, Does.Contain("50"));
                Assert.That(calls[3].Text, Does.Contain("number"));
            });
        }

        [Test]
        public async Task A_refusal_is_logged_as_one_and_a_damaged_file_as_a_failure()
        {
            var home = this.workspace.CreateSubdirectory("damaged");
            var knowledge = home.CreateSubdirectory("knowledge");
            await File.WriteAllTextAsync(Path.Combine(knowledge.FullName, "editions.json"), "{");
            using var recorded = new RecordedLog();
            await using var damaged = await InMemoryServer.StartAsync(home, recorded);

            var failure = await damaged.CallAsync("standardssage_status", new { });
            await this.server.CallAsync("standardssage_search", new { text = "gizmo", edition = "ecss-1999-01-01" });

            Assert.Multiple(() =>
            {
                Assert.That(failure.IsError, Is.True);
                Assert.That(failure.Text, Does.Contain("editions.json"));
                Assert.That(recorded.Lines.Select(line => line.Level).Max(), Is.EqualTo(LogLevel.Warning));
                Assert.That(this.log.Lines.Select(line => line.Level).Max(), Is.EqualTo(LogLevel.Information));
            });
        }

        [Test]
        public async Task The_review_prompt_holds_what_was_asked_and_refuses_without_a_standard()
        {
            var prompt = await this.server.Client.GetPromptAsync(
                "conformance-review",
                new Dictionary<string, object?> { ["standard"] = "ECSS-X-ST-10", ["clauses"] = "5.1, A", ["subject"] = "plan.docx" });
            var text = ((TextContentBlock)prompt.Messages.Single().Content).Text;

            Assert.Multiple(() =>
            {
                Assert.That(text, Does.Contain("ECSS-X-ST-10: plan.docx").And.Contain("5.1, A").And.Contain("nextCursor"));
                Assert.That(
                    async () => await this.server.Client.GetPromptAsync("conformance-review"),
                    Throws.InstanceOf<McpException>().With.Message.Contains("standard"));
            });
        }

        private static List<string?> Hits(JsonElement answer) =>
            [.. answer.GetProperty("value").GetProperty("hits").EnumerateArray().Select(hit => hit.GetProperty("number").GetString())];

        private static List<string?> Numbers(JsonElement page) =>
            [.. page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("number").GetString())];

        private sealed class RecordedLog : ILoggerProvider, ILogger
        {
            public ConcurrentQueue<(LogLevel Level, string Message)> Lines { get; } = [];

            public ILogger CreateLogger(string categoryName) => this;

            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                this.Lines.Enqueue((logLevel, formatter(state, exception)));

            public void Dispose()
            {
                // There is nothing to release.
            }
        }
    }
}
