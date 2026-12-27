// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Search
{
    using System;
    using System.Collections.Frozen;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;
    using System.Threading;

    using Snowball;

    /// <summary>
    /// Splits a text into the terms that are indexed. A question is split in the same way, so what matters is
    /// that two spellings of a word give one term, not that the term is a good word.
    /// </summary>
    internal static partial class Tokenizer
    {
        /// <summary>Words that say nothing about a topic.</summary>
        private static readonly FrozenSet<string> Ignored = FrozenSet.Create(
            StringComparer.Ordinal,
            "a", "an", "and", "any", "are", "as", "at", "be", "been", "being", "but", "by", "can", "do", "does", "each", "for",
            "from", "has", "have", "how", "i", "if", "in", "into", "is", "it", "its", "may", "must", "no", "not", "of", "on", "or",
            "s", "shall", "should", "so", "such", "than", "that", "the", "their", "them", "then", "there", "these", "they", "this",
            "those", "to", "was", "were", "what", "when", "where", "which", "who", "will", "with", "would");

        /// <summary>
        /// Parts of words that have two spellings, and the one that is indexed. The standards mix them, and a
        /// question can have either. Left out are pairs that can differ in meaning, such as "program" and "programme",
        /// "meter" and "metre", "gray" and "grey", "draft" and "draught", "fuse" and "fuze", "mat" and "matte".
        /// </summary>
        /// <remarks>
        /// They are replaced in this order, wherever they are in a word. That can give a form that is no word, such
        /// as "sise", which does no harm: it is the same in the index and in a question.
        /// </remarks>
        private static readonly (string From, string To)[] Spellings =
        [
            ("iz", "is"), ("analyz", "analys"), ("catalyz", "catalys"),
            ("behavior", "behaviour"), ("color", "colour"), ("favor", "favour"), ("labor", "labour"),
            ("neighbor", "neighbour"), ("odor", "odour"), ("rigor", "rigour"), ("vapor", "vapour"),
            ("centered", "centred"), ("centering", "centring"), ("center", "centre"), ("fiber", "fibre"),
            ("kilometer", "kilometre"), ("centimeter", "centimetre"), ("millimeter", "millimetre"), ("nanometer", "nanometre"),
            ("maneuver", "manoeuvre"), ("manoeuver", "manoeuvre"), ("aluminum", "aluminium"), ("cesium", "caesium"),
            ("sulf", "sulph"), ("chlorethylene", "chloroethylene"), ("fluorethylene", "fluoroethylene"),
            ("defense", "defence"), ("licens", "licenc"), ("practis", "practic"),
            ("judgment", "judgement"), ("acknowledgment", "acknowledgement"),
            ("analogue", "analog"), ("cataloguing", "cataloging"), ("catalogue", "catalog"), ("dialogue", "dialog"),
            ("cancell", "cancel"), ("channell", "channel"), ("fuell", "fuel"), ("labell", "label"), ("levell", "level"),
            ("metalis", "metallis"), ("modell", "model"), ("signall", "signal"), ("travell", "travel"),
            ("biass", "bias"), ("focuss", "focus"),
            ("adaptor", "adapter"), ("convertor", "converter"), ("multiplexor", "multiplexer"),
            ("moveabl", "movabl"), ("useabl", "usabl"), ("glueing", "gluing"), ("queued", "queue"), ("queuing", "queueing"),
            ("artifact", "artefact"), ("aesthet", "esthet"), ("aeroplane", "airplane"), ("ambiance", "ambience"),
            ("connexion", "connection"), ("inflexion", "inflection"), ("despatch", "dispatch"), ("enquir", "inquir"),
            ("imbedd", "embedd"), ("mold", "mould"), ("mustache", "moustache"), ("synthetis", "synthesis"),
        ];

        /// <summary>
        /// Whole words, in the singular, that have two spellings. As a part of a word they would change other words.
        /// </summary>
        /// <remarks>
        /// "Buse" and "buss" are what is left of "buses" and "busses" without the plural ending.
        /// </remarks>
        private static readonly FrozenDictionary<string, string> WholeWords = new Dictionary<string, string>
        {
            ["aging"] = "ageing",
            ["amongst"] = "among",
            ["buse"] = "bus",
            ["buss"] = "bus",
            ["disk"] = "disc",
            ["fecal"] = "faecal",
            ["fece"] = "faece",
            ["feedthru"] = "feedthrough",
            ["gage"] = "gauge",
            ["gramme"] = "gram",
            ["imbed"] = "embed",
            ["kilogramme"] = "kilogram",
            ["learnt"] = "learned",
            ["liter"] = "litre",
            ["milligramme"] = "milligram",
            ["nett"] = "net",
            ["picogramme"] = "picogram",
            ["spilt"] = "spilled",
            ["synch"] = "sync",
            ["thru"] = "through",
        }.ToFrozenDictionary(StringComparer.Ordinal);

        /// <summary>Takes the endings off a word. It keeps the word it works on, so each thread has its own.</summary>
        private static readonly ThreadLocal<EnglishStemmer> Stemmer = new(() => new EnglishStemmer());

        /// <summary>Gives the terms of a text, in order.</summary>
        /// <param name="text">The text.</param>
        /// <returns>
        /// The terms. The name of a standard is one term, without its issue. A word with a hyphen gives its parts
        /// and the parts joined, so "on-board" is found by "onboard".
        /// </returns>
        public static IEnumerable<SearchTerm> Terms(string text)
        {
            foreach (Match match in Word().Matches(text))
            {
                if (match.Groups["standard"] is { Success: true } standard)
                {
                    yield return new SearchTerm(Hyphen().Replace(standard.Value, "-").ToLowerInvariant(), match.Value, match.Index, true);

                    continue;
                }

                var parts = match.Groups["part"].Captures;

                foreach (Capture part in parts)
                {
                    if (TermOf(part.Value) is { } term)
                    {
                        yield return new SearchTerm(term, part.Value, part.Index, false);
                    }
                }

                if (parts.Count > 1 && TermOf(Hyphen().Replace(match.Value, string.Empty)) is { } joined)
                {
                    yield return new SearchTerm(joined, match.Value, match.Index, false);
                }
            }
        }

        /// <summary>
        /// Gives one form for the spellings of a word and for its plural. Unlike a term, it keeps words apart that only have the
        /// same stem, such as "contaminant" and "contamination".
        /// </summary>
        /// <param name="word">The word, in lower case.</param>
        /// <returns>The form.</returns>
        public static string FormOf(string word)
        {
            // The spelling first, so the plural of either spelling is recognised.
            var form = Singular(Spellings.Aggregate(
                word, (spelled, pair) => spelled.Replace(pair.From, pair.To, StringComparison.Ordinal)));

            return WholeWords.GetValueOrDefault(form, form);
        }

        /// <summary>Makes the term of a word.</summary>
        /// <param name="word">The word.</param>
        /// <returns>The term, or <c>null</c> when the word is ignored.</returns>
        private static string? TermOf(string word)
        {
            // One form for the signs that Unicode has twice, such as µ, and an ordinary digit for a raised one.
            var lower = word.ToLowerInvariant().Normalize(NormalizationForm.FormKC);

            return Ignored.Contains(lower) ? null : Stem(FormOf(lower));
        }

        /// <summary>Turns a plural into its singular, in the regular cases.</summary>
        /// <param name="word">The word, in lower case.</param>
        /// <returns>The singular, or the word itself.</returns>
        private static string Singular(string word)
        {
            bool Ends(string ending) => word.EndsWith(ending, StringComparison.Ordinal);

            if (word.Length <= 3 || !Ends("s") || Ends("ss") || Ends("us") || Ends("is"))
            {
                return word;
            }

            if (Ends("ies"))
            {
                return $"{word[..^3]}y";
            }

            if (Ends("yses"))
            {
                return $"{word[..^2]}is";
            }

            return Ends("sses") || Ends("xes") || Ends("ches") || Ends("shes") ? word[..^2] : word[..^1];
        }

        /// <summary>
        /// Gives the stem of a word, so that "accept", "accepted" and "acceptance" are one term. A stem need not
        /// be a word.
        /// </summary>
        /// <param name="word">The word, in lower case.</param>
        /// <returns>The stem, or the word itself when it has anything but the letters of English.</returns>
        private static string Stem(string word) => word.All(char.IsAsciiLetterLower) ? Stemmer.Value!.Stem(word) : word;

        /// <summary>
        /// The name of a standard, with at least two hyphens and a number, or a word. A number keeps its dots, so
        /// a clause number stays in one piece.
        /// </summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(
            @"(?<![\p{L}\p{N}])(?:(?<standard>[A-Za-z]{2,}(?:[-\u2010-\u2013][A-Za-z0-9]+)+[-\u2010-\u2013][0-9]+)[A-Za-z]?(?![\p{L}\p{N}])"
            + @"|(?<part>[0-9]+(?:\.[0-9]+)+[a-z]?(?![\p{L}\p{N}])|[\p{L}\p{N}]+)(?:[-\u2010\u2011](?<part>[\p{L}\p{N}]+))*)",
            RegexOptions.CultureInvariant)]
        private static partial Regex Word();

        /// <summary>A hyphen, in the kinds the standards have.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"[-\u2010-\u2013]", RegexOptions.CultureInvariant)]
        private static partial Regex Hyphen();
    }
}
