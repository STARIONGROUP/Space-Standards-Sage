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
    /// <c>standards-sage use</c>: choose the edition that answers by default.
    /// </summary>
    public sealed class UseCommand : SageCommand
    {
        /// <summary>The edition.</summary>
        private readonly Option<EditionId?> edition = EditionOptions.Edition("The installed edition to answer from.", required: true);

        /// <summary>Initializes a new instance of the <see cref="UseCommand"/> class.</summary>
        public UseCommand()
            : base("use", "Choose the installed edition that answers when none is named")
        {
            this.Options.Add(this.edition);
        }

        /// <summary>Makes the edition the default.</summary>
        /// <param name="services">The services, made for this run.</param>
        /// <param name="parseResult">The command line.</param>
        /// <param name="cancellationToken">Cancels the run.</param>
        /// <returns>0</returns>
        protected override async Task<int> RunAsync(
            IServiceProvider services, ParseResult parseResult, CancellationToken cancellationToken)
        {
            var selection = await services.GetRequiredService<IEditionOperations>()
                .UseAsync(parseResult.GetRequiredValue(this.edition)!, cancellationToken);

            AnsiConsole.MarkupLine(selection.Changed
                ? $"[bold]{selection.Edition}[/] is now the default edition [grey](it was {selection.Previous})[/]."
                : $"[bold]{selection.Edition}[/] is the default edition already.");

            return 0;
        }
    }
}
