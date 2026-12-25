// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// What is wrong with a finished review.
    /// </summary>
    public enum ReviewFindingKind
    {
        /// <summary>The item cites another standard, or another revision, than the one under review.</summary>
        [JsonStringEnumMemberName("other-standard")]
        OtherStandard,

        /// <summary>The standard has no such requirement.</summary>
        [JsonStringEnumMemberName("unknown")]
        Unknown,

        /// <summary>The number is that of several requirements.</summary>
        [JsonStringEnumMemberName("ambiguous")]
        Ambiguous,

        /// <summary>The requirement was deleted from the standard, so there is nothing to judge.</summary>
        [JsonStringEnumMemberName("deleted")]
        Deleted,

        /// <summary>The requirement is there, but not in the clauses or of the kinds under review.</summary>
        [JsonStringEnumMemberName("out-of-scope")]
        OutOfScope,

        /// <summary>The requirement already has a verdict.</summary>
        [JsonStringEnumMemberName("duplicate")]
        Duplicate,

        /// <summary>The quotation is not the text of the requirement.</summary>
        [JsonStringEnumMemberName("quote-differs")]
        QuoteDiffers,

        /// <summary>The requirement is in the scope and has no verdict.</summary>
        [JsonStringEnumMemberName("missing")]
        Missing,
    }
}
