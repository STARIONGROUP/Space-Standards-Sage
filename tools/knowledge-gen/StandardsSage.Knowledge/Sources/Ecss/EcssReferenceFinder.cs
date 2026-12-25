// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Finds the standards, clauses, annexes and requirements a text points to, and the address of those the
    /// edition holds.
    /// </summary>
    /// <remarks>
    /// References are matched on their wording, so one can be missed or be given to the wrong standard. They
    /// are derived, never normative. Tables and figures are left out: the EARM does not hold them.
    /// </remarks>
    internal sealed partial class EcssReferenceFinder
    {
        /// <summary>A hyphen, in the kinds the EARM has. A stored text has no soft hyphens.</summary>
        private const string Hyphen = @"[-\u2010-\u2013]";

        /// <summary>
        /// The number of a clause or requirement: the clause, for some annexes the clause of the document they
        /// describe, the letter, and an item.
        /// </summary>
        private const string Number =
            @"(?:[A-Z]\.[0-9]+|[0-9]+)(?:\.[0-9]+)*(?:\.?<[0-9]+(?:\.[0-9]+)*>)?(?:[a-z]{1,2}(?![A-Za-z0-9])(?:\.[0-9]+)?)?(?![A-Za-z0-9])";

        /// <summary>An annex, or a clause in one.</summary>
        private const string AnnexNumber =
            @"[A-Z](?:\.[0-9]+)*(?:<[0-9]+(?:\.[0-9]+)*>)?(?:(?<=[0-9>])[a-z]{1,2})?(?![A-Za-z0-9])";

        /// <summary>What stands between two numbers of a list.</summary>
        private const string Separator = @"\s*(?:,|;|/|\band/or\b|\band\b|\bor\b|\bto\b|\bthrough\b|\buntil\b)\s*(?:(?:and|or)\s+)?";

        /// <summary>The edition.</summary>
        private readonly EditionId edition;

        /// <summary>The revisions of each standard, from old to new.</summary>
        private readonly ILookup<string, StandardIndex> standards;

        /// <summary>Initializes a new instance of the <see cref="EcssReferenceFinder"/> class.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standards">The standards of the edition.</param>
        public EcssReferenceFinder(EditionId edition, IEnumerable<StandardIndex> standards)
        {
            this.edition = edition;
            this.standards = standards
                .OrderBy(standard => standard.Designation)
                .ToLookup(standard => standard.Designation.Standard, StringComparer.Ordinal);
        }

        /// <summary>Finds the references of a requirement.</summary>
        /// <param name="own">The standard the requirement is in.</param>
        /// <param name="texts">Its text and notes.</param>
        /// <returns>The references in the order they occur, each once.</returns>
        public IReadOnlyList<Reference> Find(StandardDesignation own, IEnumerable<string> texts)
        {
            var self = this.standards[own.Standard].Single(standard => standard.Designation == own);

            return [.. texts.SelectMany(text => this.Find(self, text)).Distinct()];
        }

        /// <summary>Finds the references in one text.</summary>
        /// <param name="self">The standard the text is in.</param>
        /// <param name="text">The text.</param>
        /// <returns>The references.</returns>
        private IEnumerable<Reference> Find(StandardIndex self, string text)
        {
            var mentions = Standards().Matches(text).Select(match => this.Standard(match))
                .Concat(OtherBodies().Matches(text).Select(match => new Mention(match, true) { Name = match.Value }))
                .Concat(Targets().Matches(text).Select(match => new Mention(match, false)))
                .OrderBy(mention => mention.Match.Index)
                .ToList();

            AssignStandards(mentions, text);

            foreach (var mention in mentions)
            {
                if (mention.IsStandard)
                {
                    yield return new Reference(
                        mention.Name!,
                        mention.Name,
                        mention.Standard is { } standard ? SageAddress.Standard(this.edition, standard.Designation) : null);

                    continue;
                }

                foreach (var (printed, number) in Numbers(mention.Match))
                {
                    yield return new Reference(
                        printed, mention.Name, this.Address(mention.Name is null ? self : mention.Standard, number));
                }
            }
        }

        /// <summary>
        /// Settles which standard each clause belongs to: the one named right after it ("clause 5 of X") or
        /// right before it ("X clause 5"), also through a list ("clause 5 and annex B of X"). Without one, it
        /// is a clause of the standard the text is in.
        /// </summary>
        /// <param name="mentions">The mentions, in the order they occur.</param>
        /// <param name="text">The text.</param>
        private static void AssignStandards(List<Mention> mentions, string text)
        {
            string Between(int index) => text[mentions[index].End..mentions[index + 1].Match.Index];

            for (var index = mentions.Count - 2; index >= 0; index--)
            {
                var (mention, next) = (mentions[index], mentions[index + 1]);

                if (!mention.IsStandard && (next.IsStandard ? Of() : And()).IsMatch(Between(index)))
                {
                    mention.BelongsTo(next);
                }
            }

            for (var index = 1; index < mentions.Count; index++)
            {
                var (previous, mention) = (mentions[index - 1], mentions[index]);

                if (!mention.IsStandard && mention.Name is null
                    && (previous.IsStandard ? Then() : And()).IsMatch(Between(index - 1)))
                {
                    mention.BelongsTo(previous);
                }
            }
        }

        /// <summary>The numbers of a list.</summary>
        /// <param name="match">The match of <see cref="Targets"/>.</param>
        /// <returns>Each as printed, the first with the word before it, and the number itself.</returns>
        private static IEnumerable<(string Printed, string Number)> Numbers(Match match)
        {
            var word = match.Groups["word"].Value;
            var numbers = match.Groups["number"].Captures;

            for (var index = 0; index < numbers.Count; index++)
            {
                var number = numbers[index].Value;

                // A number without a dot is only a clause right after the word, or after a plural. Elsewhere it
                // can be any number, such as a quantity.
                var plain = number.All(char.IsAsciiDigit);
                var clause = word.StartsWith("clause", StringComparison.OrdinalIgnoreCase);

                if (plain && !(clause && (index == 0 || word.EndsWith('s'))))
                {
                    continue;
                }

                yield return (index == 0 ? TextForm.Comparison($"{word} {number}") : number, number);
            }
        }

        /// <summary>The address of a clause or requirement.</summary>
        /// <param name="standard">The standard, or <c>null</c> when the edition does not hold it.</param>
        /// <param name="number">The number as printed.</param>
        /// <returns>The address, or <c>null</c> when the standard has no such clause or requirement.</returns>
        private string? Address(StandardIndex? standard, string number)
        {
            if (standard is null)
            {
                return null;
            }

            var requirement = Item().Replace(number, string.Empty);

            if (standard.Numbers.Contains(requirement))
            {
                return SageAddress.Requirement(this.edition, standard.Designation, requirement);
            }

            // A requirement that is not there is not replaced by its clause.
            return !char.IsAsciiLetterLower(requirement[^1])
                && RequirementNumber.ClauseOf(requirement) is { } clause
                && standard.Clauses.Contains(clause)
                    ? SageAddress.Clause(this.edition, standard.Designation, clause)
                    : null;
        }

        /// <summary>Settles which standard of the edition a mention names.</summary>
        /// <param name="match">The match of <see cref="Standards"/>.</param>
        /// <returns>
        /// The mention. With an issue it is exactly that revision. Without one it is the active revision, or
        /// the newest when none is active.
        /// </returns>
        private Mention Standard(Match match)
        {
            static int Value(Group group) =>
                group.Success ? int.Parse(group.ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture) : 0;

            var revisions = this.standards[TextForm.Comparison(match.Groups["standard"].Value)];

            return new Mention(match, true)
            {
                Name = TextForm.Comparison(match.Value),
                Standard = match.Groups["issue"] is { Success: true } issue
                    ? revisions.FirstOrDefault(standard => standard.Designation.Issue == issue.Value
                        && standard.Designation.Revision == Value(match.Groups["revision"])
                        && standard.Designation.Corrigendum == Value(match.Groups["corrigendum"]))
                    : revisions.LastOrDefault(standard => standard.Status == StandardStatus.Active) ?? revisions.LastOrDefault(),
            };
        }

        /// <summary>An ECSS document. The ones before issue C have no type in their name.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(
            @"\b(?<standard>ECSS" + Hyphen + "[A-Z](?:" + Hyphen + "(?:ST|AS|HB|TM))?" + Hyphen + "[0-9]{2}(?:" + Hyphen + @"[0-9]{2})*)(?![0-9])"
            + @"(?:(?<issue>[A-Z])(?![A-Za-z0-9])(?:[\s-]*Rev\.?\s*(?<revision>[0-9]{1,4}))?(?:[\s-]*Corr\.?\s*(?<corrigendum>[0-9]{1,4}))?)?",
            RegexOptions.CultureInvariant)]
        private static partial Regex Standards();

        /// <summary>A standard of another body.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(
            @"\b(?:ISO/IEC|ISO/TS|EN ISO|ISO|IEC|EN|IEEE|CCSDS|ASTM|IPC|GEIA|ESCC|NASA-[A-Z]+|MIL-[A-Z]+|ESSB)"
            + @"(?:[ -][A-Z]{1,4}[ -]?|[ -])[0-9](?:[\w.:/-]*\w)?",
            RegexOptions.CultureInvariant)]
        private static partial Regex OtherBodies();

        /// <summary>A clause, annex or requirement, or a list of them.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(
            @"\b(?:(?<word>[Aa]nnex(?:es)?|ANNEX)\s+(?<number>" + AnnexNumber + ")(?:" + Separator + "(?<number>" + AnnexNumber + "))*"
            + @"|(?<word>[Cc]lauses?|[Rr]equirements?|moved to|covered by|modified in|replaced by)\s+(?<number>" + Number + ")(?:" + Separator + "(?<number>" + Number + "))*)",
            RegexOptions.CultureInvariant)]
        private static partial Regex Targets();

        /// <summary>The item at the end of a reference to a part of a requirement, such as the 3 of <c>5.2a.3</c>.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"(?<=[a-z])\.[0-9]+\z", RegexOptions.CultureInvariant)]
        private static partial Regex Item();

        /// <summary>What stands between a clause and the standard after it that it belongs to.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\A\s*(?:of|in|from)\s+(?:the\s+)?(?:standard\s+)?\z", RegexOptions.CultureInvariant)]
        private static partial Regex Of();

        /// <summary>What stands between a standard and the clause after it.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\A[\s,:(]*\z", RegexOptions.CultureInvariant)]
        private static partial Regex Then();

        /// <summary>What stands between two clauses of one list.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\A\s*(?:,|,?\s*(?:and|or))\s*\z", RegexOptions.CultureInvariant)]
        private static partial Regex And();

        /// <summary>A standard, or a list of clauses, that a text mentions.</summary>
        /// <param name="match">Where it is.</param>
        /// <param name="isStandard">Whether it is a standard.</param>
        private sealed class Mention(Match match, bool isStandard)
        {
            /// <summary>Gets where it is.</summary>
            public Match Match { get; } = match;

            /// <summary>Gets a value indicating whether it is a standard.</summary>
            public bool IsStandard { get; } = isStandard;

            /// <summary>Gets the index after its last character.</summary>
            public int End => this.Match.Index + this.Match.Length;

            /// <summary>Gets or sets the standard as printed; <c>null</c> for a clause of the standard the text is in.</summary>
            public string? Name { get; set; }

            /// <summary>Gets or sets the standard, when the edition holds it.</summary>
            public StandardIndex? Standard { get; set; }

            /// <summary>Makes a clause one of the standard another mention is, or belongs to.</summary>
            /// <param name="other">The other mention.</param>
            public void BelongsTo(Mention other) => (this.Name, this.Standard) = (other.Name, other.Standard);
        }
    }
}
