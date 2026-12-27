// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    /// <summary>
    /// A numbered heading of a Word file.
    /// </summary>
    /// <param name="Place">The place of its paragraph, counted from 0.</param>
    /// <param name="Number">The number as the EARM writes it; <c>null</c> when it is uncertain.</param>
    /// <param name="IsConfirmed">Whether requirements confirm the number.</param>
    public sealed record WordClause(int Place, string? Number, bool IsConfirmed);
}
