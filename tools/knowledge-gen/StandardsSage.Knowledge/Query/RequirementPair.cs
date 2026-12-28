// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// A requirement in two revisions of a standard, or in one of them.
    /// </summary>
    /// <param name="From">It in the older revision, or <c>null</c>.</param>
    /// <param name="To">It in the newer revision, or <c>null</c>.</param>
    /// <param name="PairedBy">What tells that they are the same; <c>null</c> when there is one side.</param>
    internal sealed partial record RequirementPair(RequirementRecord? From, RequirementRecord? To, RequirementPairing? PairedBy)
    {
        /// <summary>
        /// How alike two texts are at least that have the same number, from 0 to 1. Together with the number, half of the words
        /// say enough.
        /// </summary>
        private const double AlikeWithNumber = 0.5;

        /// <summary>How alike two texts are at least that have different numbers.</summary>
        private const double Alike = 0.8;

        /// <summary>How much the same number counts when a text is like several others.</summary>
        private const double NumberBonus = 0.1;

        /// <summary>Pairs the requirements of two revisions, or of one revision in two editions.</summary>
        /// <remarks>
        /// The identifier of the source decides. ECSS has given all requirements of some revisions new identifiers, and has used
        /// some identifiers again for another requirement, which it then marks as created. What the identifiers leave over is
        /// therefore paired by wording. In one revision the mark does not help, since it is about the revision before. There a
        /// requirement with the same number and the same words comes first, whatever its identifier, and an identifier that has
        /// another number and another wording is used again.
        /// </remarks>
        /// <param name="from">The requirements of the older side, in its order.</param>
        /// <param name="to">The requirements of the newer side, in its order.</param>
        /// <param name="isOneRevision">Whether both sides are the same revision, of two editions.</param>
        /// <returns>
        /// Every requirement of both, each once, in the order of the newer revision. One that only the older revision has comes
        /// after the one it followed there.
        /// </returns>
        public static IReadOnlyList<RequirementPair> Of(
            IReadOnlyList<RequirementRecord> from, IReadOnlyList<RequirementRecord> to, bool isOneRevision = false)
        {
            ArgumentNullException.ThrowIfNull(from);
            ArgumentNullException.ThrowIfNull(to);

            var older = from.Select(record => new Worded(record)).ToArray();
            var newer = to.Select(record => new Worded(record)).ToArray();
            var pairs = new Pairs();

            if (isOneRevision)
            {
                PairUnchanged(older, newer, pairs);
            }

            PairByIdentifier(older, newer, isOneRevision, pairs);
            PairByWording(older, newer, pairs);

            var ordered = newer
                .Select((record, index) => (After: index, Order: -1, Pair: pairs.Older.TryGetValue(index, out var mate)
                    ? new RequirementPair(from[mate.Index], record.Record, mate.PairedBy)
                    : new RequirementPair(null, record.Record, null)))
                .ToList();
            var after = -1;

            for (var index = 0; index < older.Length; index++)
            {
                if (pairs.Newer.TryGetValue(index, out var mate))
                {
                    after = mate;
                }
                else
                {
                    ordered.Add((after, index, new RequirementPair(from[index], null, null)));
                }
            }

            return [.. ordered.OrderBy(entry => entry.After).ThenBy(entry => entry.Order).Select(entry => entry.Pair)];
        }

        /// <summary>
        /// Gives a requirement as it is compared: its text and its notes as one. The source has the notes of older revisions within
        /// the text, and those of newer ones apart, which is no change.
        /// </summary>
        /// <param name="record">The requirement.</param>
        /// <returns>The words, in the form of <see cref="TextForm.Comparison"/>.</returns>
        public static string Whole(RequirementRecord record)
        {
            ArgumentNullException.ThrowIfNull(record);

            return TextForm.Comparison(string.Join(' ', record.Notes.Prepend(record.Text)));
        }

        /// <summary>
        /// Pairs the requirements that have the same number, or both none, and the same words. Those with the same identifier too come first.
        /// </summary>
        /// <param name="older">The requirements of the older edition.</param>
        /// <param name="newer">Those of the newer edition.</param>
        /// <param name="pairs">Where the pairs are added.</param>
        private static void PairUnchanged(Worded[] older, Worded[] newer, Pairs pairs)
        {
            var positions = newer.Index()
                .Where(entry => entry.Item is { IsLive: true, Length: > 0 })
                .ToLookup(entry => (entry.Item.Record.Number, entry.Item.Whole), entry => entry.Index);

            foreach (var pairing in new[] { RequirementPairing.SourceId, RequirementPairing.Wording })
            {
                for (var index = 0; index < older.Length; index++)
                {
                    var record = older[index];

                    if (!record.IsLive || pairs.Newer.ContainsKey(index))
                    {
                        continue;
                    }

                    var mate = positions[(record.Record.Number, record.Whole)]
                        .Where(position => !pairs.Older.ContainsKey(position)
                            && (pairing == RequirementPairing.Wording || newer[position].Record.SourceId == record.Record.SourceId))
                        .Select(position => (int?)position)
                        .FirstOrDefault();

                    if (mate is { } found)
                    {
                        pairs.Add(index, found, pairing);
                    }
                }
            }
        }

        /// <summary>Pairs the requirements that have the same identifier.</summary>
        /// <param name="older">The requirements of the older revision.</param>
        /// <param name="newer">Those of the newer revision.</param>
        /// <param name="isOneRevision">Whether both sides are the same revision.</param>
        /// <param name="pairs">The pairs there are, where these are added.</param>
        private static void PairByIdentifier(Worded[] older, Worded[] newer, bool isOneRevision, Pairs pairs)
        {
            var positions = newer.Index().ToLookup(entry => entry.Item.Record.SourceId, entry => entry.Index, StringComparer.Ordinal);

            for (var index = 0; index < older.Length; index++)
            {
                var record = older[index];
                var mate = positions[record.Record.SourceId].Where(position => !pairs.Older.ContainsKey(position)).Select(position => (int?)position).FirstOrDefault();

                if (mate is { } found && !pairs.Newer.ContainsKey(index) && !IsUsedAgain(record, newer[found], isOneRevision))
                {
                    pairs.Add(index, found, RequirementPairing.SourceId);
                }
            }
        }

        /// <summary>Whether the newer revision uses the identifier of a requirement for another one.</summary>
        /// <param name="older">The requirement.</param>
        /// <param name="newer">The one with its identifier in the newer revision.</param>
        /// <param name="isOneRevision">Whether both sides are the same revision.</param>
        /// <returns>
        /// <c>true</c> when the source says that it is new, or in one revision when its number is another one, and the wording is
        /// another one too, as it also is when the older one is the placeholder of a deleted requirement. Without a text there is
        /// no wording that says so.
        /// </returns>
        private static bool IsUsedAgain(Worded older, Worded newer, bool isOneRevision) =>
            newer.IsLive
            && (isOneRevision ? older.Record.Number != newer.Record.Number : newer.Record.Change == RequirementChange.Created)
            && older.Length > 0
            && newer.Length > 0
            && Likeness(older, newer) < AlikeWithNumber;

        /// <summary>Pairs the requirements that are left and have a similar wording, the most similar first.</summary>
        /// <param name="older">The requirements of the older revision.</param>
        /// <param name="newer">Those of the newer revision.</param>
        /// <param name="pairs">The pairs there are, where these are added.</param>
        private static void PairByWording(Worded[] older, Worded[] newer, Pairs pairs)
        {
            var left = newer.Index().Where(entry => entry.Item.IsLive && !pairs.Older.ContainsKey(entry.Index)).ToList();
            var alike = older.Index()
                .Where(entry => entry.Item.IsLive && !pairs.Newer.ContainsKey(entry.Index))
                .SelectMany(entry => left.Select(other => (
                    From: entry.Index, To: other.Index, Score: ScoreOf(entry.Item, other.Item))))
                .Where(pair => pair.Score > 0)
                .OrderByDescending(pair => pair.Score)
                .ThenBy(pair => pair.From)
                .ThenBy(pair => pair.To);

            foreach (var (index, mate, _) in alike)
            {
                if (!pairs.Newer.ContainsKey(index) && !pairs.Older.ContainsKey(mate))
                {
                    pairs.Add(index, mate, RequirementPairing.Wording);
                }
            }
        }

        /// <summary>Says how well two requirements fit each other.</summary>
        /// <param name="older">The one.</param>
        /// <param name="newer">The other.</param>
        /// <returns>The score; 0 when they are not alike enough.</returns>
        private static double ScoreOf(Worded older, Worded newer)
        {
            var isSameNumber = older.Record.Number is not null && older.Record.Number == newer.Record.Number;
            var least = isSameNumber ? AlikeWithNumber : Alike;

            // The shorter text cannot make them more alike than this, which spares counting most of them.
            if (2.0 * Math.Min(older.Length, newer.Length) < least * (older.Length + newer.Length))
            {
                return 0;
            }

            var likeness = Likeness(older, newer);

            if (likeness < least)
            {
                return 0;
            }

            return isSameNumber ? likeness + NumberBonus : likeness;
        }

        /// <summary>Says which part of their words two requirements share.</summary>
        /// <param name="older">The one.</param>
        /// <param name="newer">The other.</param>
        /// <returns>From 0, for none, to 1, for all; 0 when there are no words.</returns>
        private static double Likeness(Worded older, Worded newer)
        {
            var shared = older.Words.Sum(word => Math.Min(word.Value, newer.Words.GetValueOrDefault(word.Key)));

            return shared == 0 ? 0 : 2.0 * shared / (older.Length + newer.Length);
        }

        /// <summary>The expression that finds words.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\w+", RegexOptions.CultureInvariant)]
        private static partial Regex Word();

        /// <summary>A requirement with its words.</summary>
        private sealed class Worded
        {
            /// <summary>Initializes a new instance of the <see cref="Worded"/> class.</summary>
            /// <param name="record">The requirement.</param>
            public Worded(RequirementRecord record)
            {
                this.Record = record;
                this.Whole = Whole(record);
                this.Words = Word().Matches(this.Whole.ToLowerInvariant())
                    .CountBy(match => match.Value, StringComparer.Ordinal)
                    .ToDictionary(StringComparer.Ordinal);
                this.Length = this.Words.Values.Sum();
            }

            /// <summary>Gets the requirement.</summary>
            public RequirementRecord Record { get; }

            /// <summary>Gets its text and notes, as they are compared.</summary>
            public string Whole { get; }

            /// <summary>Gets how often each word is in it.</summary>
            public Dictionary<string, int> Words { get; }

            /// <summary>Gets how many words it has.</summary>
            public int Length { get; }

            /// <summary>Gets a value indicating whether it is a requirement, and not the placeholder of a deleted one.</summary>
            public bool IsLive => this.Record.Kind != RequirementKind.Deleted;
        }

        /// <summary>The pairs that were found, by their positions in both revisions.</summary>
        private sealed class Pairs
        {
            /// <summary>Gets the position in the newer revision, by that in the older one.</summary>
            public Dictionary<int, int> Newer { get; } = [];

            /// <summary>Gets the position in the older revision and what paired them, by the position in the newer one.</summary>
            public Dictionary<int, (int Index, RequirementPairing PairedBy)> Older { get; } = [];

            /// <summary>Adds a pair.</summary>
            /// <param name="older">The position in the older revision.</param>
            /// <param name="newer">The position in the newer revision.</param>
            /// <param name="pairedBy">What pairs them.</param>
            public void Add(int older, int newer, RequirementPairing pairedBy)
            {
                this.Newer.Add(older, newer);
                this.Older.Add(newer, (older, pairedBy));
            }
        }
    }
}
