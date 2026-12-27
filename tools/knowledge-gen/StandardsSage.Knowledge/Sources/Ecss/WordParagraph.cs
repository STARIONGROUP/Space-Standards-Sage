// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    /// <summary>
    /// A paragraph of a Word file, as it reads once every tracked change is accepted.
    /// </summary>
    /// <param name="Style">
    /// The name of its style with only the letters and digits, in lower case, such as <c>requirelevel1</c>. The
    /// files write one style in several ways. Empty when it has none.
    /// </param>
    /// <param name="Text">The text, in the form of <see cref="Records.TextForm.Stored"/>.</param>
    /// <param name="IsInTable">Whether it is in a cell of a table.</param>
    public sealed record WordParagraph(string Style, string Text, bool IsInTable)
    {
        /// <summary>
        /// Gets the text with what is raised or lowered written as such, and with a mark such as <c>[formula]</c> for what has
        /// no text; <c>null</c> when that is the same as <see cref="Text"/>.
        /// </summary>
        public string? Written { get; init; }

        /// <summary>
        /// Gets the marks, or the formulas on one line, of the paragraphs right after it that hold nothing else;
        /// <c>null</c> when there are none.
        /// </summary>
        public string? Below { get; init; }

        /// <summary>Gets a value indicating whether the numbering that its style gives is turned off for this paragraph.</summary>
        public bool IsUnnumbered { get; init; }
    }
}
