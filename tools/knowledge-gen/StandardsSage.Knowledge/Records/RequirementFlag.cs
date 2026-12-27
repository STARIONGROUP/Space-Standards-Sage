// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// What the source left incomplete or contradictory about a record, so that a person looks at the
    /// standard itself. The members are in the order they are written in.
    /// </summary>
    public enum RequirementFlag
    {
        /// <summary>The source holds the requirement twice with a difference; the record is the first of the two.</summary>
        [JsonStringEnumMemberName("differing-duplicate")]
        DifferingDuplicate,

        /// <summary>The Word file of the standard has a symbol that the source lacks, or has as another character.</summary>
        [JsonStringEnumMemberName("differing-symbols")]
        DifferingSymbols,

        /// <summary>The source marks the requirement as deleted, but gives its text. It is kept as a live one.</summary>
        [JsonStringEnumMemberName("marked-deleted")]
        MarkedDeleted,

        /// <summary>The source gives no number.</summary>
        [JsonStringEnumMemberName("no-number")]
        NoNumber,

        /// <summary>The source gives no text.</summary>
        [JsonStringEnumMemberName("no-text")]
        NoText,

        /// <summary>Another record of the same standard has the same number.</summary>
        [JsonStringEnumMemberName("shared-number")]
        SharedNumber,
    }
}
