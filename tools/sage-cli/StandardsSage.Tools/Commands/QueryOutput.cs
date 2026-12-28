// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Commands
{
    using System;
    using System.CommandLine;
    using System.Threading.Tasks;

    using Spectre.Console;

    using StandardsSage.Knowledge.Query;

    /// <summary>
    /// Writes the answer to a question.
    /// </summary>
    internal static class QueryOutput
    {
        /// <summary>Writes the answer or why there is none.</summary>
        /// <typeparam name="T">The type of the answer.</typeparam>
        /// <param name="result">The answer.</param>
        /// <param name="parseResult">The command line, which says whether to write JSON.</param>
        /// <returns>The exit code: 0, or 1 when there is no answer.</returns>
        public static async Task<int> WriteAsync<T>(QueryResult<T> result, ParseResult parseResult)
            where T : class
        {
            ArgumentNullException.ThrowIfNull(result);

            var exitCode = result.Value is null ? 1 : 0;

            if (JsonOutput.IsRequested(parseResult))
            {
                await JsonOutput.WriteAsync(JsonOutput.Node(result));

                return exitCode;
            }

            if (result.Value is not null)
            {
                await JsonOutput.WriteIndentedAsync(JsonOutput.Node(result)["value"]!);
            }

            if ((result.Miss?.Message ?? result.Unavailable) is { } reason)
            {
                AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(reason)}[/]");
            }

            if (result.Miss is { Suggestions.Count: > 0 } miss)
            {
                AnsiConsole.MarkupLine($"Suggestions: {Markup.Escape(string.Join(", ", miss.Suggestions))}");
            }

            if (result.Grounding is { } grounding)
            {
                AnsiConsole.MarkupLine($"[grey]From {Markup.Escape(grounding.Source)}, edition {Markup.Escape(grounding.Edition)}.[/]");
            }

            return exitCode;
        }
    }
}
