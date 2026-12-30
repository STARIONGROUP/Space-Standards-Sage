// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    using Spectre.Console;

    using StandardsSage.Knowledge.Progress;

    /// <summary>
    /// Shows how far an operation is, when somebody is watching.
    /// </summary>
    public static class ProgressDisplay
    {
        /// <summary>Runs an operation with a bar for each edition.</summary>
        /// <typeparam name="T">What the operation returns.</typeparam>
        /// <param name="work">The operation. It gets no progress to report to when the output is not a terminal.</param>
        /// <returns>What the operation returned.</returns>
        public static async Task<T> RunAsync<T>(Func<IProgress<KnowledgeProgress>?, Task<T>> work)
        {
            ArgumentNullException.ThrowIfNull(work);

            if (!AnsiConsole.Profile.Capabilities.Interactive)
            {
                return await work(null);
            }

            T result = default!;

            await AnsiConsole.Progress()
                .AutoClear(false)
                .Columns(new SpinnerColumn(), new TaskDescriptionColumn { Alignment = Justify.Left }, new ProgressBarColumn())
                .StartAsync(async context => result = await work(new Reporter(context)));

            return result;
        }

        /// <summary>Moves the bars.</summary>
        private sealed class Reporter : IProgress<KnowledgeProgress>
        {
            /// <summary>Holds the bars.</summary>
            private readonly ProgressContext context;

            /// <summary>The bar of each edition.</summary>
            private readonly Dictionary<string, ProgressTask> bars = new(StringComparer.Ordinal);

            /// <summary>Lets one report in at a time.</summary>
            private readonly Lock gate = new();

            /// <summary>What moves from the start, since the start can take a while and reports nothing.</summary>
            private ProgressTask? start;

            /// <summary>Initializes a new instance of the <see cref="Reporter"/> class.</summary>
            /// <param name="context">Holds the bars.</param>
            public Reporter(ProgressContext context)
            {
                this.context = context;
                this.start = context.AddTask("starting").IsIndeterminate();
            }

            /// <summary>Moves the bar of an edition, and adds it when it is the first report of that edition.</summary>
            /// <param name="value">How far the operation is.</param>
            public void Report(KnowledgeProgress value)
            {
                lock (this.gate)
                {
                    if (!this.bars.TryGetValue(value.Step, out var bar))
                    {
                        bar = this.start ?? this.context.AddTask(Markup.Escape(value.Step));
                        this.start = null;
                        this.bars[value.Step] = bar;
                    }

                    bar.IsIndeterminate(value.Total == 0);
                    bar.MaxValue = Math.Max(value.Total, 1);
                    bar.Value = value.Done;
                    bar.Description = Markup.Escape($"{value.Step}: {value.Message}");
                }
            }
        }
    }
}
