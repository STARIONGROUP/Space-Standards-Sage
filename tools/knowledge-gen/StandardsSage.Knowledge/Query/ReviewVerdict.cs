// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// What a review says of one requirement.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter<ReviewVerdict>))]
    public enum ReviewVerdict
    {
        /// <summary>The evidence shows that it is met.</summary>
        [JsonStringEnumMemberName("met")]
        Met,

        /// <summary>Some of what it asks for is there.</summary>
        [JsonStringEnumMemberName("partly-met")]
        PartlyMet,

        /// <summary>The evidence is absent or contradicts it.</summary>
        [JsonStringEnumMemberName("not-met")]
        NotMet,

        /// <summary>It cannot be judged from what was given.</summary>
        [JsonStringEnumMemberName("cannot-tell")]
        CannotTell,

        /// <summary>The project's baseline marks it as deleted.</summary>
        [JsonStringEnumMemberName("not-applicable")]
        NotApplicable,
    }
}
