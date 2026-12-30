// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Commands
{
    using System;
    using System.CommandLine;
    using System.IO;

    using Spectre.Console;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Sources;

    /// <summary>
    /// The options of the commands that change editions.
    /// </summary>
    public static class EditionOptions
    {
        /// <summary>The file to import.</summary>
        public static readonly Option<FileInfo> File = new("--file", "-f")
        {
            Description = "The file you downloaded, such as the EARM workbook of ECSS.",
            Required = true,
        };

        /// <summary>Whether the user accepts the licence.</summary>
        public static readonly Option<bool> AcceptLicence = new("--accept-licence")
        {
            Description = "Say that you accept the licence of the standards. It is asked at every download and import.",
        };

        /// <summary>Makes the option that names an edition.</summary>
        /// <param name="description">What the edition is for.</param>
        /// <param name="required">Whether it must be given.</param>
        /// <returns>The option.</returns>
        public static Option<EditionId?> Edition(string description, bool required = false) => new("--edition", "-e")
        {
            Description = description,
            Required = required,
            CustomParser = result =>
            {
                if (EditionId.TryParse(result.Tokens[0].Value, out var edition))
                {
                    return edition;
                }

                result.AddError($"'{result.Tokens[0].Value}' is not an edition, such as ecss-2026-02-03.");

                return null;
            },
        };

        /// <summary>Makes a download of what was typed.</summary>
        /// <param name="parseResult">The command line.</param>
        /// <param name="edition">The option that names the edition.</param>
        /// <returns>The download.</returns>
        public static FetchRequest Download(ParseResult parseResult, Option<EditionId?> edition)
        {
            ArgumentNullException.ThrowIfNull(parseResult);
            ArgumentNullException.ThrowIfNull(edition);

            return new FetchRequest { Edition = parseResult.GetValue(edition), LicenceAccepted = parseResult.GetValue(AcceptLicence) };
        }

        /// <summary>Says that the file of an edition could not be verified, if that is so.</summary>
        /// <param name="edition">The edition.</param>
        public static void WriteVerification(InstalledEdition edition)
        {
            ArgumentNullException.ThrowIfNull(edition);

            if (!edition.Source.Verified)
            {
                AnsiConsole.MarkupLine("[yellow]The file is not one Standards Sage knows as published, so it could not be verified.[/]");
            }
        }

        /// <summary>Makes an import of what was typed.</summary>
        /// <param name="parseResult">The command line.</param>
        /// <param name="edition">The option that names the edition.</param>
        /// <returns>The import.</returns>
        public static ImportRequest Request(ParseResult parseResult, Option<EditionId?> edition) => Request(parseResult, File, edition);

        /// <summary>Makes an import of what was typed.</summary>
        /// <param name="parseResult">The command line.</param>
        /// <param name="file">The option that names the file.</param>
        /// <param name="edition">The option that names the edition.</param>
        /// <returns>The import.</returns>
        public static ImportRequest Request(ParseResult parseResult, Option<FileInfo> file, Option<EditionId?> edition)
        {
            ArgumentNullException.ThrowIfNull(parseResult);
            ArgumentNullException.ThrowIfNull(file);
            ArgumentNullException.ThrowIfNull(edition);

            return new ImportRequest
            {
                File = parseResult.GetRequiredValue(file),
                Edition = parseResult.GetValue(edition),
                LicenceAccepted = parseResult.GetValue(AcceptLicence),
            };
        }
    }
}
