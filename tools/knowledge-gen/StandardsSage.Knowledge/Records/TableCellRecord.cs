// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// A cell of a table.
    /// </summary>
    public sealed record TableCellRecord
    {
        /// <summary>
        /// Gets the text, verbatim, with a new line between paragraphs. What is raised or lowered is written with the
        /// characters for it, or after a <c>^</c> or <c>_</c>. A mark such as <c>[picture]</c> stands for what has no text.
        /// </summary>
        public required string Text { get; init; }

        /// <summary>Gets how many columns the cell covers; <c>null</c> for one.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Columns { get; init; }

        /// <summary>Gets how many rows the cell covers; <c>null</c> for one.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Rows { get; init; }
    }
}
