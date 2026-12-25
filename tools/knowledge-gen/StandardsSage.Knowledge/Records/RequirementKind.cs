// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// What a record is, in the vocabulary of its source.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter<RequirementKind>))]
    public enum RequirementKind
    {
        /// <summary>A requirement.</summary>
        [JsonStringEnumMemberName("requirement")]
        Requirement,

        /// <summary>A recommendation.</summary>
        [JsonStringEnumMemberName("recommendation")]
        Recommendation,

        /// <summary>A permission.</summary>
        [JsonStringEnumMemberName("permission")]
        Permission,

        /// <summary>A means of compliance, from ECSS Issue D on.</summary>
        [JsonStringEnumMemberName("means-of-compliance")]
        MeansOfCompliance,

        /// <summary>Guidance, from ECSS Issue D on.</summary>
        [JsonStringEnumMemberName("guidance")]
        Guidance,

        /// <summary>A term the standard defines.</summary>
        [JsonStringEnumMemberName("definition")]
        Definition,

        /// <summary>The placeholder of a requirement that was removed.</summary>
        [JsonStringEnumMemberName("deleted")]
        Deleted,
    }
}
