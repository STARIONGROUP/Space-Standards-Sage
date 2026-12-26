// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Commands
{
    using System;
    using System.CommandLine;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;

    using Spectre.Console;

    using StandardsSage.Knowledge.Query;

    /// <summary>
    /// A command that asks one question and prints the answer.
    /// </summary>
    /// <typeparam name="T">The type of the answer.</typeparam>
    internal sealed class QueryVerb<T> : SageCommand
        where T : class
    {
        /// <summary>Asks the question.</summary>
        private readonly Func<ISageQuery, ParseResult, QueryResult<T>> ask;

        /// <summary>Initializes a new instance of the <see cref="QueryVerb{T}"/> class.</summary>
        /// <param name="name">The name.</param>
        /// <param name="description">What it answers.</param>
        /// <param name="ask">Asks the question.</param>
        /// <param name="options">The options the question takes.</param>
        public QueryVerb(string name, string description, Func<ISageQuery, ParseResult, QueryResult<T>> ask, params Option[] options)
            : base(name, description)
        {
            this.ask = ask;

            foreach (var option in options)
            {
                this.Options.Add(option);
            }

            this.Options.Add(JsonOutput.CreateOption());
        }

        /// <summary>Asks the question, and writes the answer or why there is none.</summary>
        /// <param name="services">The services, made for this run.</param>
        /// <param name="parseResult">The command line.</param>
        /// <param name="cancellationToken">Cancels the run.</param>
        /// <returns>0, or 1 when there is no answer.</returns>
        protected override async Task<int> RunAsync(
            IServiceProvider services, ParseResult parseResult, CancellationToken cancellationToken)
        {
            var result = this.ask(services.GetRequiredService<ISageQuery>(), parseResult);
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
