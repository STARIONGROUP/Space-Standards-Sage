// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// What kind of thing an address names.
    /// </summary>
    public enum SageAddressKind
    {
        /// <summary>A standard.</summary>
        [JsonStringEnumMemberName("standard")]
        Standard,

        /// <summary>A requirement, by its number.</summary>
        [JsonStringEnumMemberName("requirement")]
        Requirement,

        /// <summary>Exactly one record, by the identifier of the source.</summary>
        [JsonStringEnumMemberName("source-id")]
        SourceId,

        /// <summary>A clause or annex.</summary>
        [JsonStringEnumMemberName("clause")]
        Clause,

        /// <summary>A definition.</summary>
        [JsonStringEnumMemberName("definition")]
        Definition,

        /// <summary>A table.</summary>
        [JsonStringEnumMemberName("table")]
        Table,

        /// <summary>A figure. It can have the same number as a table.</summary>
        [JsonStringEnumMemberName("figure")]
        Figure,
    }
}
