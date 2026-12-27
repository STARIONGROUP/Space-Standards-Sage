// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System.IO;

    /// <summary>
    /// Reads a Word file. It knows how Word writes a document, and nothing of what a standard looks like.
    /// </summary>
    public interface IWordReader
    {
        /// <summary>Reads the paragraphs and the tables, in the order of the document.</summary>
        /// <param name="file">The file, in the newer format of Word (<c>.docx</c>).</param>
        /// <returns>
        /// What it holds, with every tracked change accepted. A cross-reference gives the text it shows.
        /// </returns>
        /// <exception cref="SourceRefusedException">It is not a Word file, or it is damaged.</exception>
        WordContent Read(FileInfo file);
    }
}
