// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Commands
{
    using System;
    using System.CommandLine;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;

    using Spectre.Console;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Generation;

    /// <summary>
    /// <c>standards-sage import-word</c>: import the Word files of the standards into an installed edition.
    /// </summary>
    public sealed class ImportWordCommand : SageCommand
    {
        /// <summary>How many numbers of requirements are shown for a standard.</summary>
        private const int Shown = 5;

        /// <summary>The file, or the package.</summary>
        private readonly Option<FileInfo> file = new("--file", "-f")
        {
            Description = "A Word file of a standard (.docx or .doc), or a .zip with Word files, as ECSS offers it.",
            Required = true,
        };

        /// <summary>The edition.</summary>
        private readonly Option<EditionId?> edition = EditionOptions.Edition(
            "The edition to import them into, such as ecss-2026-02-03. The default one when omitted.");

        /// <summary>Initializes a new instance of the <see cref="ImportWordCommand"/> class.</summary>
        public ImportWordCommand()
            : base("import-word", "Import the Word files of standards into an installed edition, for the titles, tables, figures and definitions, and compare them with its requirements")
        {
            this.Options.Add(this.file);
            this.Options.Add(this.edition);
            this.Options.Add(EditionOptions.AcceptLicence);
        }

        /// <summary>Imports the files, and writes how well they fit.</summary>
        /// <param name="services">The services, made for this run.</param>
        /// <param name="parseResult">The command line.</param>
        /// <param name="cancellationToken">Cancels the run.</param>
        /// <returns>0, also when some files of a package are not imported.</returns>
        protected override async Task<int> RunAsync(
            IServiceProvider services, ParseResult parseResult, CancellationToken cancellationToken)
        {
            var operations = services.GetRequiredService<IEditionOperations>();
            var setup = await ProgressDisplay.RunAsync(progress => operations.ImportDocumentsAsync(
                EditionOptions.Request(parseResult, this.file, this.edition), progress, cancellationToken));

            var files = setup.Import.Imported.Count == 1 ? "Word file" : "Word files";

            AnsiConsole.MarkupLine($"Imported {Count(setup.Import.Imported.Count)} {files} into [bold]{setup.Edition}[/].");

            foreach (var refused in setup.Import.Refused)
            {
                AnsiConsole.MarkupLine($"[yellow]Not imported: {Markup.Escape(refused.Reason)}.[/]");
            }

            var imported = setup.Import.Imported.Select(document => document.Standard).ToHashSet(StringComparer.Ordinal);

            foreach (var standard in setup.Report.Standards.Where(standard => imported.Contains(standard.Designation)))
            {
                Write(standard);
            }

            var all = setup.Report.Standards;
            var wanted = all.Sum(standard => standard.Requirements);

            AnsiConsole.MarkupLine(
                $"In the {Count(all.Count)} standards with a Word file, {Count(wanted - all.Sum(standard => standard.NotFound.Count))} of "
                + $"{Count(wanted)} requirements are found. {Count(setup.Report.Missing.Count)} current standards have no Word file.");
            AnsiConsole.MarkupLine($"{Count(all.Sum(standard => standard.WithoutTitle.Count))} of their clauses have no title that is certain.");
            AnsiConsole.MarkupLine($"{Count(all.Sum(standard => standard.DifferingSymbols.Count))} requirements lack a symbol that the Word file has. An answer says so.");

            return 0;
        }

        /// <summary>Writes what does not fit in a standard, if anything.</summary>
        /// <param name="standard">How well it fits.</param>
        private static void Write(WordStandard standard)
        {
            if (standard.Problem is { } problem)
            {
                AnsiConsole.MarkupLine($"[red]{standard.Designation}: {Markup.Escape(problem)}[/]");
            }
            else if (standard.NotFound.Count > 0)
            {
                var more = standard.NotFound.Count > Shown ? $" and {Count(standard.NotFound.Count - Shown)} more" : string.Empty;

                AnsiConsole.MarkupLine(
                    $"[yellow]{standard.Designation}: {Count(standard.NotFound.Count)} of {Count(standard.Requirements)} requirements not found: "
                    + $"{Markup.Escape(string.Join(", ", standard.NotFound.Take(Shown)))}{more}[/]");
            }
        }

        /// <summary>Writes a number.</summary>
        /// <param name="number">The number.</param>
        /// <returns>The text, the same in every country.</returns>
        private static string Count(int number) => number.ToString("N0", CultureInfo.InvariantCulture);
    }
}
