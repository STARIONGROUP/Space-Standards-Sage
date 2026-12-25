// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// What a search is limited to. What is left out limits nothing, except that superseded standards are
    /// only searched when asked for.
    /// </summary>
    public sealed record SearchFilter
    {
        /// <summary>
        /// Gets the standard, with or without its issue and revision. One revision of it is searched: the one
        /// that answers a lookup of the same name.
        /// </summary>
        public string? Standard { get; init; }

        /// <summary>Gets the branch, such as <c>E</c>.</summary>
        public string? Branch { get; init; }

        /// <summary>Gets the discipline, such as <c>E-10</c>.</summary>
        public string? Discipline { get; init; }

        /// <summary>Gets the kind of requirement.</summary>
        public RequirementKind? Kind { get; init; }

        /// <summary>
        /// Gets the status of the standards; <c>null</c> for the active ones. It cannot be combined with
        /// <see cref="Standard"/>, which already settles the revision.
        /// </summary>
        public SearchStatus? Status { get; init; }
    }
}
