// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Search
{
    using System.Collections.Generic;

    /// <summary>The requirements of one revision of a standard in the index.</summary>
    /// <param name="Designation">The standard.</param>
    /// <param name="Documents">Its requirements, in the order of the standard.</param>
    /// <param name="Tables">Its tables and figures in parts; <c>null</c> when no Word file of it was read.</param>
    /// <param name="Definitions">
    /// How many terms each of its definitions has, in the order of the standard; <c>null</c> when no Word file of it was read.
    /// </param>
    internal sealed record IndexedStandard(
        string Designation, IReadOnlyList<IndexedDocument> Documents, IReadOnlyList<IndexedTablePart>? Tables, IReadOnlyList<int>? Definitions);
}
