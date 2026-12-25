// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// Which standards are searched or listed, by their status.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter<SearchStatus>))]
    public enum SearchStatus
    {
        /// <summary>The standards in force.</summary>
        [JsonStringEnumMemberName("active")]
        Active,

        /// <summary>The superseded ones.</summary>
        [JsonStringEnumMemberName("superseded")]
        Superseded,

        /// <summary>All of them.</summary>
        [JsonStringEnumMemberName("any")]
        Any,
    }
}
