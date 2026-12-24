// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Generation
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Progress;

    /// <summary>
    /// Runs the generators for an edition, in <see cref="ISageGenerator.Order"/>. The command line and the
    /// MCP server both generate through here, so a full run is the same wherever it starts.
    /// </summary>
    public interface ISageBuilder
    {
        /// <summary>Gets every artifact the generators produce, in the order they run.</summary>
        IReadOnlyList<string> Artifacts { get; }

        /// <summary>Generates the artifacts of an edition.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="artifact">Only this one of <see cref="Artifacts"/>; <c>null</c> or blank for every one.</param>
        /// <param name="progress">Told of each artifact as it finishes, written or skipped.</param>
        /// <param name="cancellationToken">Cancels the run, between and within artifacts.</param>
        /// <returns>
        /// What each artifact did. When a generator refused, the run stops there and the result says why.
        /// </returns>
        /// <exception cref="ArgumentException"><paramref name="artifact"/> is not one of <see cref="Artifacts"/>.</exception>
        Task<SageBuild> BuildAsync(
            EditionId edition,
            string? artifact = null,
            IProgress<KnowledgeProgress>? progress = null,
            CancellationToken cancellationToken = default);
    }
}
