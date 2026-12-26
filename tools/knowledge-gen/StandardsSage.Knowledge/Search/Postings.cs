// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Search
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Collects for each term the texts that hold it, in the form of the index: pairs of how far the next text is after
    /// the one before it, and how often the term is in it.
    /// </summary>
    internal sealed class Postings
    {
        /// <summary>The pairs of each term.</summary>
        private readonly Dictionary<string, List<int>> pairs = new(StringComparer.Ordinal);

        /// <summary>The last text of each term.</summary>
        private readonly Dictionary<string, int> last = new(StringComparer.Ordinal);

        /// <summary>Adds a text.</summary>
        /// <param name="number">Its number, which is higher than that of the text before it.</param>
        /// <param name="terms">Its terms.</param>
        public void Add(int number, IEnumerable<string> terms)
        {
            foreach (var (term, count) in terms.CountBy(term => term))
            {
                if (!this.pairs.TryGetValue(term, out var posting))
                {
                    this.pairs[term] = posting = [];
                }

                posting.Add(number - this.last.GetValueOrDefault(term));
                posting.Add(count);
                this.last[term] = number;
            }
        }

        /// <summary>Gives what was collected.</summary>
        /// <returns>The pairs of each term, by term.</returns>
        public IReadOnlyDictionary<string, int[]> ToDictionary() => new SortedDictionary<string, int[]>(
            this.pairs.ToDictionary(entry => entry.Key, entry => entry.Value.ToArray()), StringComparer.Ordinal);
    }
}
