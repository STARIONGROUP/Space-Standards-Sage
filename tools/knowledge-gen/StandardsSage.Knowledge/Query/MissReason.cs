// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// What a query did not find.
    /// </summary>
    public enum MissReason
    {
        /// <summary>The edition is not installed, or none is.</summary>
        [JsonStringEnumMemberName("edition")]
        Edition,

        /// <summary>The edition holds no such standard.</summary>
        [JsonStringEnumMemberName("standard")]
        Standard,

        /// <summary>The edition holds the standard, but not that issue or revision, or no other one to compare it with.</summary>
        [JsonStringEnumMemberName("revision")]
        Revision,

        /// <summary>The standard has no requirement with that number or identifier.</summary>
        [JsonStringEnumMemberName("number")]
        Number,

        /// <summary>The standard has no such clause or annex with requirements.</summary>
        [JsonStringEnumMemberName("clause")]
        Clause,

        /// <summary>The standard has no such table or figure, or it has not so many rows.</summary>
        [JsonStringEnumMemberName("table")]
        Table,

        /// <summary>The term is not defined by the standard, or by any.</summary>
        [JsonStringEnumMemberName("term")]
        Term,

        /// <summary>No standard is of the branch or discipline a search is limited to.</summary>
        [JsonStringEnumMemberName("filter")]
        Filter,

        /// <summary>The cursor is not one of the checklist or comparison that is asked for.</summary>
        [JsonStringEnumMemberName("cursor")]
        Cursor,

        /// <summary>The text is not an address.</summary>
        [JsonStringEnumMemberName("address")]
        Address,
    }
}
