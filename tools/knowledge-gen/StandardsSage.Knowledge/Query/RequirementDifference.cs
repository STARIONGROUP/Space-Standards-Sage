// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// What differs between a requirement in two revisions of a standard, or in one revision of two editions. Several can hold at
    /// once, such as a new number and another text.
    /// </summary>
    public enum RequirementDifference
    {
        /// <summary>Only the newer side has the requirement.</summary>
        [JsonStringEnumMemberName("added")]
        Added,

        /// <summary>Only the older side has the requirement, or the newer one has just a placeholder for it.</summary>
        [JsonStringEnumMemberName("removed")]
        Removed,

        /// <summary>The number is another one.</summary>
        [JsonStringEnumMemberName("renumbered")]
        Renumbered,

        /// <summary>The text is another one.</summary>
        [JsonStringEnumMemberName("text")]
        Text,

        /// <summary>The notes are other ones.</summary>
        [JsonStringEnumMemberName("notes")]
        Notes,

        /// <summary>The kind is another one, such as a recommendation that became a requirement.</summary>
        [JsonStringEnumMemberName("kind")]
        Kind,

        /// <summary>
        /// The source says that the revision changed what is required, or deleted it, but nothing differs here. A table or clause it
        /// refers to can have changed. An informative change without a difference is not told: that is nearly always a note that was
        /// moved.
        /// </summary>
        [JsonStringEnumMemberName("marked-only")]
        MarkedOnly,
    }
}
