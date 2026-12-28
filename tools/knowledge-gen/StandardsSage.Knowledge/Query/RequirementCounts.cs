// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>How many requirements of a standard differ, by what differs.</summary>
    /// <param name="Added">How many only the newer side has.</param>
    /// <param name="Removed">How many only the older side has.</param>
    /// <param name="Renumbered">How many have another number. Some of them have changed too.</param>
    /// <param name="Changed">How many have another text, other notes or another kind.</param>
    public sealed record RequirementCounts(int Added, int Removed, int Renumbered, int Changed)
    {
        /// <summary>Counts.</summary>
        /// <param name="requirements">What differs, for each requirement.</param>
        /// <returns>The counts.</returns>
        internal static RequirementCounts Of(IEnumerable<IReadOnlyList<RequirementDifference>> requirements)
        {
            var all = requirements.ToList();

            return new RequirementCounts(
                CountOf(RequirementDifference.Added),
                CountOf(RequirementDifference.Removed),
                CountOf(RequirementDifference.Renumbered),
                CountOf(RequirementDifference.Text, RequirementDifference.Notes, RequirementDifference.Kind));

            int CountOf(params RequirementDifference[] differences) => all.Count(each => each.Intersect(differences).Any());
        }
    }
}
