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
    /// <c>standards-sage fetch</c>: the first step of an install without a file on its own.
    /// </summary>
    public sealed class FetchCommand : SageCommand
    {
        /// <summary>The edition to download.</summary>
        private readonly Option<EditionId?> edition = EditionOptions.Edition(
            "The edition, such as ecss-2026-02-03. When omitted: the newest one Standards Sage knows. 'discover' lists them.");

        /// <summary>Initializes a new instance of the <see cref="FetchCommand"/> class.</summary>
        public FetchCommand()
            : base("fetch", "Download an edition, without generating its knowledge")
        {
            this.Options.Add(this.edition);
            this.Options.Add(EditionOptions.AcceptLicence);
        }

        /// <summary>Downloads the edition, and writes which one it is.</summary>
        /// <param name="services">The services, made for this run.</param>
        /// <param name="parseResult">The command line.</param>
        /// <param name="cancellationToken">Cancels the run.</param>
        /// <returns>0</returns>
        protected override async Task<int> RunAsync(
            IServiceProvider services, ParseResult parseResult, CancellationToken cancellationToken)
        {
            var operations = services.GetRequiredService<IEditionOperations>();
            var fetched = await ProgressDisplay.RunAsync(progress => operations.FetchAsync(
                EditionOptions.Download(parseResult, this.edition), progress, cancellationToken));
            var name = Markup.Escape(fetched.Edition);

            AnsiConsole.MarkupLine($"Downloaded [bold]{name}[/].");
            EditionOptions.WriteVerification(fetched);
            AnsiConsole.MarkupLine($"[grey]Run 'standards-sage generate --edition {name}' to generate its knowledge.[/]");

            return 0;
        }
    }
}
