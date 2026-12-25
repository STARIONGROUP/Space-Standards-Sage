// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System;
    using System.Diagnostics.CodeAnalysis;
    using System.Globalization;
    using System.Text.RegularExpressions;

    /// <summary>
    /// One revision of a standard: the standard with its issue, revision and corrigendum.
    /// </summary>
    /// <remarks>
    /// The sources spell a revision in several ways (<c>Rev.1</c>, <c>Rev. 2</c>). All are read, and
    /// <see cref="ToString"/> writes one form, which names folders and addresses. It can only be made from
    /// a text of exactly that form, so it cannot lead outside the folder of its edition.
    /// </remarks>
    public sealed partial record StandardDesignation : IComparable<StandardDesignation>
    {
        /// <summary>Initializes a new instance of the <see cref="StandardDesignation"/> class.</summary>
        /// <param name="standard">The standard without its issue, already checked.</param>
        /// <param name="issue">The issue.</param>
        /// <param name="revision">The revision, or 0.</param>
        /// <param name="corrigendum">The corrigendum, or 0.</param>
        private StandardDesignation(string standard, string issue, int revision, int corrigendum)
        {
            this.Standard = standard;
            this.Issue = issue;
            this.Revision = revision;
            this.Corrigendum = corrigendum;
        }

        /// <summary>Gets the standard without its issue, such as <c>ECSS-E-ST-10-02</c>.</summary>
        public string Standard { get; }

        /// <summary>Gets the issue, such as <c>C</c>.</summary>
        public string Issue { get; }

        /// <summary>Gets the revision, or 0 when there is none.</summary>
        public int Revision { get; }

        /// <summary>Gets the corrigendum, or 0 when there is none.</summary>
        public int Corrigendum { get; }

        /// <summary>Reads a designation, if the text is one.</summary>
        /// <param name="text">The text, such as <c>ECSS-E-ST-10-02C Rev.1</c>.</param>
        /// <param name="designation">The designation, or <c>null</c>.</param>
        /// <returns><c>true</c> when <paramref name="text"/> names a standard with its issue.</returns>
        public static bool TryParse(string? text, [NotNullWhen(true)] out StandardDesignation? designation)
        {
            var match = Form().Match(text ?? string.Empty);

            designation = match.Success
                ? new StandardDesignation(
                    match.Groups["standard"].Value,
                    match.Groups["issue"].Value,
                    Number(match.Groups["revision"]),
                    Number(match.Groups["corrigendum"]))
                : null;

            return match.Success;
        }

        /// <summary>Reads a designation.</summary>
        /// <param name="text">The text, such as <c>ECSS-E-ST-10-02C Rev.1</c>.</param>
        /// <returns>The designation.</returns>
        /// <exception cref="FormatException"><paramref name="text"/> does not name a standard with its issue.</exception>
        public static StandardDesignation Parse(string? text) =>
            TryParse(text, out var designation)
                ? designation
                : throw new FormatException(
                    $"'{text}' is not a standard with its issue, such as ECSS-E-ST-10-02C Rev.1");

        /// <summary>Orders by standard, and the revisions of one standard from old to new.</summary>
        /// <param name="other">The other designation.</param>
        /// <returns>Less than zero when this one comes first.</returns>
        public int CompareTo(StandardDesignation? other)
        {
            if (other is null)
            {
                return 1;
            }

            var standard = string.CompareOrdinal(this.Standard, other.Standard);
            var issue = string.CompareOrdinal(this.Issue, other.Issue);

            return standard != 0 ? standard
                : issue != 0 ? issue
                : (this.Revision, this.Corrigendum).CompareTo((other.Revision, other.Corrigendum));
        }

        /// <summary>Writes the one form used for folders and addresses.</summary>
        /// <returns>The designation, such as <c>ECSS-Q-ST-70-38C-Rev.1-Corr.1</c>.</returns>
        public override string ToString() =>
            string.Create(
                CultureInfo.InvariantCulture,
                $"{this.Standard}{this.Issue}{(this.Revision > 0 ? $"-Rev.{this.Revision}" : null)}{(this.Corrigendum > 0 ? $"-Corr.{this.Corrigendum}" : null)}");

        /// <summary>Writes the designation as it is printed, for a citation.</summary>
        /// <returns>The text, such as <c>ECSS-Q-ST-70-38C Rev.1 Corr.1</c>.</returns>
        public string ToCitation() =>
            this.ToString()
                .Replace("-Rev.", " Rev.", StringComparison.Ordinal)
                .Replace("-Corr.", " Corr.", StringComparison.Ordinal);

        /// <summary>Reads the number of a revision or corrigendum.</summary>
        /// <param name="group">What was matched.</param>
        /// <returns>The number, or 0 when there is none.</returns>
        private static int Number(Group group) =>
            group.Success ? int.Parse(group.ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture) : 0;

        /// <summary>The form of a designation, in the spellings of the sources and in our own.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(
            @"\A(?<standard>[A-Z]+(?:-[A-Z0-9]+)*-[0-9]+(?:-[0-9]+)*)(?<issue>[A-Z])"
            + @"(?:[ -]?Rev\. ?(?<revision>[0-9]{1,4}))?(?:[ -]?Corr\. ?(?<corrigendum>[0-9]{1,4}))?\z",
            RegexOptions.CultureInvariant)]
        private static partial Regex Form();
    }
}
