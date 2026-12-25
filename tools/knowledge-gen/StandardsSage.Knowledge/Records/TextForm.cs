// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System;
    using System.Security.Cryptography;
    using System.Text;

    /// <summary>
    /// The two forms of a requirement's text: as it is stored and quoted, and as it is compared.
    /// </summary>
    public static class TextForm
    {
        /// <summary>
        /// The text as it is stored: the source text with the ends trimmed, and the invisible characters
        /// replaced by what a reader sees.
        /// </summary>
        /// <remarks>
        /// A soft hyphen becomes a hyphen. The ECSS export has them where the standard prints one
        /// ("on-board"), so removing them would join the words.
        /// </remarks>
        /// <param name="source">The text of the source, or <c>null</c>.</param>
        /// <returns>The text; empty when there is none.</returns>
        public static string Stored(string? source) =>
            (source ?? string.Empty).Replace('\u00A0', ' ').Replace('\u00AD', '-').Trim();

        /// <summary>
        /// The text as it is compared: every hyphen and dash the same, straight quotes, and one space for any
        /// run of white space. Nothing else changes, so a unit or an exponent keeps its meaning.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The comparison form.</returns>
        public static string Comparison(string text)
        {
            ArgumentNullException.ThrowIfNull(text);

            var result = new StringBuilder(text.Length);
            var space = false;

            foreach (var character in text)
            {
                if (char.IsWhiteSpace(character))
                {
                    space = result.Length > 0;

                    continue;
                }

                if (space)
                {
                    result.Append(' ');
                    space = false;
                }

                result.Append(character switch
                {
                    // Soft hyphen, the hyphens and dashes of General Punctuation, and the minus sign.
                    '\u00AD' or (>= '\u2010' and <= '\u2015') or '\u2212' => '-',
                    >= '\u2018' and <= '\u201B' => '\'',
                    >= '\u201C' and <= '\u201F' => '"',
                    _ => character,
                });
            }

            return result.ToString();
        }

        /// <summary>The hash that tells whether two texts have the same wording.</summary>
        /// <param name="text">The text.</param>
        /// <returns>The SHA-256 of the comparison form in UTF-8, in lower-case hexadecimal.</returns>
        public static string Hash(string text) =>
            Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Comparison(text))));
    }
}
