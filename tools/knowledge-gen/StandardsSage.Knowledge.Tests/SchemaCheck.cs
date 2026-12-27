// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Layout;

    /// <summary>
    /// Checks a file against a schema under <c>knowledge/</c>. It knows the keywords those schemas use, and
    /// fails on any other, so a schema cannot ask for something that is not checked.
    /// </summary>
    internal static class SchemaCheck
    {
        private static readonly string[] Annotations = ["$schema", "$id", "$defs", "title", "description"];

        /// <summary>Asserts that a file matches a schema.</summary>
        /// <param name="schema">The name of the schema.</param>
        /// <param name="file">The file.</param>
        public static void Matches(string schema, FileInfo file)
        {
            using var rules = Load(schema);
            using var content = JsonDocument.Parse(File.ReadAllText(file.FullName));

            Assert.That(Problems(rules.RootElement, rules.RootElement, content.RootElement, "$"), Is.Empty, file.FullName);
        }

        /// <summary>The values a schema allows for a property, or for the items of one that is a list.</summary>
        /// <param name="schema">The name of the schema.</param>
        /// <param name="definition">The definition the property is in.</param>
        /// <param name="property">The property.</param>
        /// <returns>The values.</returns>
        public static IReadOnlyList<string?> Enumeration(string schema, string definition, string property)
        {
            using var rules = Load(schema);
            var rule = Property(rules, definition, property);

            return [.. (rule.TryGetProperty("items", out var items) ? items : rule).GetProperty("enum").EnumerateArray().Select(value => value.GetString())];
        }

        /// <summary>The properties a schema allows in a property that is an object.</summary>
        /// <param name="schema">The name of the schema.</param>
        /// <param name="definition">The definition the property is in.</param>
        /// <param name="property">The property.</param>
        /// <returns>The names.</returns>
        public static IReadOnlyList<string> Keys(string schema, string definition, string property)
        {
            using var rules = Load(schema);

            return [.. Property(rules, definition, property).GetProperty("properties").EnumerateObject().Select(key => key.Name)];
        }

        private static JsonDocument Load(string schema) =>
            JsonDocument.Parse(File.ReadAllText(Path.Combine(SageLayout.FindCheckout()!.FullName, SageLayout.KnowledgeFolder, schema)));

        private static JsonElement Property(JsonDocument rules, string definition, string property) =>
            rules.RootElement.GetProperty("$defs").GetProperty(definition).GetProperty("properties").GetProperty(property);

        private static IEnumerable<string> Problems(JsonElement root, JsonElement rules, JsonElement value, string path)
        {
            foreach (var rule in rules.EnumerateObject().Where(rule => !Annotations.Contains(rule.Name)))
            {
                switch (rule.Name)
                {
                    case "$ref":
                        var target = root.GetProperty("$defs").GetProperty(rule.Value.GetString()!.Split('/')[^1]);

                        foreach (var problem in Problems(root, target, value, path))
                        {
                            yield return problem;
                        }

                        break;
                    case "type" when !Types(rule.Value).Contains(TypeOf(value)):
                        yield return $"{path} is {TypeOf(value)}";
                        break;
                    case "enum" when !rule.Value.EnumerateArray().Any(allowed => JsonElement.DeepEquals(allowed, value)):
                        yield return $"{path} is {value}";
                        break;
                    case "pattern" when value.ValueKind == JsonValueKind.String && !Regex.IsMatch(value.GetString()!, rule.Value.GetString()!):
                        yield return $"{path} is '{value}'";
                        break;
                    case "minimum" when value.ValueKind == JsonValueKind.Number && value.GetInt64() < rule.Value.GetInt64():
                        yield return $"{path} is {value}";
                        break;
                    case "required":
                        foreach (var missing in rule.Value.EnumerateArray().Where(key => !value.TryGetProperty(key.GetString()!, out _)))
                        {
                            yield return $"{path} has no {missing}";
                        }

                        break;
                    case "properties":
                        foreach (var property in value.EnumerateObject())
                        {
                            if (!rule.Value.TryGetProperty(property.Name, out var inner))
                            {
                                yield return $"{path} has {property.Name}";
                                continue;
                            }

                            foreach (var problem in Problems(root, inner, property.Value, $"{path}.{property.Name}"))
                            {
                                yield return problem;
                            }
                        }

                        break;
                    case "items":
                        foreach (var problem in value.EnumerateArray().SelectMany((item, index) => Problems(root, rule.Value, item, $"{path}[{index}]")))
                        {
                            yield return problem;
                        }

                        break;
                    case "type" or "enum" or "pattern" or "minimum":
                        break;
                    case "additionalProperties" when rule.Value.ValueKind == JsonValueKind.False:
                        break;
                    default:
                        yield return $"the schema uses {rule.Name}, which is not checked";
                        break;
                }
            }
        }

        private static IEnumerable<string?> Types(JsonElement type) =>
            type.ValueKind == JsonValueKind.Array ? type.EnumerateArray().Select(name => name.GetString()) : [type.GetString()];

        private static string TypeOf(JsonElement value) => value.ValueKind switch
        {
            JsonValueKind.Number => "integer",
            JsonValueKind.True or JsonValueKind.False => "boolean",
            _ => value.ValueKind.ToString().ToLowerInvariant(),
        };
    }
}
