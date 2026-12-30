// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Mcp.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Serialization.Metadata;
    using System.Text.RegularExpressions;

    using Microsoft.Extensions.DependencyInjection;

    using ModelContextProtocol.Server;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Query;

    /// <summary>
    /// Tests that the plugin and its skills agree with the server: a skill that names a tool or an argument there
    /// is not sends the model after nothing.
    /// </summary>
    [TestFixture]
    public partial class PluginTests
    {
        private static readonly DirectoryInfo Root = SageLayout.FindCheckout()!;

        /// <summary>
        /// Words the skills write as code that are no name in the server: the methods of SysML v2 and the command line.
        /// </summary>
        private static readonly string[] OtherWords = ["inspect", "analyze", "demo", "test", "standards-sage", "list"];

        /// <summary>The arguments of each tool, with those of the objects it takes.</summary>
        private Dictionary<string, HashSet<string>> tools = null!;

        /// <summary>The names of every argument and of every property of an answer.</summary>
        private HashSet<string> names = null!;

        public static IEnumerable<string> Skills => new DirectoryInfo(Path.Combine(Root.FullName, "skills")).GetDirectories().Select(folder => folder.Name).Order();

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSageMcp();
            using var provider = services.BuildServiceProvider();
            var registered = provider.GetServices<McpServerTool>().Select(tool => tool.ProtocolTool).ToList();

            this.tools = registered.ToDictionary(tool => tool.Name, tool => PropertyNames(tool.InputSchema).ToHashSet());
            this.names = [.. this.tools.Values.SelectMany(arguments => arguments)];

            foreach (var answer in new[]
            {
                typeof(StatusAnswer), typeof(QueryResult<StandardAnswer>), typeof(QueryResult<RequirementAnswer>),
                typeof(QueryResult<DefinitionsAnswer>), typeof(QueryResult<SearchAnswer>), typeof(QueryResult<TopicAnswer>), typeof(QueryResult<ChecklistAnswer>),
                typeof(QueryResult<ReviewCheck>), typeof(IReadOnlyList<ReviewItem>), typeof(QueryResult<ComparisonAnswer>),
                typeof(QueryResult<EditionComparison>), typeof(EditionsAnswer),
            })
            {
                this.AddProperties(answer, []);
            }
        }

        [Test]
        public void The_skills_are_there()
        {
            Assert.That(Skills, Is.EqualTo(new[] { "conformance-review", "edition-management", "requirement-lookup" }));
        }

        [TestCase("conformance-review", "standard", "lookup", "term", "search", "find", "resolve", "checklist", "verify")]
        [TestCase("edition-management", "status", "editions", "install", "use", "remove", "compare")]
        [TestCase("requirement-lookup", "lookup", "term", "search", "find", "resolve", "standard", "checklist", "compare")]
        public void A_skill_names_the_tools_its_procedure_needs(string skill, params string[] expected)
        {
            Assert.That(
                ToolName().Matches(Read(skill)).Select(match => match.Value).Distinct(),
                Is.EquivalentTo(expected.Select(tool => $"standardssage_{tool}")));
        }

        [Test]
        public void The_skills_together_name_every_tool_there_is()
        {
            var named = Skills.SelectMany(skill => ToolName().Matches(Read(skill)).Select(match => match.Value)).Distinct();

            Assert.That(named, Is.EquivalentTo(this.tools.Keys));
        }

        [TestCaseSource(nameof(Skills))]
        public void A_skill_names_only_arguments_and_properties_there_are(string skill)
        {
            var known = this.names.Concat(Verdicts()).Concat(Written<RequirementDifference>()).Concat(Written<RequirementPairing>()).Concat(Skills).Concat(OtherWords);
            var named = CodeIn(Read(skill)).Where(word => Name().IsMatch(word)).Distinct();

            Assert.That(named, Is.SubsetOf(known));
        }

        [TestCaseSource(nameof(Skills))]
        public void A_skill_gives_a_tool_only_arguments_it_takes(string skill)
        {
            var text = Read(skill);
            var rows = text.Split('\n')
                .Where(line => line.StartsWith("| ", StringComparison.Ordinal) && line.Contains("`standardssage_", StringComparison.Ordinal))
                .Select(line => line.Split('|'))
                .Select(cells => (Tool: CodeIn(cells[2]).Single(), Arguments: CodeIn(cells[3])));
            var calls = Call().Matches(text)
                .Select(match => (Tool: match.Groups[1].Value, Arguments: CodeIn(match.Groups[2].Value)));
            var given = rows.Concat(calls).Where(use => use.Arguments.Count > 0).ToList();

            Assert.That(given, Is.Not.Empty);
            Assert.Multiple(() =>
            {
                foreach (var (tool, arguments) in given)
                {
                    Assert.That(arguments, Is.SubsetOf(this.tools[tool]), tool);
                }
            });
        }

        [TestCaseSource(nameof(Skills))]
        public void A_skill_has_its_own_name_and_a_description_a_client_reads_whole(string skill)
        {
            var header = Read(skill).Split("---")[1];

            Assert.Multiple(() =>
            {
                Assert.That(header, Does.Contain($"\nname: {skill}\n"));
                Assert.That(Description().Match(header).Groups[1].Value, Has.Length.InRange(100, 1024));
            });
        }

        [Test]
        public void The_review_skill_gives_exactly_the_verdicts_there_are()
        {
            var given = VerdictRow().Matches(Read("conformance-review")).Select(match => match.Groups[1].Value);

            Assert.That(given, Is.EquivalentTo(Verdicts()));
        }

        [Test]
        public void The_plugin_starts_the_server_of_this_checkout()
        {
            using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root.FullName, ".claude-plugin", "plugin.json")));
            var server = manifest.RootElement.GetProperty("mcpServers").GetProperty(ServiceCollectionExtensions.ServerName);
            var arguments = server.GetProperty("args").EnumerateArray().Select(argument => argument.GetString()!).ToList();
            var artifacts = arguments[arguments.IndexOf("--artifacts-path") + 1];
            var project = arguments[arguments.IndexOf("--project") + 1].Replace("${CLAUDE_PLUGIN_ROOT}", Root.FullName, StringComparison.Ordinal);

            Assert.Multiple(() =>
            {
                Assert.That(manifest.RootElement.GetProperty("name").GetString(), Is.EqualTo(ServiceCollectionExtensions.ServerName));
                Assert.That(new DirectoryInfo(project).GetFiles("*.csproj"), Has.Length.EqualTo(1));
                Assert.That(server.GetProperty("command").GetString(), Is.EqualTo("dotnet"));
                Assert.That(arguments[0], Is.EqualTo("run"));
                Assert.That(arguments, Does.Contain("-p:UseAppHost=false"), "a machine can refuse to start an unsigned program");
                Assert.That(arguments.TakeLast(2), Is.EqualTo(new[] { "--", "serve" }));
                Assert.That(artifacts, Does.StartWith("${CLAUDE_PLUGIN_ROOT}/artifacts/"));
                Assert.That(File.ReadAllLines(Path.Combine(Root.FullName, ".gitignore")), Does.Contain("/artifacts/"));
            });
        }

        private static string Read(string skill) =>
            File.ReadAllText(Path.Combine(Root.FullName, "skills", skill, "SKILL.md")).ReplaceLineEndings("\n");

        private static List<string> CodeIn(string text) => [.. Code().Matches(text).Select(match => match.Groups[1].Value)];

        private static List<string> Verdicts() => Written<ReviewVerdict>();

        private static List<string> Written<T>()
            where T : struct, Enum => [.. Enum.GetValues<T>().Select(value => JsonSerializer.Serialize(value, typeof(T), QueryJsonContext.Readable).Trim('"'))];

        private static IEnumerable<string> PropertyNames(JsonElement schema)
        {
            if (schema.TryGetProperty("properties", out var properties))
            {
                foreach (var property in properties.EnumerateObject())
                {
                    yield return property.Name;

                    foreach (var name in PropertyNames(property.Value))
                    {
                        yield return name;
                    }
                }
            }

            if (schema.TryGetProperty("items", out var items))
            {
                foreach (var name in PropertyNames(items))
                {
                    yield return name;
                }
            }
        }

        [GeneratedRegex("standardssage_[a-z]+")]
        private static partial Regex ToolName();

        [GeneratedRegex("`([^`\n]+)`")]
        private static partial Regex Code();

        /// <summary>A sentence that tells to call a tool, up to its full stop.</summary>
        [GeneratedRegex("[Cc]all `(standardssage_[a-z]+)`([^.]*)\\.")]
        private static partial Regex Call();

        [GeneratedRegex("^[a-z][A-Za-z-]*$")]
        private static partial Regex Name();

        [GeneratedRegex(@"^\| `([a-z-]+)` \|", RegexOptions.Multiline)]
        private static partial Regex VerdictRow();

        [GeneratedRegex("description: \"(.+)\"")]
        private static partial Regex Description();

        private void AddProperties(Type type, HashSet<Type> seen)
        {
            if (!seen.Add(type) || QueryJsonContext.Readable.GetTypeInfo(type) is not { } contract)
            {
                return;
            }

            if (contract.Kind == JsonTypeInfoKind.Enumerable)
            {
                this.AddProperties(contract.ElementType!, seen);
            }

            foreach (var property in contract.Properties)
            {
                this.names.Add(property.Name);
                this.AddProperties(property.PropertyType, seen);
            }
        }
    }
}
