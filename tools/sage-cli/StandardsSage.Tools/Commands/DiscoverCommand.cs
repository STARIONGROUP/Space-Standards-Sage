// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Commands
{
    using System;

    using Spectre.Console;

    using StandardsSage.Knowledge.Editions;

    /// <summary>
    /// <c>standards-sage discover</c>: which editions are offered for download.
    /// </summary>
    public sealed class DiscoverCommand : OffersCommand
    {
        /// <summary>Initializes a new instance of the <see cref="DiscoverCommand"/> class.</summary>
        public DiscoverCommand()
            : base("discover", "List the editions that are offered for download. This asks the website of ECSS")
        {
        }

        /// <summary>Writes a table of the editions a body offers.</summary>
        /// <param name="body">The body.</param>
        protected override void Write(BodyEditions body)
        {
            ArgumentNullException.ThrowIfNull(body);

            var table = new Table().Border(TableBorder.Rounded);
            table.AddColumns("edition", "installed", "content", "file");

            foreach (var offer in body.Offered)
            {
                table.AddRow(
                    Markup.Escape(offer.Edition),
                    offer.IsInstalled ? "yes" : string.Empty,
                    offer.Verified ? "known" : "[yellow]cannot be verified[/]",
                    Markup.Escape(offer.FileName));
            }

            AnsiConsole.Write(table);
        }
    }
}
