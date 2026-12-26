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
    /// <c>standards-sage install</c>: import an edition, generate its knowledge and make it the default.
    /// </summary>
    public sealed class InstallCommand : SageCommand
    {
        /// <summary>The edition the file holds.</summary>
        private readonly Option<EditionId?> edition = EditionOptions.Edition(
            "The edition the file holds, such as ecss-2026-02-03. Only needed for a file that is not recognised.");

        /// <summary>Whether the default stays what it is.</summary>
        private readonly Option<bool> keepDefault = new("--keep-default")
        {
            Description = "Leave the default edition as it is.",
        };

        /// <summary>Initializes a new instance of the <see cref="InstallCommand"/> class.</summary>
        public InstallCommand()
            : base("install", "Install an edition from a file: import it, generate its knowledge and make it the default")
        {
            this.Options.Add(EditionOptions.File);
            this.Options.Add(this.edition);
            this.Options.Add(EditionOptions.AcceptLicence);
            this.Options.Add(this.keepDefault);
        }

        /// <summary>Installs the edition, and writes what was done.</summary>
        /// <param name="services">The services, made for this run.</param>
        /// <param name="parseResult">The command line.</param>
        /// <param name="cancellationToken">Cancels the run.</param>
        /// <returns>0, or 1 when generating its knowledge was refused.</returns>
        protected override async Task<int> RunAsync(
            IServiceProvider services, ParseResult parseResult, CancellationToken cancellationToken)
        {
            var operations = services.GetRequiredService<IEditionOperations>();
            var setup = await ProgressDisplay.RunAsync(progress => operations.InstallAsync(
                EditionOptions.Request(parseResult, this.edition),
                !parseResult.GetValue(this.keepDefault),
                progress,
                cancellationToken));
            var name = Markup.Escape(setup.Edition.Edition);

            if (setup.Build.Refusal is not null)
            {
                BuildReport.Write([setup.Build]);
                AnsiConsole.MarkupLine(setup.IsInstalled
                    ? $"[yellow]{name} was installed before, and its knowledge can now be out of date.[/]"
                    : $"[yellow]{name} is not installed.[/]");

                return 1;
            }

            AnsiConsole.MarkupLine($"Installed [bold]{name}[/]{(setup.IsDefault ? ", which is now the default" : string.Empty)}.");

            if (!setup.Edition.Source.Verified)
            {
                AnsiConsole.MarkupLine("[yellow]The file is not one Standards Sage knows as published, so it could not be verified.[/]");
            }

            return 0;
        }
    }
}
