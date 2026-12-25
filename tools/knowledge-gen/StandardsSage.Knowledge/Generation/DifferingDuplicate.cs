// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Generation
{
    using System.Collections.Generic;

    /// <summary>
    /// Two rows of one requirement that say something different. The first became the record; this tells
    /// where to read the other.
    /// </summary>
    /// <param name="Designation">The standard.</param>
    /// <param name="SourceId">The identifier the rows share.</param>
    /// <param name="Kept">The row that became the record, as sheet and number.</param>
    /// <param name="Merged">The row that did not, as sheet and number.</param>
    /// <param name="Differs">What differs: <c>type</c>, <c>change</c>, <c>text</c> or <c>notes</c>.</param>
    public sealed record DifferingDuplicate(
        string Designation, string SourceId, string Kept, string Merged, IReadOnlyList<string> Differs);
}
