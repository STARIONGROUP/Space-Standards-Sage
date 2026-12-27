// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Search
{
    /// <summary>A few rows of a table in the index, with its caption and headings. A large table has several parts.</summary>
    /// <param name="Table">The position of the table in its standard.</param>
    /// <param name="Length">How many terms the part has.</param>
    internal sealed record IndexedTablePart(int Table, int Length);
}
