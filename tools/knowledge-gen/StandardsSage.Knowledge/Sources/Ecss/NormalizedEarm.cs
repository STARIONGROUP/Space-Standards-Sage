// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System.Collections.Generic;

    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Records;

    /// <summary>The records made from an EARM.</summary>
    /// <param name="Standards">The standards.</param>
    /// <param name="Requirements">The requirements of each standard, in the order of <paramref name="Standards"/>.</param>
    /// <param name="Report">What became of every row.</param>
    public sealed record NormalizedEarm(
        StandardsDocument Standards, IReadOnlyList<RequirementsDocument> Requirements, GenerationReport Report);
}
