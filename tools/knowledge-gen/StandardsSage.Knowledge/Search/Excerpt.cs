// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Search
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Shortens a text to the part that holds the most of the terms that were searched for.
    /// </summary>
    internal static class Excerpt
    {
        /// <summary>What stands for the text that is left out.</summary>
        public const string Ellipsis = "[...]";

        /// <summary>How long an excerpt is, apart from the last word and the ellipses.</summary>
        private const int Length = 240;

        /// <summary>How much text is kept before the first term.</summary>
        private const int Before = 40;

        /// <summary>Makes an excerpt.</summary>
        /// <param name="texts">The text of a requirement and its notes, at least one.</param>
        /// <param name="terms">The terms that were searched for.</param>
        /// <returns>The first text with the most terms, whole when it is short.</returns>
        public static string Of(IEnumerable<string> texts, IReadOnlySet<string> terms) =>
            texts.Select(text => Of(text, terms)).MaxBy(excerpt => excerpt.Terms).Text;

        /// <summary>Makes an excerpt of one text.</summary>
        /// <param name="text">The text.</param>
        /// <param name="terms">The terms that were searched for.</param>
        /// <returns>The excerpt, and how many of the terms it holds.</returns>
        private static (string Text, int Terms) Of(string text, IReadOnlySet<string> terms)
        {
            var found = Tokenizer.Terms(text).Where(term => terms.Contains(term.Value)).ToList();

            int Within(int start) => found
                .Where(term => term.Index >= start && term.Index < start + Length)
                .DistinctBy(term => term.Value)
                .Count();

            if (text.Length <= Length + Before)
            {
                return (text, Within(0));
            }

            var best = found.Select(term => Math.Max(0, term.Index - Before)).Prepend(0).MaxBy(Within);

            // From the start of a word to the end of one.
            var start = best == 0 ? 0 : Boundary(text, best);
            var end = Boundary(text, Math.Min(text.Length, best + Length));

            return (
                (start > 0 ? $"{Ellipsis} " : string.Empty) + text[start..end].Trim() + (end < text.Length ? $" {Ellipsis}" : string.Empty),
                Within(best));
        }

        /// <summary>The first white space from a place on.</summary>
        /// <param name="text">The text.</param>
        /// <param name="index">The place.</param>
        /// <returns>Its index, or the end of the text.</returns>
        private static int Boundary(string text, int index)
        {
            while (index < text.Length && !char.IsWhiteSpace(text[index]))
            {
                index++;
            }

            return index;
        }
    }
}
