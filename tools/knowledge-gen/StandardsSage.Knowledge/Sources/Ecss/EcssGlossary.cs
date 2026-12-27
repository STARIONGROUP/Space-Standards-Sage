// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.IO;
    using System.Linq;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// What is special about the glossary of ECSS. It defines the terms that nearly all other standards use, but has no
    /// requirements, so the EARM does not have it. It is a standard of an edition once its Word file is imported.
    /// </summary>
    internal static class EcssGlossary
    {
        /// <summary>The glossary, without its issue.</summary>
        public const string Standard = "ECSS-S-ST-00-01";

        /// <summary>What it ends in, also where a standard writes another branch, or none, by mistake.</summary>
        private const string Number = "-ST-00-01";

        /// <summary>Corrects the name of a standard that a text gives.</summary>
        /// <param name="standard">The standard, without its issue.</param>
        /// <returns>The same, or the glossary for one of its misspellings.</returns>
        public static string Corrected(string standard) => standard.EndsWith(Number, StringComparison.Ordinal) ? Standard : standard;

        /// <summary>Reads which issue and revision of the glossary a file is.</summary>
        /// <param name="fileName">The name of the file.</param>
        /// <returns>The designation; <c>null</c> when it is another document, a draft, or does not say the issue.</returns>
        public static StandardDesignation? OfFile(string fileName) =>
            fileName.Contains("draft", StringComparison.OrdinalIgnoreCase)
                ? null
                : WordFileName.Read(fileName) is { } designation && designation.Standard == Standard ? designation : null;

        /// <summary>Finds the glossary among the folders with imported Word files.</summary>
        /// <param name="folder">The folder with a folder for each standard.</param>
        /// <returns>The newest revision that is there; <c>null</c> when there is none.</returns>
        public static StandardDesignation? In(DirectoryInfo folder) => !folder.Exists
            ? null
            : folder.EnumerateDirectories($"{Standard}*")
                .Where(each => each.EnumerateFiles("*.docx").Any())
                .Select(each => StandardDesignation.TryParse(each.Name, out var designation) ? designation : null)
                .Where(designation => designation?.Standard == Standard)
                .Max();

        /// <summary>Adds the glossary to what an EARM has.</summary>
        /// <param name="earm">What the EARM has.</param>
        /// <param name="designation">The issue and revision that is imported.</param>
        /// <returns>The same with a standard without requirements, in its place among the others.</returns>
        public static NormalizedEarm AddTo(NormalizedEarm earm, StandardDesignation designation)
        {
            if (earm.Standards.Standards.Any(standard => standard.Standard == Standard))
            {
                return earm;
            }

            var document = new RequirementsDocument
            {
                Edition = earm.Standards.Edition,
                Designation = designation.ToString(),
                Clauses = [],
                Requirements = [],
            };
            var record = EarmNormalizer.Standard(designation, StandardStatus.Active, null, document);

            return earm with
            {
                Requirements = [.. earm.Requirements.Append(document).OrderBy(each => StandardDesignation.Parse(each.Designation))],
                Standards = earm.Standards with
                {
                    Standards = [.. earm.Standards.Standards.Append(record).OrderBy(each => StandardDesignation.Parse(each.Designation))],
                },
            };
        }
    }
}
