// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;

    /// <summary>
    /// A style of a heading that Word numbers.
    /// </summary>
    /// <param name="IsAnnex">Whether it is numbered as an annex, with a letter first.</param>
    /// <param name="Level">Its level, from 1.</param>
    public readonly record struct WordHeading(bool IsAnnex, int Level)
    {
        /// <summary>Whether a style is that of a heading, with or without a number.</summary>
        /// <param name="style">The key of the style.</param>
        /// <returns><c>true</c> when it is.</returns>
        public static bool IsHeading(string style) => Of(style) is not null || style == "heading0";

        /// <summary>Reads the key of a style, such as <c>heading2</c> or <c>annex1</c>.</summary>
        /// <param name="style">The key.</param>
        /// <returns>The heading; <c>null</c> for another style, and for a heading without a number (<c>heading0</c>).</returns>
        public static WordHeading? Of(string style)
        {
            ArgumentNullException.ThrowIfNull(style);

            if (style.Length == 0 || style[^1] is < '1' or > '9')
            {
                return null;
            }

            return style[..^1] switch
            {
                "heading" => new WordHeading(false, style[^1] - '0'),
                "annex" => new WordHeading(true, style[^1] - '0'),
                _ => null,
            };
        }
    }
}
