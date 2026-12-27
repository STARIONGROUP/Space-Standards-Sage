// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Generation
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.Logging;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Progress;

    /// <summary>
    /// Runs the registered generators, one after the other.
    /// </summary>
    public sealed class SageBuilder : ISageBuilder
    {
        /// <summary>The message about an artifact that was written.</summary>
        private static readonly Action<ILogger, string, string, int, Exception?> GeneratedMessage =
            LoggerMessage.Define<string, string, int>(
                LogLevel.Information, new EventId(1, "Generated"), "Generated {Artifact} for {Edition}: {Files} files");

        /// <summary>The message about an artifact that was skipped.</summary>
        private static readonly Action<ILogger, string, string, string?, Exception?> SkippedMessage =
            LoggerMessage.Define<string, string, string?>(
                LogLevel.Information, new EventId(2, "Skipped"), "Skipped {Artifact} for {Edition}: {Reason}");

        /// <summary>The message about a generator that refused.</summary>
        private static readonly Action<ILogger, string, string, string, Exception?> RefusedMessage =
            LoggerMessage.Define<string, string, string>(
                LogLevel.Error, new EventId(3, "Refused"), "Could not generate {Artifact} for {Edition}: {Reason}");

        /// <summary>The generators, in the order they run.</summary>
        private readonly List<ISageGenerator> generators;

        /// <summary>Takes what each artifact did.</summary>
        private readonly ILogger<SageBuilder> logger;

        /// <summary>Initializes a new instance of the <see cref="SageBuilder"/> class.</summary>
        /// <param name="generators">The registered generators, in any order.</param>
        /// <param name="logger">Takes what each artifact did.</param>
        public SageBuilder(IEnumerable<ISageGenerator> generators, ILogger<SageBuilder> logger)
        {
            ArgumentNullException.ThrowIfNull(generators);
            ArgumentNullException.ThrowIfNull(logger);

            this.generators = [.. generators.OrderBy(generator => generator.Order)];
            this.logger = logger;
        }

        /// <summary>Gets every artifact the generators produce, in the order they run.</summary>
        public IReadOnlyList<string> Artifacts => [.. this.generators.Select(generator => generator.Artifact)];

        /// <summary>Generates the artifacts of an edition.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="artifact">Only this one of <see cref="Artifacts"/>; <c>null</c> or blank for every one.</param>
        /// <param name="progress">Told of each artifact as it finishes, written or skipped.</param>
        /// <param name="cancellationToken">Cancels the run, between and within artifacts.</param>
        /// <returns>
        /// What each artifact did. When a generator refused, the run stops there and the result says why.
        /// </returns>
        /// <exception cref="ArgumentException"><paramref name="artifact"/> is not one of <see cref="Artifacts"/>.</exception>
        public async Task<SageBuild> BuildAsync(
            EditionId edition,
            string? artifact = null,
            IProgress<KnowledgeProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(edition);

            var selected = this.Select(artifact);
            var built = new List<ArtifactBuild>();
            var name = edition.ToString();

            foreach (var generator in selected)
            {
                cancellationToken.ThrowIfCancellationRequested();

                GenerationResult result;

                try
                {
                    result = await generator.GenerateAsync(edition, cancellationToken);
                }
                catch (GenerationRefusedException exception)
                {
                    // The output would have been wrong, and later artifacts are made from it.
                    RefusedMessage(this.logger, generator.Artifact, name, exception.Message, exception);

                    return new SageBuild(edition, built, new ArtifactRefusal(generator.Artifact, exception.Message));
                }

                built.Add(new ArtifactBuild(generator.Artifact, result));

                if (result.Outcome == GenerationOutcome.Generated)
                {
                    GeneratedMessage(this.logger, generator.Artifact, name, result.Written.Count, null);
                }
                else
                {
                    SkippedMessage(this.logger, generator.Artifact, name, result.Reason, null);
                }

                progress?.Report(new KnowledgeProgress(
                    KnowledgeProgress.Generate,
                    name,
                    built.Count,
                    selected.Count,
                    result.Outcome == GenerationOutcome.Generated
                        ? $"{generator.Artifact}: {result.Written.Count} files"
                        : $"{generator.Artifact}: skipped, {result.Reason}"));
            }

            return new SageBuild(edition, built, null);
        }

        /// <summary>The generators to run.</summary>
        /// <param name="artifact">The one artifact asked for, or <c>null</c> or blank for every one.</param>
        /// <returns>The generators.</returns>
        /// <exception cref="ArgumentException">No generator produces <paramref name="artifact"/>.</exception>
        private List<ISageGenerator> Select(string? artifact)
        {
            if (string.IsNullOrWhiteSpace(artifact))
            {
                return this.generators;
            }

            var match = this.generators.FindAll(generator => string.Equals(generator.Artifact, artifact, StringComparison.Ordinal));

            return match.Count > 0
                ? match
                : throw new ArgumentException(
                    $"nothing generates '{artifact}'; there is {string.Join(", ", this.Artifacts)}", nameof(artifact));
        }
    }
}
