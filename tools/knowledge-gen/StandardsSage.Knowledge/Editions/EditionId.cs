// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using System;
    using System.Diagnostics.CodeAnalysis;
    using System.Globalization;
    using System.Text.RegularExpressions;

    /// <summary>
    /// The identifier of an edition: one published snapshot of the standards of one body, such as
    /// <c>ecss-2026-02-03</c>.
    /// </summary>
    /// <remarks>
    /// It names folders, so it can only be made from a text of exactly this form: an identifier read
    /// from a file or a command line cannot lead outside the home folder.
    /// </remarks>
    public sealed partial record EditionId
    {
        /// <summary>The form of the date.</summary>
        private const string DateFormat = "yyyy-MM-dd";

        /// <summary>Initializes a new instance of the <see cref="EditionId"/> class.</summary>
        /// <param name="body">The body, already checked.</param>
        /// <param name="date">The date of the snapshot.</param>
        private EditionId(string body, DateOnly date)
        {
            this.Body = body;
            this.Date = date;
        }

        /// <summary>Gets the standardisation body, in lower case, such as <c>ecss</c>.</summary>
        public string Body { get; }

        /// <summary>Gets the date of the snapshot.</summary>
        public DateOnly Date { get; }

        /// <summary>Reads an identifier.</summary>
        /// <param name="text">The text, such as <c>ecss-2026-02-03</c>.</param>
        /// <returns>The identifier.</returns>
        /// <exception cref="FormatException"><paramref name="text"/> does not have the form of an identifier.</exception>
        public static EditionId Parse(string? text) =>
            TryParse(text, out var edition)
                ? edition
                : throw new FormatException(
                    $"'{text}' is not an edition; an edition is a body and a date, such as ecss-2026-02-03");

        /// <summary>Reads an identifier, if the text is one.</summary>
        /// <param name="text">The text.</param>
        /// <param name="edition">The identifier, or <c>null</c>.</param>
        /// <returns><c>true</c> when <paramref name="text"/> has the form of an identifier.</returns>
        public static bool TryParse(string? text, [NotNullWhen(true)] out EditionId? edition)
        {
            edition = null;

            var match = Form().Match(text ?? string.Empty);

            if (!match.Success
                || !DateOnly.TryParseExact(
                    match.Groups["date"].ValueSpan, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                return false;
            }

            edition = new EditionId(match.Groups["body"].Value, date);

            return true;
        }

        /// <summary>Tells whether a text is a body as an identifier holds it.</summary>
        /// <param name="text">The text.</param>
        /// <returns><c>true</c> for lower-case letters and digits, starting with a letter.</returns>
        public static bool IsBody(string? text) => BodyForm().IsMatch(text ?? string.Empty);

        /// <summary>Writes the identifier.</summary>
        /// <returns>The body and the date, such as <c>ecss-2026-02-03</c>.</returns>
        public override string ToString() =>
            $"{this.Body}-{this.Date.ToString(DateFormat, CultureInfo.InvariantCulture)}";

        /// <summary>The form of an identifier. It ends in \z, since $ also matches before a last line end.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\A(?<body>[a-z][a-z0-9]*)-(?<date>[0-9]{4}-[0-9]{2}-[0-9]{2})\z", RegexOptions.CultureInvariant)]
        private static partial Regex Form();

        /// <summary>The form of a body.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\A[a-z][a-z0-9]*\z", RegexOptions.CultureInvariant)]
        private static partial Regex BodyForm();
    }
}
