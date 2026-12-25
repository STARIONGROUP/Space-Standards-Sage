// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Search
{
    /// <summary>A term in a text.</summary>
    /// <param name="Value">The form that is indexed and looked up.</param>
    /// <param name="Text">The word as it is written.</param>
    /// <param name="Index">Where the word starts.</param>
    /// <param name="IsDesignation">Whether it names a standard.</param>
    internal sealed record SearchTerm(string Value, string Text, int Index, bool IsDesignation);
}
