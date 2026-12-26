// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// The clauses and annexes of a standard, worked out from its requirements.
    /// </summary>
    internal sealed class Outline
    {
        /// <summary>The clauses with what they hold, by number.</summary>
        private readonly SortedDictionary<string, OutlineClause> clauses = new(NumberOrder.Instance);

        /// <summary>The requirements in the body that refer to each annex.</summary>
        private readonly ILookup<string, string> references;

        /// <summary>Initializes a new instance of the <see cref="Outline"/> class.</summary>
        /// <param name="standard">The standard.</param>
        /// <param name="document">Its requirements, with the titles of its clauses.</param>
        public Outline(StandardDesignation standard, RequirementsDocument document)
        {
            var requirements = document.Requirements;
            var titles = document.Clauses.ToDictionary(clause => clause.Number, clause => clause.Title, StringComparer.Ordinal);

            foreach (var requirement in requirements)
            {
                var deleted = requirement.Kind == RequirementKind.Deleted;

                for (var clause = requirement.Clause; clause is not null; clause = RequirementNumber.ParentOf(clause))
                {
                    var counted = this.clauses.GetValueOrDefault(clause, new OutlineClause(clause, titles.GetValueOrDefault(clause), 0, 0));

                    this.clauses[clause] = deleted
                        ? counted with { Deleted = counted.Deleted + 1 }
                        : counted with { Requirements = counted.Requirements + 1 };
                }
            }

            this.references = requirements
                .Where(requirement => requirement.Kind != RequirementKind.Deleted
                    && requirement.Clause is { } clause && !IsAnnex(clause))
                .SelectMany(
                    requirement => requirement.References
                        .Select(reference => AnnexOf(standard, reference))
                        .OfType<string>()
                        .Distinct(),
                    (requirement, annex) => (Annex: annex, requirement.Number))
                .Distinct()
                .ToLookup(reference => reference.Annex, reference => reference.Number!, StringComparer.Ordinal);
        }

        /// <summary>Gets every clause and annex, with the clauses above those that hold requirements.</summary>
        public IReadOnlyCollection<string> Numbers => this.clauses.Keys;

        /// <summary>Gets the clauses of the body.</summary>
        public IReadOnlyList<OutlineClause> Clauses => [.. this.clauses.Values.Where(clause => !IsAnnex(clause.Number))];

        /// <summary>Gets the annexes.</summary>
        public IReadOnlyList<OutlineAnnex> Annexes =>
        [
            .. this.clauses.Values
                .Where(clause => IsAnnex(clause.Number) && RequirementNumber.ParentOf(clause.Number) is null)
                .Select(annex => new OutlineAnnex(
                    annex.Number,
                    annex.Title,
                    annex.Requirements,
                    annex.Deleted,
                    [.. this.references[annex.Number]],
                    [
                        .. this.clauses.Values.Where(clause =>
                            clause != annex && RequirementNumber.IsWithin(clause.Number, annex.Number)),
                    ])),
        ];

        /// <summary>Whether a clause is an annex or in one.</summary>
        /// <param name="clause">The clause.</param>
        /// <returns><c>true</c> when it starts with a letter.</returns>
        private static bool IsAnnex(string clause) => char.IsAsciiLetterUpper(clause[0]);

        /// <summary>The annex a reference points to, or into.</summary>
        /// <param name="standard">The standard the reference is in.</param>
        /// <param name="reference">The reference.</param>
        /// <returns>The letter; <c>null</c> when it is not an annex of <paramref name="standard"/>.</returns>
        private static string? AnnexOf(StandardDesignation standard, Reference reference) =>
            SageAddress.TryParse(reference.Address, out var address)
            && address.Designation == standard
            && RequirementNumber.ClauseOf(address.Target) is { } clause
            && IsAnnex(clause)
                ? clause.Split('.')[0]
                : null;
    }
}
