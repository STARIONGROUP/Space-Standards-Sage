// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Generation
{
    using System.Collections.Generic;

    using StandardsSage.Knowledge.Editions;

    /// <summary>What one run of <see cref="ISageBuilder.BuildAsync"/> did.</summary>
    /// <param name="Edition">The edition.</param>
    /// <param name="Artifacts">What each artifact did, in the order run.</param>
    /// <param name="Refusal">The generator that refused and stopped the run, or <c>null</c>.</param>
    public sealed record SageBuild(EditionId Edition, IReadOnlyList<ArtifactBuild> Artifacts, ArtifactRefusal? Refusal);
}
