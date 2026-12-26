// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Search
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// What a question looks for: its own terms, and the other form of each abbreviation in it.
    /// </summary>
    internal sealed class SearchQuestion
    {
        /// <summary>How long an abbreviation is at most. A longer word in capitals is a word.</summary>
        private const int MaximumAbbreviation = 6;

        /// <summary>
        /// How much a word of a long form counts when the question has the abbreviation: less than a word that was
        /// asked for, since the words of a long form are common ones.
        /// </summary>
        private const double LongFormWeight = 0.5;

        /// <summary>Terms of the question, each with the terms that say the same.</summary>
        private readonly List<(IReadOnlyList<string> Asked, IReadOnlyList<string> Same)> others = [];

        /// <summary>Initializes a new instance of the <see cref="SearchQuestion"/> class.</summary>
        /// <param name="question">The question, as it was typed.</param>
        /// <param name="abbreviations">The abbreviations of the edition, with their long forms.</param>
        public SearchQuestion(string question, IReadOnlyDictionary<string, IReadOnlyList<string>> abbreviations)
        {
            var terms = Tokenizer.Terms(question).ToList();
            var typed = $" {string.Join(' ', terms.Select(term => term.Value))} ";

            this.Terms = [.. terms.DistinctBy(term => term.Value)];

            var weights = this.Terms.ToDictionary(term => term.Value, _ => 1.0, StringComparer.Ordinal);

            foreach (var (abbreviation, forms) in abbreviations)
            {
                foreach (var form in forms.Where(form => typed.Contains($" {form} ", StringComparison.Ordinal)))
                {
                    this.others.Add((form.Split(' '), [abbreviation]));
                    weights.TryAdd(abbreviation, 1);
                }
            }

            foreach (var term in this.Terms.Where(IsAbbreviation))
            {
                if (abbreviations.TryGetValue(term.Value, out var forms))
                {
                    var words = forms[0].Split(' ');
                    this.others.Add(([term.Value], words));

                    foreach (var word in words)
                    {
                        weights.TryAdd(word, LongFormWeight);
                    }
                }
            }

            this.Weights = weights;
        }

        /// <summary>Gets the terms that were asked for, each once.</summary>
        public IReadOnlyList<SearchTerm> Terms { get; }

        /// <summary>Gets every term to look for, and how much it counts.</summary>
        public IReadOnlyDictionary<string, double> Weights { get; }

        /// <summary>Whether a term is an abbreviation, such as <c>FMEA</c>, or its plural.</summary>
        /// <param name="term">The term.</param>
        /// <returns><c>true</c> when it was typed short and with two capitals or more.</returns>
        public static bool IsAbbreviation(SearchTerm term) =>
            term.Text.Length <= MaximumAbbreviation && term.Text.Count(char.IsUpper) > 1;

        /// <summary>Gives the terms of the question a text answers to.</summary>
        /// <param name="held">The terms of the text.</param>
        /// <returns>Those it holds, and those it holds the other form of.</returns>
        public IEnumerable<SearchTerm> MatchedBy(IReadOnlySet<string> held)
        {
            var same = this.others.Where(other => other.Same.All(held.Contains)).SelectMany(other => other.Asked).ToHashSet(StringComparer.Ordinal);

            return this.Terms.Where(term => held.Contains(term.Value) || same.Contains(term.Value));
        }
    }
}
