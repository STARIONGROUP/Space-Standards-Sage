// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Mcp.Tests
{
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;

    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Options;

    using ModelContextProtocol.Protocol;
    using ModelContextProtocol.Server;

    using NUnit.Framework;

    using StandardsSage.Mcp.Prompts;

    /// <summary>
    /// Tests what the server tells a client about itself, before any tool is called.
    /// </summary>
    [TestFixture]
    public partial class RegistrationTests
    {
        private const string LongestPrefix = "mcp__plugin_standardssage_standardssage__";

        private static readonly string[] Names =
        [
            "standardssage_status",
            "standardssage_editions",
            "standardssage_install",
            "standardssage_use",
            "standardssage_remove",
            "standardssage_standard",
            "standardssage_lookup",
            "standardssage_term",
            "standardssage_search",
            "standardssage_find",
            "standardssage_compare",
            "standardssage_resolve",
            "standardssage_checklist",
            "standardssage_verify",
        ];

        private ServiceProvider provider = null!;
        private List<Tool> tools = null!;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSageMcp();
            this.provider = services.BuildServiceProvider();
            this.tools = [.. this.provider.GetServices<McpServerTool>().Select(tool => tool.ProtocolTool)];
        }

        [OneTimeTearDown]
        public void OneTimeTearDown() => this.provider.Dispose();

        [Test]
        public void The_instructions_name_exactly_the_tools_there_are()
        {
            var instructions = this.provider.GetRequiredService<IOptions<McpServerOptions>>().Value.ServerInstructions!;

            Assert.Multiple(() =>
            {
                Assert.That(this.tools.Select(tool => tool.Name), Is.EquivalentTo(Names));
                Assert.That(Named(instructions), Is.EquivalentTo(Names));
            });
        }

        [Test]
        public void The_prompt_names_only_tools_there_are()
        {
            Assert.That(Named(ReviewPrompts.ConformanceReview("ECSS-X-ST-10")), Is.SubsetOf(Names).And.Not.Empty);
        }

        [Test]
        public void No_client_cuts_off_the_instructions_or_a_description()
        {
            Assert.Multiple(() =>
            {
                Assert.That(ServerInstructions.Text, Has.Length.LessThanOrEqualTo(ServerInstructions.MaximumLength));
                Assert.That(
                    this.tools.Select(tool => tool.Description),
                    Has.All.Length.InRange(40, ServerInstructions.MaximumLength));
            });
        }

        [Test]
        public void No_name_is_longer_than_the_strictest_client_takes()
        {
            Assert.That(this.tools.Select(tool => LongestPrefix + tool.Name), Has.All.Length.LessThanOrEqualTo(64));
        }

        [Test]
        public void Every_tool_sets_all_four_annotations_and_only_those_that_change_editions_write()
        {
            Assert.Multiple(() =>
            {
                foreach (var tool in this.tools)
                {
                    var annotations = tool.Annotations!;

                    Assert.That(
                        new[] { annotations.ReadOnlyHint, annotations.IdempotentHint, annotations.DestructiveHint, annotations.OpenWorldHint },
                        Has.All.Not.Null,
                        tool.Name);
                    Assert.That(
                        annotations.ReadOnlyHint,
                        Is.EqualTo(tool.Name is not ("standardssage_install" or "standardssage_use" or "standardssage_remove")),
                        tool.Name);
                    Assert.That(
                        annotations.OpenWorldHint, Is.EqualTo(tool.Name is "standardssage_editions" or "standardssage_install"), $"{tool.Name} and the network");
                    Assert.That(annotations.DestructiveHint, Is.EqualTo(tool.Name == "standardssage_remove"), tool.Name);
                }
            });
        }

        [Test]
        public void Every_argument_is_described_and_only_what_a_tool_needs_is_required()
        {
            var required = new Dictionary<string, string[]>
            {
                ["standardssage_status"] = [],
                ["standardssage_editions"] = [],
                ["standardssage_install"] = ["acceptLicence"],
                ["standardssage_use"] = ["edition"],
                ["standardssage_remove"] = ["edition"],
                ["standardssage_standard"] = [],
                ["standardssage_lookup"] = ["standard", "number"],
                ["standardssage_term"] = ["term"],
                ["standardssage_search"] = ["text"],
                ["standardssage_find"] = ["topic"],
                ["standardssage_compare"] = [],
                ["standardssage_resolve"] = ["address"],
                ["standardssage_checklist"] = ["standard"],
                ["standardssage_verify"] = ["standard", "items"],
            };

            Assert.Multiple(() =>
            {
                foreach (var tool in this.tools)
                {
                    var schema = tool.InputSchema;
                    var arguments = schema.TryGetProperty("properties", out var properties) ? properties.EnumerateObject().ToList() : [];

                    Assert.That(arguments.All(argument => argument.Value.TryGetProperty("description", out _)), Is.True, tool.Name);
                    Assert.That(arguments.Select(argument => argument.Name), Has.None.AnyOf("context", "cancellationToken"), tool.Name);
                    Assert.That(
                        schema.TryGetProperty("required", out var names) ? names.EnumerateArray().Select(name => name.GetString()) : [],
                        Is.EquivalentTo(required[tool.Name]),
                        tool.Name);
                }
            });
        }

        [Test]
        public void The_schema_offers_the_names_the_answers_use()
        {
            var schemas = string.Join('\n', this.tools.Select(tool => tool.InputSchema.GetRawText()));

            Assert.That(
                schemas,
                Does.Contain("\"means-of-compliance\"").And.Contain("\"superseded\"").And.Contain("\"cannot-tell\"")
                    .And.Not.Contain("MeansOfCompliance"));
        }

        [Test]
        public void The_review_is_a_prompt_that_needs_only_the_standard()
        {
            var prompt = this.provider.GetServices<McpServerPrompt>().Single().ProtocolPrompt;

            Assert.Multiple(() =>
            {
                Assert.That(prompt.Name, Is.EqualTo("conformance-review"));
                Assert.That(
                    prompt.Arguments!.Select(argument => (argument.Name, argument.Required)),
                    Is.EqualTo(new (string, bool?)[] { ("standard", true), ("clauses", false), ("subject", false) }));
            });
        }

        private static IEnumerable<string> Named(string text) =>
            ToolName().Matches(text).Select(match => match.Value).Distinct();

        [GeneratedRegex("standardssage_[a-z]+")]
        private static partial Regex ToolName();
    }
}
