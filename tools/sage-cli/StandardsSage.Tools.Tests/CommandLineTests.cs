// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Tests
{
    using System;
    using System.CommandLine;
    using System.IO;
    using System.Linq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Tools;
    using StandardsSage.Tools.Commands;

    /// <summary>
    /// Tests what the command line takes, against the commands the tool really has.
    /// </summary>
    [TestFixture]
    public class CommandLineTests
    {
        private RootCommand root = null!;

        [SetUp]
        public void SetUp() => this.root = Program.BuildRootCommand();

        [Test]
        public void Every_command_is_there_and_does_something()
        {
            var query = this.root.Subcommands.Single(command => command.Name == "query");

            Assert.Multiple(() =>
            {
                Assert.That(
                    this.root.Subcommands.Select(command => command.Name),
                    Is.EquivalentTo(new[] { "install", "fetch", "import", "import-word", "generate", "list", "discover", "check", "use", "remove", "query", "serve" }));
                Assert.That(
                    query.Subcommands.Select(command => command.Name),
                    Is.EquivalentTo(new[] { "standards", "standard", "requirement", "definition", "search", "find", "checklist", "verify", "compare", "resolve" }));
                Assert.That(
                    this.root.Subcommands.Where(command => command != query).Concat(query.Subcommands).Select(command => command.Action),
                    Has.All.Not.Null);
                Assert.That(query.Subcommands.Select(command => command.Options.Select(option => option.Name)), Has.All.Contains("--json"));
            });
        }

        [TestCase("install --file a.xlsx --accept-licence --edition ecss-2026-02-03 --keep-default")]
        [TestCase("install --accept-licence")]
        [TestCase("fetch --accept-licence --edition ecss-2026-02-03")]
        [TestCase("discover --json")]
        [TestCase("check --json")]
        [TestCase("import --file a.xlsx --accept-licence --edition ecss-2026-02-03")]
        [TestCase("import-word --file a.zip --accept-licence --edition ecss-2026-02-03")]
        [TestCase("generate")]
        [TestCase("generate search-index --edition ecss-2026-02-03")]
        [TestCase("list --json")]
        [TestCase("use --edition ecss-2026-02-03")]
        [TestCase("remove --edition ecss-2026-02-03 --force")]
        [TestCase("serve")]
        [TestCase("query standards")]
        [TestCase("query standards --branch E --discipline E-10 --status superseded")]
        [TestCase("query standard --standard ECSS-X-ST-10 --issue C --revision 1")]
        [TestCase("query requirement --standard ECSS-X-ST-10 --number 5.1a")]
        [TestCase("query search --text gizmo --kind means-of-compliance --status any --limit 50")]
        [TestCase("query find --topic gizmo --branch E --discipline E-10 --limit 50 --edition ecss-2026-02-03")]
        [TestCase("query compare --from ECSS-X-ST-10C --to ECSS-X-ST-10C-Rev.1 --cursor 2-abc --limit 200 --edition ecss-2026-02-03")]
        [TestCase("query compare --from ECSS-X-ST-10 --from-edition ecss-2025-11-01")]
        [TestCase("query compare --from-edition ecss-2025-11-01 --edition ecss-2026-02-03")]
        [TestCase("query checklist --standard ECSS-X-ST-10 --clause 5.1 --clause A --kind requirement --kind definition")]
        [TestCase("query verify --standard ECSS-X-ST-10 --review review.json")]
        [TestCase("query resolve --address standardssage://ecss-2026-02-03/ECSS-X-ST-10C")]
        public void A_command_takes_its_options_and_the_global_ones(string line)
        {
            var parsed = this.root.Parse($"{line} --repository-root . --log-level Debug --no-logo");

            Assert.Multiple(() =>
            {
                Assert.That(parsed.Errors, Is.Empty);
                Assert.That(parsed.GetValue(GlobalOptions.RepositoryRoot), Is.Not.Null);
                Assert.That(parsed.GetValue(GlobalOptions.NoLogo), Is.True);
            });
        }

        [Test]
        public void The_commands_the_skills_give_are_commands_there_are()
        {
            var checkout = SageLayout.FindCheckout()!.FullName;
            var lines = Directory.GetFiles(Path.Combine(checkout, "skills"), "SKILL.md", SearchOption.AllDirectories)
                .SelectMany(File.ReadAllLines)
                .Where(line => line.StartsWith("dotnet run ", StringComparison.Ordinal))
                .ToList();

            Assert.That(lines, Is.Not.Empty);
            Assert.Multiple(() =>
            {
                foreach (var line in lines)
                {
                    var parts = line.Split(" -- ");
                    var words = parts[0].Split(' ');

                    Assert.That(Path.Combine(checkout, words[Array.IndexOf(words, "--project") + 1]), Does.Exist, line);
                    Assert.That(this.root.Parse(parts[1]).Errors, Is.Empty, line);
                }
            });
        }

        [TestCase("import --accept-licence", "--file")]
        [TestCase("import-word --accept-licence", "--file")]
        [TestCase("use", "--edition")]
        [TestCase("remove", "--edition")]
        [TestCase("use --edition yesterday", "'yesterday' is not an edition")]
        [TestCase("query requirement --standard ECSS-X-ST-10", "--number")]
        [TestCase("query search --text gizmo --limit 0", "--limit is from 1 to 50")]
        [TestCase("query search --text gizmo --limit 51", "--limit is from 1 to 50")]
        [TestCase("query find --branch E", "--topic")]
        [TestCase("query find --topic gizmo --limit 51", "--limit is from 1 to 50")]
        [TestCase("query compare --to ECSS-X-ST-10C", "Give --from")]
        [TestCase("query compare --from-edition ecss-2025-11-01 --to ECSS-X-ST-10C", "need --from")]
        [TestCase("query compare --from-edition ecss-2025-11-01 --cursor 1-abc", "need --from")]
        [TestCase("query compare --from ECSS-X-ST-10C --limit 201", "--limit is from 1 to 200")]
        [TestCase("query checklist --standard ECSS-X-ST-10 --limit 201", "--limit is from 1 to 200")]
        [TestCase("query search --text gizmo --kind wish", "'wish' is none of requirement, recommendation")]
        public void A_mistake_is_named(string line, string expected)
        {
            Assert.That(this.root.Parse(line).Errors.Select(error => error.Message), Has.Some.Contains(expected));
        }
    }
}
