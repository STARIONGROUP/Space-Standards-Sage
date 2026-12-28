// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// What tells that two requirements of two revisions or editions are the same one.
    /// </summary>
    public enum RequirementPairing
    {
        /// <summary>The identifier that the source gives it.</summary>
        [JsonStringEnumMemberName("source-id")]
        SourceId,

        /// <summary>
        /// The wording, since the source gives it another identifier. That is an inference, and it can be wrong.
        /// </summary>
        [JsonStringEnumMemberName("wording")]
        Wording,
    }
}
