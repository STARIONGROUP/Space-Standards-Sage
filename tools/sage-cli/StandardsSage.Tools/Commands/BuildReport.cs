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
        /// <summary>Whether everything that was asked for is written, as far as there was something to write.</summary>
        /// <param name="build">What was done for an edition.</param>
        /// <returns><c>false</c> when an artifact was refused or skipped.</returns>
        public static bool IsComplete(SageBuild build) =>
            build.Refusal is null && build.Artifacts.All(artifact => artifact.Result.Outcome != GenerationOutcome.Skipped);

        /// <summary>Writes a line for each artifact.</summary>
        /// <param name="builds">What was done, by edition.</param>
        public static void Write(IEnumerable<SageBuild> builds)
        {
            ArgumentNullException.ThrowIfNull(builds);

            foreach (var build in builds)
            {
                foreach (var (artifact, result) in build.Artifacts)
                {
                    var reason = Markup.Escape(result.Reason ?? string.Empty);

                    AnsiConsole.MarkupLine(result.Outcome switch
                    {
                        GenerationOutcome.Generated => $"{build.Edition}: generated {Markup.Escape(artifact)}, {result.Written.Count} file(s).",
                        GenerationOutcome.Nothing => $"{build.Edition}: no {Markup.Escape(artifact)}, since {reason}.",
                        _ => $"[yellow]{build.Edition}: skipped {Markup.Escape(artifact)}, since {reason}.[/]",
                    });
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
