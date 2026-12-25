// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Generation
{
    /// <summary>What one generator did within a build.</summary>
    /// <param name="Artifact">The generator's <see cref="ISageGenerator.Artifact"/>.</param>
    /// <param name="Result">What it wrote, or why it was skipped.</param>
    public sealed record ArtifactBuild(string Artifact, GenerationResult Result);
}
