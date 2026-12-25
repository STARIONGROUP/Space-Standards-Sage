// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Generation
{
    /// <summary>What became of the rows of one standard.</summary>
    /// <param name="Designation">The standard.</param>
    /// <param name="Counts">The counts.</param>
    public sealed record StandardCounts(string Designation, GenerationCounts Counts);
}
