// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System;
    using System.IO;
    using System.Linq;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Says what to do when something of a Word file is not there: import the file, or generate the edition from it.
    /// </summary>
    public sealed partial class SageQuery
    {
        /// <summary>What to do when the Word files are there, but nothing was generated from them.</summary>
        private const string GenerateIt =
            "Generate the edition again with 'standards-sage generate'. When that does not help, the file cannot be read.";

        /// <summary>Whether a Word file is in one of the folders below another one.</summary>
        /// <param name="folder">The folder with a folder for each standard.</param>
        /// <param name="isAsked">Which standards count.</param>
        /// <returns><c>true</c> when there is one.</returns>
        private static bool HasWordFile(DirectoryInfo folder, Func<StandardDesignation, bool> isAsked) => folder.Exists
            && folder.EnumerateDirectories()
                .Where(each => StandardDesignation.TryParse(each.Name, out var designation) && isAsked(designation))
                .Any(each => each.EnumerateFiles("*.docx").Any());

        /// <summary>Says why something of a standard is not known, and what to do.</summary>
        /// <param name="located">The standard.</param>
        /// <param name="what">What is not known, as the start of a sentence.</param>
        /// <returns>The message.</returns>
        private string NotKnown(Located located, string what) =>
            HasWordFile(this.layout.Word(located.Edition), standard => standard == located.Designation)
                ? $"{what} of this standard are not known here, although a Word file of it is imported. {GenerateIt} Then read the standard itself."
                : $"{what} of this standard are not known here, because no Word file of it was read. Import it with "
                    + "'standards-sage import-word', or read the standard itself.";
    }
}
