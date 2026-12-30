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

    using StandardsSage.Knowledge.Editions;

    /// <summary>
    /// A command that asks the bodies which editions they offer. As JSON they all give the same answer.
    /// </summary>
    public abstract class OffersCommand : SageCommand
    {
        /// <summary>Initializes a new instance of the <see cref="OffersCommand"/> class.</summary>
        /// <param name="name">The name of the command.</param>
        /// <param name="description">What it does.</param>
        protected OffersCommand(string name, string description)
            : base(name, description)
        {
            this.Options.Add(JsonOutput.CreateOption());
        }

        /// <summary>Asks the bodies, and writes what they offer.</summary>
        /// <param name="services">The services, made for this run.</param>
        /// <param name="parseResult">The command line.</param>
        /// <param name="cancellationToken">Cancels the run.</param>
        /// <returns>0</returns>
        protected override async Task<int> RunAsync(
            IServiceProvider services, ParseResult parseResult, CancellationToken cancellationToken)
        {
            var answer = await services.GetRequiredService<IEditionCheck>().RunAsync(cancellationToken);

            if (JsonOutput.IsRequested(parseResult))
            {
                await JsonOutput.WriteAsync(JsonOutput.Node(answer));

                return 0;
            }

            foreach (var body in answer.Bodies)
            {
                this.Write(body);

                foreach (var warning in body.Warnings)
                {
                    AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(warning)}[/]");
                }
            }

            return 0;
        }

        /// <summary>Writes what a body offers, for a person. Its warnings follow.</summary>
        /// <param name="body">The body.</param>
        protected abstract void Write(BodyEditions body);
    }
}
