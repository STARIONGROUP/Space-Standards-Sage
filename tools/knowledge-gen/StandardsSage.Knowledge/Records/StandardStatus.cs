// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// Whether a revision of a standard is the one in force.
    /// </summary>
    public enum StandardStatus
    {
        /// <summary>The revision is in force.</summary>
        [JsonStringEnumMemberName("active")]
        Active,

        /// <summary>The revision was replaced or withdrawn.</summary>
        [JsonStringEnumMemberName("superseded")]
        Superseded,
    }
}
