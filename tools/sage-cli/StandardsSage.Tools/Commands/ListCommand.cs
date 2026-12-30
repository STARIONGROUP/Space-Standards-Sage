// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Commands
{
    using System;
    using System.CommandLine;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;

    using Spectre.Console;

    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Query;

    /// <summary>
    /// <c>standards-sage list</c>: what is installed.
    /// </summary>
    public sealed class ListCommand : SageCommand
    {
        /// <summary>Initializes a new instance of the <see cref="ListCommand"/> class.</summary>
        public ListCommand()
            : base("list", "List the installed editions, the default, and what was generated for each")
        {
            this.Options.Add(JsonOutput.CreateOption());
        }

        /// <summary>Writes the installed editions.</summary>
        /// <param name="services">The services, made for this run.</param>
        /// <param name="parseResult">The command line.</param>
        /// <param name="cancellationToken">Cancels the run.</param>
        /// <returns>0</returns>
        protected override async Task<int> RunAsync(
            IServiceProvider services, ParseResult parseResult, CancellationToken cancellationToken)
        {
            var status = services.GetRequiredService<ISageQuery>().Status();

            if (JsonOutput.IsRequested(parseResult))
            {
                await JsonOutput.WriteAsync(JsonOutput.Node(status));

                return 0;
            }

            if (status.Editions.Count == 0)
            {
                var root = services.GetRequiredService<ISageLayout>().Root.FullName;

                AnsiConsole.MarkupLine($"[yellow]No edition is installed in {Markup.Escape(root)}.[/]");
                AnsiConsole.MarkupLine("[grey]Run 'standards-sage install --accept-licence' to download and install one, with '--file <file>' for a file you have.[/]");

                return 0;
            }

            var table = new Table().Border(TableBorder.Rounded);
            table.AddColumns("edition", "default", "file", "generated", "requirements");

            foreach (var edition in status.Editions)
            {
                var missing = edition.Artifacts.Where(artifact => !artifact.IsGenerated).Select(artifact => artifact.Artifact).ToList();

                table.AddRow(
                    Markup.Escape(edition.Edition),
                    edition.IsDefault ? "yes" : string.Empty,
                    edition.Source.Verified ? "verified" : "[yellow]not verified[/]",
                    missing.Count == 0 ? "yes" : $"[red]not {Markup.Escape(string.Join(", ", missing))}[/]",
                    edition.Totals is { } totals
                        ? (totals.RecordsWritten - totals.Deleted).ToString("N0", CultureInfo.InvariantCulture)
                        : string.Empty);
            }

            AnsiConsole.Write(table);

            return 0;
        }
    }
}
