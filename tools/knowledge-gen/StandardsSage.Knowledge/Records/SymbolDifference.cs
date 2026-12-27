// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    /// <summary>
    /// A place where the Word file of a standard has a symbol that the source of its requirements lacks, or has as another
    /// character. Both are given with a few words around them.
    /// </summary>
    /// <param name="Source">What the source of the requirements has, such as <c>at least 5 MW</c>.</param>
    /// <param name="Word">What the Word file has there, such as <c>at least 5 MΩ</c>.</param>
    public sealed record SymbolDifference(string Source, string Word);
}
