// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Generation
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    using StandardsSage.Knowledge.Editions;

    /// <summary>
    /// Produces one artifact of the knowledge base for one edition. No generator writes a file of another.
    /// </summary>
    /// <remarks>
    /// Registered as a collection, so generating everything is a loop over <see cref="Order"/> rather than a
    /// list of calls each caller has to keep in step.
    /// </remarks>
    public interface ISageGenerator
    {
        /// <summary>Gets what this generator produces, such as <c>requirements</c>.</summary>
        string Artifact { get; }

        /// <summary>
        /// Gets where this generator sits in a full run, lowest first. The values are spaced, so an artifact
        /// can be added between two others.
        /// </summary>
        int Order { get; }

        /// <summary>Generates the artifact for an edition.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="cancellationToken">Cancels the generation.</param>
        /// <returns>
        /// What was written, or why nothing was: inputs that are absent are a
        /// <see cref="GenerationOutcome.Skipped"/> result.
        /// </returns>
        /// <exception cref="GenerationRefusedException">
        /// The inputs are there, but the output would be wrong.
        /// </exception>
        Task<GenerationResult> GenerateAsync(EditionId edition, CancellationToken cancellationToken = default);
    }
}
