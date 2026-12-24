// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System;

    using StandardsSage.Knowledge.Editions;

    /// <summary>
    /// Writes the <c>standardssage://</c> addresses. Each says what kind of thing it names.
    /// </summary>
    public static class SageAddress
    {
        /// <summary>What every address starts with.</summary>
        private const string Scheme = "standardssage://";

        /// <summary>The address of a standard.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The address.</returns>
        public static string Standard(EditionId edition, StandardDesignation standard) => $"{Scheme}{edition}/{standard}";

        /// <summary>The address of a requirement, by the number people cite.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <param name="number">The number.</param>
        /// <returns>The address.</returns>
        public static string Requirement(EditionId edition, StandardDesignation standard, string number) =>
            $"{Standard(edition, standard)}/req/{Uri.EscapeDataString(number)}";

        /// <summary>The address of a clause or annex.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <param name="clause">The clause.</param>
        /// <returns>The address.</returns>
        public static string Clause(EditionId edition, StandardDesignation standard, string clause) =>
            $"{Standard(edition, standard)}/clause/{Uri.EscapeDataString(clause)}";
    }
}
