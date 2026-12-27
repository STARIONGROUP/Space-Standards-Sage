// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;

    /// <summary>
    /// The text of a paragraph while it is read. It can be written with and without what is raised or lowered.
    /// </summary>
    internal sealed class WordText
    {
        /// <summary>The characters that Unicode has raised, and what they are then.</summary>
        private const string Raisable = "0123456789+-\u2011\u2013\u2212=()ni";

        /// <summary>The raised characters, in the same order.</summary>
        private const string Raised = "⁰¹²³⁴⁵⁶⁷⁸⁹⁺⁻⁻⁻⁻⁼⁽⁾ⁿⁱ";

        /// <summary>The characters that Unicode has lowered.</summary>
        private const string Lowerable = "0123456789+-\u2011\u2013\u2212=()";

        /// <summary>The lowered characters, in the same order.</summary>
        private const string Lowered = "₀₁₂₃₄₅₆₇₈₉₊₋₋₋₋₌₍₎";

        /// <summary>The parts, no two beside each other at the same height.</summary>
        private readonly List<(StringBuilder Text, WordHeight Height)> parts = [];

        /// <summary>Gets a value indicating whether there is something in it that has no text.</summary>
        public bool HasMarks { get; private set; }

        /// <summary>Adds text.</summary>
        /// <param name="text">The text, if there is any.</param>
        /// <param name="height">Its height.</param>
        public void Append(string? text, WordHeight height = WordHeight.Normal)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            if (this.parts.Count == 0 || this.parts[^1].Height != height)
            {
                this.parts.Add((new StringBuilder(), height));
            }

            this.parts[^1].Text.Append(text);
        }

        /// <summary>Adds a mark for something that has no text, such as a picture.</summary>
        /// <param name="mark">The mark.</param>
        public void AppendMark(string mark)
        {
            this.HasMarks = true;
            this.parts.Add((new StringBuilder(mark), WordHeight.Mark));
        }

        /// <summary>Gives the text without the marks, and with everything at the same height.</summary>
        /// <returns>The text.</returns>
        public string ToPlain() => string.Concat(this.parts.Where(part => part.Height != WordHeight.Mark).Select(part => part.Text));

        /// <summary>
        /// Gives the text with the marks, and with what is raised or lowered written as such. So the sixth power of ten is
        /// no "106".
        /// </summary>
        /// <returns>The text.</returns>
        public string ToWritten()
        {
            var written = new StringBuilder();

            foreach (var (part, height) in this.parts)
            {
                var text = part.ToString();
                written.Append(height switch
                {
                    WordHeight.Raised when IsOrdinal(text) && written.Length > 0 && char.IsAsciiDigit(written[^1]) => text,
                    WordHeight.Raised => Shifted(text, Raisable, Raised, '^'),
                    WordHeight.Lowered => Shifted(text, Lowerable, Lowered, '_'),
                    _ => text,
                });
            }

            return written.ToString();
        }

        /// <summary>Whether a text is the end of a number such as 1st, which means the same when it is not raised.</summary>
        /// <param name="text">The text.</param>
        /// <returns><c>true</c> when it is.</returns>
        private static bool IsOrdinal(string text) => text.Trim() is "st" or "nd" or "rd" or "th";

        /// <summary>Writes a text that is raised or lowered.</summary>
        /// <param name="text">The text.</param>
        /// <param name="from">The characters that Unicode has at that height.</param>
        /// <param name="to">Those characters, in the same order.</param>
        /// <param name="sign">What says it for the others.</param>
        /// <returns>The text, with the space around it as it was.</returns>
        private static string Shifted(string text, string from, string to, char sign)
        {
            var core = text.Trim();

            if (core.Length == 0)
            {
                return text;
            }

            var start = text.IndexOf(core[0]);
            string shifted;

            if (core.All(from.Contains))
            {
                shifted = string.Concat(core.Select(character => to[from.IndexOf(character)]));
            }
            else
            {
                shifted = core.All(char.IsLetterOrDigit) ? $"{sign}{core}" : $"{sign}({core})";
            }

            return text[..start] + shifted + text[(start + core.Length)..];
        }
    }
}
