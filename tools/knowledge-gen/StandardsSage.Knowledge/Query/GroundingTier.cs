// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// How far an answer can be trusted to be the standard's own words.
    /// </summary>
    public enum GroundingTier
    {
        /// <summary>Verbatim text of a standard. It is quoted, with its citation.</summary>
        [JsonStringEnumMemberName("NORMATIVE")]
        Normative,

        /// <summary>Computed by Sage, such as an outline or a count. It is presented as derived.</summary>
        [JsonStringEnumMemberName("DERIVED")]
        Derived,
    }
}
