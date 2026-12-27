// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System.Collections.Generic;

    /// <summary>
    /// What a Word file holds.
    /// </summary>
    /// <param name="Paragraphs">
    /// The paragraphs that hold text, and the numbered headings without any, in the order of the document. Those in a table
    /// are among them.
    /// </param>
    /// <param name="Tables">The tables, in the same order. A table within a table is a part of that one.</param>
    public sealed record WordContent(IReadOnlyList<WordParagraph> Paragraphs, IReadOnlyList<WordTable> Tables);
}
