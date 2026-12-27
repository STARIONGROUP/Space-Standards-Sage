// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// What a <see cref="TableRecord"/> is.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter<TableKind>))]
    public enum TableKind
    {
        /// <summary>A table.</summary>
        [JsonStringEnumMemberName("table")]
        Table,

        /// <summary>A figure, of which only the number and the caption are known.</summary>
        [JsonStringEnumMemberName("figure")]
        Figure,
    }
}
