// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// What is known to be wrong with the hits of a search.
    /// </summary>
    public enum SearchCoverage
    {
        /// <summary>A standard or abbreviation that was asked for is in none of the hits.</summary>
        [JsonStringEnumMemberName("weak")]
        Weak,

        /// <summary>Nothing matches.</summary>
        [JsonStringEnumMemberName("none")]
        None,
    }
}
