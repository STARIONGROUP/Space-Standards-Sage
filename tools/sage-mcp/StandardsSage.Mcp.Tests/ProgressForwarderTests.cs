// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Mcp.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;

    using ModelContextProtocol;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Progress;
    using StandardsSage.Mcp.Tools;

    /// <summary>
    /// Tests <see cref="ProgressForwarder"/>.
    /// </summary>
    [TestFixture]
    public class ProgressForwarderTests
    {
        private readonly List<ProgressNotificationValue> sent = [];

        [SetUp]
        public void SetUp() => this.sent.Clear();

        [Test]
        public async Task The_number_only_grows_over_all_steps_and_a_step_back_is_not_sent()
        {
            await using (var forwarder = new ProgressForwarder(this.Send, "waiting"))
            {
                forwarder.Report(new KnowledgeProgress("generate", "one", 0, 2, "start"));
                forwarder.Report(new KnowledgeProgress("generate", "one", 2, 2, "b"));
                forwarder.Report(new KnowledgeProgress("generate", "one", 1, 2, "late"));
                forwarder.Report(new KnowledgeProgress("generate", "two", 1, 2, "c"));
            }

            Assert.That(
                this.sent.Select(value => (value.Progress, value.Message)),
                Is.EqualTo(new[] { (0f, "waiting"), (2f, "generate one: b"), (3f, "generate two: c") }));
        }

        [Test]
        public async Task Notifications_go_one_after_the_other_and_all_before_the_end()
        {
            var busy = 0;
            var together = false;

            await using (var forwarder = new ProgressForwarder(
                async value =>
                {
                    together |= ++busy > 1;
                    await Task.Delay(10);
                    busy--;
                    this.sent.Add(value);
                },
                "waiting"))
            {
                for (var done = 1; done <= 5; done++)
                {
                    forwarder.Report(new KnowledgeProgress("generate", "one", done, 5, "."));
                }
            }

            Assert.That((together, this.sent.Count), Is.EqualTo((false, 6)));
        }

        [Test]
        public void A_client_that_is_gone_or_asked_for_nothing_does_not_stop_the_operation()
        {
            Assert.Multiple(() =>
            {
                Assert.That(async () => await Run(_ => throw new InvalidOperationException("gone")), Throws.Nothing);
                Assert.That(async () => await Run(null), Throws.Nothing);
            });

            static async Task Run(Func<ProgressNotificationValue, Task>? send)
            {
                await using var forwarder = new ProgressForwarder(send, "waiting");
                forwarder.Report(new KnowledgeProgress("generate", "one", 1, 1, "."));
            }
        }

        private Task Send(ProgressNotificationValue value)
        {
            this.sent.Add(value);

            return Task.CompletedTask;
        }
    }
}
