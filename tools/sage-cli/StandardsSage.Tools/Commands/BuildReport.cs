// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using Spectre.Console;

    using StandardsSage.Knowledge.Generation;

    /// <summary>
    /// Says what a generation did.
    /// </summary>
    internal static class BuildReport
    {
        /// <summary>Whether everything that was asked for is written.</summary>
        /// <param name="build">What was done for an edition.</param>
        /// <returns><c>false</c> when an artifact was refused or skipped.</returns>
        public static bool IsComplete(SageBuild build) =>
            build.Refusal is null && build.Artifacts.All(artifact => artifact.Result.Outcome == GenerationOutcome.Generated);

        /// <summary>Writes a line for each artifact.</summary>
        /// <param name="builds">What was done, by edition.</param>
        public static void Write(IEnumerable<SageBuild> builds)
        {
            ArgumentNullException.ThrowIfNull(builds);

            foreach (var build in builds)
            {
                foreach (var (artifact, result) in build.Artifacts)
                {
                    AnsiConsole.MarkupLine(result.Outcome == GenerationOutcome.Generated
                        ? $"{build.Edition}: generated {Markup.Escape(artifact)}, {result.Written.Count} file(s)."
                        : $"[yellow]{build.Edition}: skipped {Markup.Escape(artifact)}, since {Markup.Escape(result.Reason ?? string.Empty)}.[/]");
                }

                if (build.Refusal is { } refusal)
                {
                    AnsiConsole.MarkupLine(
                        $"[red]{build.Edition}: could not generate {Markup.Escape(refusal.Artifact)}: {Markup.Escape(refusal.Reason)}[/]");
                }
            }
        }
    }
}
