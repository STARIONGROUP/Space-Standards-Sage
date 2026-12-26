// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Mcp.Tools
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Channels;
    using System.Threading.Tasks;

    using ModelContextProtocol;

    using StandardsSage.Knowledge.Progress;

    /// <summary>
    /// Sends the progress of an operation to the client.
    /// </summary>
    /// <remarks>
    /// The protocol wants a number that only grows during a call, while an operation counts each step on its own.
    /// So the number sent is every unit finished so far, over all steps, and a report that does not move a step
    /// forward is dropped. The notifications are sent one after the other, since side by side one could overtake
    /// another; disposing waits for the last, so it goes before the answer.
    /// </remarks>
    internal sealed class ProgressForwarder : IProgress<KnowledgeProgress>, IAsyncDisposable
    {
        /// <summary>Lets one report in at a time.</summary>
        private readonly Lock gate = new();

        /// <summary>How far each step is.</summary>
        private readonly Dictionary<(string Operation, string Step), int> done = [];

        /// <summary>What is still to be sent.</summary>
        private readonly Channel<ProgressNotificationValue> queue =
            Channel.CreateUnbounded<ProgressNotificationValue>(new UnboundedChannelOptions { SingleReader = true });

        /// <summary>Sends it.</summary>
        private readonly Task sending;

        /// <summary>Every unit finished so far.</summary>
        private int finished;

        /// <summary>Initializes a new instance of the <see cref="ProgressForwarder"/> class.</summary>
        /// <param name="send">Sends a notification; <c>null</c> when the client asked for none.</param>
        /// <param name="start">What the call does before anything is finished, such as waiting for its turn.</param>
        public ProgressForwarder(Func<ProgressNotificationValue, Task>? send, string start)
        {
            this.queue.Writer.TryWrite(new ProgressNotificationValue { Progress = 0, Message = start });
            this.sending = SendAsync(this.queue.Reader, send);
        }

        /// <summary>Puts a report in the queue, unless it does not move its step forward.</summary>
        /// <param name="value">How far the operation is.</param>
        public void Report(KnowledgeProgress value)
        {
            lock (this.gate)
            {
                var step = (value.Operation, value.Step);
                var before = this.done.GetValueOrDefault(step);

                if (value.Done <= before)
                {
                    return;
                }

                this.done[step] = value.Done;
                this.finished += value.Done - before;
                this.queue.Writer.TryWrite(new ProgressNotificationValue
                {
                    Progress = this.finished,
                    Message = $"{value.Operation} {value.Step}: {value.Message}",
                });
            }
        }

        /// <summary>Takes no more reports, and waits until the last one is sent.</summary>
        /// <returns>A task that ends when nothing is left to send.</returns>
        public async ValueTask DisposeAsync()
        {
            this.queue.Writer.TryComplete();

            await this.sending;
        }

        /// <summary>Sends what is in the queue until it is completed.</summary>
        /// <param name="queue">The queue.</param>
        /// <param name="send">Sends a notification; <c>null</c> to send nothing.</param>
        /// <returns>A task that ends when the queue is completed and empty.</returns>
        private static async Task SendAsync(
            ChannelReader<ProgressNotificationValue> queue, Func<ProgressNotificationValue, Task>? send)
        {
            await foreach (var value in queue.ReadAllAsync())
            {
                try
                {
                    await (send?.Invoke(value) ?? Task.CompletedTask);
                }
                catch (Exception)
                {
                    // The client can be gone, or have cancelled the call. The call itself deals with that;
                    // progress nobody sees is worth nothing.
                }
            }
        }
    }
}
