// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Commands
{
    using System;
    using System.CommandLine;
    using System.IO;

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
            Description = "Say that you accept the licence of the standards. It is asked at every import.",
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
