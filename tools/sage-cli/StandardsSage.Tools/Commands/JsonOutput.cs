// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Commands
{
    using System;
    using System.CommandLine;
    using System.Linq;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Text.Json.Serialization.Metadata;
    using System.Threading.Tasks;

    using Spectre.Console;

    using StandardsSage.Knowledge.Query;

    /// <summary>
    /// The output for scripts and editors: one line of JSON on standard output, and nothing else there.
    /// </summary>
    public static class JsonOutput
    {
        /// <summary>The name of the option.</summary>
        public const string OptionName = "--json";

        /// <summary>
        /// For one line. Everything outside ASCII is escaped, since a shell can read the output in another
        /// encoding, and Windows then makes a plain quotation mark of a curly one, which breaks the JSON.
        /// </summary>
        private static readonly JsonSerializerOptions Compact = new() { Encoder = JavaScriptEncoder.Default };

        /// <summary>For a person.</summary>
        private static readonly JsonSerializerOptions Indented = new()
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            WriteIndented = true,
        };

        /// <summary>Makes the option.</summary>
        /// <returns>The option.</returns>
        public static Option<bool> CreateOption() => new(OptionName)
        {
            Description = "Print the result as one line of JSON, for scripts and editors.",
        };

        /// <summary>Whether the command that was typed has the option, and it is set.</summary>
        /// <param name="parseResult">The command line.</param>
        /// <returns><c>true</c> when JSON is asked for.</returns>
        public static bool IsRequested(ParseResult parseResult)
        {
            ArgumentNullException.ThrowIfNull(parseResult);

            return parseResult.CommandResult.Command.Options
                .OfType<Option<bool>>()
                .Any(option => option.Name == OptionName && parseResult.GetValue(option));
        }

        /// <summary>Turns an answer into JSON, by the contract the MCP server uses too.</summary>
        /// <typeparam name="T">The type of the answer.</typeparam>
        /// <param name="answer">The answer.</param>
        /// <returns>The JSON.</returns>
        public static JsonNode Node<T>(T answer) => JsonSerializer.SerializeToNode(
            answer,
            QueryJsonContext.Readable.GetTypeInfo(typeof(T)) as JsonTypeInfo<T>
                ?? throw new InvalidOperationException($"{nameof(QueryJsonContext)} does not hold {typeof(T).Name}"))!;

        /// <summary>Writes a document on one line.</summary>
        /// <param name="document">The document.</param>
        /// <returns>A task that ends when it is written.</returns>
        public static Task WriteAsync(JsonNode document) => WriteLineAsync(document, Compact);

        /// <summary>Writes a document for a person to read.</summary>
        /// <param name="document">The document.</param>
        /// <returns>A task that ends when it is written.</returns>
        public static Task WriteIndentedAsync(JsonNode document) => WriteLineAsync(document, Indented);

        /// <summary>Writes that the command failed.</summary>
        /// <param name="message">Why.</param>
        /// <returns>A task that ends when it is written.</returns>
        public static Task WriteErrorAsync(string message) => WriteAsync(new JsonObject { ["error"] = message });

        /// <summary>Writes a document as it is, without the line breaks the console adds to a long text.</summary>
        /// <param name="document">The document.</param>
        /// <param name="format">The format.</param>
        /// <returns>A task that ends when it is written.</returns>
        private static async Task WriteLineAsync(JsonNode document, JsonSerializerOptions format)
        {
            ArgumentNullException.ThrowIfNull(document);

            var output = AnsiConsole.Console.Profile.Out.Writer;

            await output.WriteLineAsync(document.ToJsonString(format));
            await output.FlushAsync();
        }
    }
}
