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
    /// <c>standards-sage import</c>: the first step of an install on its own.
    /// </summary>
    public sealed class ImportCommand : SageCommand
    {
        /// <summary>The edition the file holds.</summary>
        private readonly Option<EditionId?> edition = EditionOptions.Edition(
            "The edition the file holds, such as ecss-2026-02-03. Only needed for a file that is not recognised.");

        /// <summary>Initializes a new instance of the <see cref="ImportCommand"/> class.</summary>
        public ImportCommand()
            : base("import", "Import an edition from a file, without generating its knowledge")
        {
            this.Options.Add(EditionOptions.File);
            this.Options.Add(this.edition);
            this.Options.Add(EditionOptions.AcceptLicence);
        }

        /// <summary>Imports the file, and writes which edition it is.</summary>
        /// <param name="services">The services, made for this run.</param>
        /// <param name="parseResult">The command line.</param>
        /// <param name="cancellationToken">Cancels the run.</param>
        /// <returns>0</returns>
        protected override async Task<int> RunAsync(
            IServiceProvider services, ParseResult parseResult, CancellationToken cancellationToken)
        {
            var imported = await services.GetRequiredService<IEditionOperations>()
                .ImportAsync(EditionOptions.Request(parseResult, this.edition), cancellationToken);
            var name = Markup.Escape(imported.Edition);

            AnsiConsole.MarkupLine($"Imported [bold]{name}[/].");
            AnsiConsole.MarkupLine($"[grey]Run 'standards-sage generate --edition {name}' to generate its knowledge.[/]");

            return 0;
        }
    }
}
