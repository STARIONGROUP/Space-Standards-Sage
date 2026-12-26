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
    /// <c>standards-sage remove</c>: delete an edition.
    /// </summary>
    public sealed class RemoveCommand : SageCommand
    {
        /// <summary>The edition.</summary>
        private readonly Option<EditionId?> edition = EditionOptions.Edition("The installed edition to remove.", required: true);

        /// <summary>Whether the only edition may go.</summary>
        private readonly Option<bool> force = new("--force")
        {
            Description = "Remove the edition even when it is the only one of its body.",
        };

        /// <summary>Initializes a new instance of the <see cref="RemoveCommand"/> class.</summary>
        public RemoveCommand()
            : base("remove", "Delete an installed edition: its knowledge and the imported copy of the file")
        {
            this.Options.Add(this.edition);
            this.Options.Add(this.force);
        }

        /// <summary>Removes the edition.</summary>
        /// <param name="services">The services, made for this run.</param>
        /// <param name="parseResult">The command line.</param>
        /// <param name="cancellationToken">Cancels the run.</param>
        /// <returns>0</returns>
        protected override async Task<int> RunAsync(
            IServiceProvider services, ParseResult parseResult, CancellationToken cancellationToken)
        {
            var removed = parseResult.GetRequiredValue(this.edition)!;

            await services.GetRequiredService<IEditionOperations>()
                .RemoveAsync(removed, parseResult.GetValue(this.force), cancellationToken);

            AnsiConsole.MarkupLine($"Removed [bold]{removed}[/].");

            return 0;
        }
    }
}
