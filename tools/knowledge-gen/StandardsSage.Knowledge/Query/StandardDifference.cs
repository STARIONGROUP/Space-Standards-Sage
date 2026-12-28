// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// What differs between a revision of a standard in two editions. The last two can hold at once.
    /// </summary>
    public enum StandardDifference
    {
        /// <summary>Only the newer edition has the revision.</summary>
        [JsonStringEnumMemberName("added")]
        Added,

        /// <summary>Only the older edition has the revision.</summary>
        [JsonStringEnumMemberName("removed")]
        Removed,

        /// <summary>The status is another one, such as a revision that was superseded in between.</summary>
        [JsonStringEnumMemberName("status")]
        Status,

        /// <summary>Some of its requirements differ, although it is the same revision.</summary>
        [JsonStringEnumMemberName("requirements")]
        Requirements,
    }
}
