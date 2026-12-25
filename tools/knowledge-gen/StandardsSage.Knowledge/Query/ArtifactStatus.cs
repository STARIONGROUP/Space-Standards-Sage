// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    /// <summary>Whether an artifact of an edition is there.</summary>
    /// <param name="Artifact">The artifact, such as <c>search-index</c>.</param>
    /// <param name="IsGenerated">Whether it was generated.</param>
    public sealed record ArtifactStatus(string Artifact, bool IsGenerated);
}
