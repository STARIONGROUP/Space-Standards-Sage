// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using StandardsSage.Knowledge.Records;

    /// <summary>A requirement in a list, without its text.</summary>
    /// <param name="Number">The number.</param>
    /// <param name="SourceId">The source's own identifier.</param>
    /// <param name="Kind">What it is.</param>
    public sealed record ListedRequirement(string Number, string SourceId, RequirementKind Kind);
}
