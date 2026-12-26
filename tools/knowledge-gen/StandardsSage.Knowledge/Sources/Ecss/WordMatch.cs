// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// A requirement and where it is in the Word file.
    /// </summary>
    /// <param name="Requirement">The requirement.</param>
    /// <param name="Paragraph">The place of its first paragraph, counted from 0.</param>
    /// <param name="Kind">What tells that they belong together.</param>
    public sealed record WordMatch(RequirementRecord Requirement, int Paragraph, WordMatchKind Kind);
}
