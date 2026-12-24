// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// What the source says its revision did to a requirement.
    /// </summary>
    public enum RequirementChange
    {
        /// <summary>The requirement is new.</summary>
        [JsonStringEnumMemberName("created")]
        Created,

        /// <summary>Nothing changed.</summary>
        [JsonStringEnumMemberName("unchanged")]
        Unchanged,

        /// <summary>What is required changed.</summary>
        [JsonStringEnumMemberName("normative-change")]
        NormativeChange,

        /// <summary>The wording changed, not what is required.</summary>
        [JsonStringEnumMemberName("informative-change")]
        InformativeChange,

        /// <summary>The requirement was removed.</summary>
        [JsonStringEnumMemberName("deleted")]
        Deleted,
    }
}
