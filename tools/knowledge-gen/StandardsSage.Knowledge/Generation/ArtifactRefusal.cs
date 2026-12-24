// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Generation
{
    /// <summary>A generator that refused, because its output would have been wrong.</summary>
    /// <param name="Artifact">The generator's <see cref="ISageGenerator.Artifact"/>.</param>
    /// <param name="Reason">Why, as the generator said it.</param>
    public sealed record ArtifactRefusal(string Artifact, string Reason);
}
