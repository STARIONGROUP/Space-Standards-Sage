// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    /// <summary>Where an answer comes from.</summary>
    /// <param name="Tier">How far it can be trusted to be the standard's own words.</param>
    /// <param name="Edition">The edition that answered.</param>
    /// <param name="Source">The generated file that was read, relative to the home folder, with <c>/</c> separators.</param>
    public sealed record Grounding(GroundingTier Tier, string Edition, string Source);
}
