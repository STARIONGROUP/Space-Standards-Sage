// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Finds the standard a Word file is of by its name. ECSS writes the names in many ways, and sometimes leaves out
    /// the issue.
    /// </summary>
    public static partial class WordFileName
    {
        /// <summary>Finds the standard.</summary>
        /// <param name="fileName">The name, such as <c>ECSS-E-ST-10-02C-Rev.1(1February2018).docx</c>.</param>
        /// <param name="standards">The standards it can be.</param>
        /// <returns>The standard, or <c>null</c> when the name is of none of them, or could be of several.</returns>
        public static StandardDesignation? Find(string fileName, IEnumerable<StandardDesignation> standards)
        {
            ArgumentNullException.ThrowIfNull(fileName);
            ArgumentNullException.ThrowIfNull(standards);

            var name = Form().Match(fileName);

            if (!name.Success)
            {
                return null;
            }

            var issue = name.Groups["issue"];
            var fitting = standards
                .Where(standard => string.Equals(standard.Standard, name.Groups["standard"].Value, StringComparison.OrdinalIgnoreCase)
                    && (!issue.Success || string.Equals(standard.Issue, issue.Value, StringComparison.OrdinalIgnoreCase))
                    && standard.Revision == Number(Revision().Match(fileName)))
                .ToList();

            // The EARM and the file name do not always both mention a corrigendum.
            var corrigendum = Number(Corrigendum().Match(fileName));

            var exact = fitting.FindAll(standard => standard.Corrigendum == corrigendum);

            if (exact.Count == 0)
            {
                exact = fitting;
            }

            return exact.Count == 1 ? exact[0] : null;
        }

        /// <summary>Reads the designation that a name gives, whether or not there is such a standard.</summary>
        /// <param name="fileName">The name.</param>
        /// <returns>The designation; <c>null</c> when the name gives no standard with its issue.</returns>
        public static StandardDesignation? Read(string fileName)
        {
            ArgumentNullException.ThrowIfNull(fileName);

            var name = Form().Match(fileName);

            if (!name.Success || !name.Groups["issue"].Success)
            {
                return null;
            }

            var (revision, corrigendum) = (Number(Revision().Match(fileName)), Number(Corrigendum().Match(fileName)));
            var written = $"{name.Groups["standard"].Value}{name.Groups["issue"].Value}".ToUpperInvariant();

            return StandardDesignation.Parse(string.Create(
                CultureInfo.InvariantCulture,
                $"{written}{(revision > 0 ? $"-Rev.{revision}" : null)}{(corrigendum > 0 ? $"-Corr.{corrigendum}" : null)}"));
        }

        /// <summary>Whether a file is a draft, which can have the name of the revision it is meant to become.</summary>
        /// <param name="fileName">The name.</param>
        /// <returns><c>true</c> when it is.</returns>
        public static bool IsDraft(string fileName)
        {
            ArgumentNullException.ThrowIfNull(fileName);

            return Draft().IsMatch(fileName);
        }

        /// <summary>
        /// Whether a file holds only an annex. ECSS publishes the annexes of a few standards as files of their own.
        /// </summary>
        /// <param name="fileName">The name.</param>
        /// <returns><c>true</c> when it does.</returns>
        public static bool IsAnnex(string fileName)
        {
            ArgumentNullException.ThrowIfNull(fileName);

            return fileName.Contains("annex", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Reads the number of a revision or corrigendum.</summary>
        /// <param name="match">What was matched.</param>
        /// <returns>The number, or 0 when there is none.</returns>
        private static int Number(Match match) =>
            match.Success ? int.Parse(match.Groups["number"].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture) : 0;

        /// <summary>The start of a name. A letter is only the issue when no word starts with it, as "Rev" does.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(
            @"\A(?<standard>[A-Z]+-[A-Z]-[A-Z]{2}-[0-9]+(?:-[0-9]+)*)(?:[ _-]?(?<issue>[A-Z])(?![A-Za-z]))?",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
        private static partial Regex Form();

        /// <summary>
        /// What ECSS writes in the name of a draft: that word, DFR for a draft for review, DIR for the one that goes out for
        /// public review, or DIA for the one that is voted on. The last three are also part of ordinary words, so no other
        /// letter is next to them, but for the issue after the number of the standard.
        /// </summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex("draft|(?:(?<![A-Z])|(?<=[0-9][A-Z]))D(?:FR|IR|IA)(?![A-Z])", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
        private static partial Regex Draft();

        /// <summary>The revision in a name.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex("Rev[. _-]*(?<number>[0-9]{1,4})", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
        private static partial Regex Revision();

        /// <summary>The corrigendum in a name.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex("Corr(?:igendum)?[. _-]*(?<number>[0-9]{1,4})", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
        private static partial Regex Corrigendum();
    }
}
