// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;

    /// <summary>
    /// Tests <see cref="EditionOperationLock"/>. Each test uses more than one of them on the same folder, as
    /// separate processes do: a file that is not shared is refused in the same way within a process.
    /// </summary>
    [TestFixture]
    public class EditionOperationLockTests
    {
        private DirectoryInfo home = null!;

        [SetUp]
        public void SetUp() =>
            this.home = new DirectoryInfo(Path.Combine(Path.GetTempPath(), $"standards-sage-lock-{Guid.NewGuid():N}"));

        [TearDown]
        public void TearDown()
        {
            this.home.Refresh();

            if (this.home.Exists)
            {
                this.home.Delete(recursive: true);
            }
        }

        [Test]
        public async Task The_lock_is_held_by_one_at_a_time_and_can_be_taken_again_after_it()
        {
            using (await this.Lock().AcquireAsync())
            {
                Assert.That(
                    () => this.Lock().AcquireAsync(),
                    Throws.InstanceOf<EditionOperationException>().With.Message.Contains("try again"));
            }

            using var again = await this.Lock().AcquireAsync();

            Assert.That(again, Is.Not.Null);
        }

        [Test]
        public async Task A_file_left_behind_by_a_process_that_ended_is_no_lock()
        {
            this.home.Create();
            await File.WriteAllTextAsync(Path.Combine(this.home.FullName, EditionOperationLock.FileName), "anything");

            using var held = await this.Lock().AcquireAsync();

            Assert.That(held, Is.Not.Null);
        }

        [Test]
        public async Task An_operation_that_may_wait_gets_the_lock_when_the_other_is_done()
        {
            var first = await this.Lock().AcquireAsync();
            var second = this.Lock(TimeSpan.FromMinutes(1)).AcquireAsync();

            Assert.That(second.IsCompleted, Is.False);

            first.Dispose();

            using var held = await second.WaitAsync(TimeSpan.FromSeconds(30));

            Assert.That(held, Is.Not.Null);
        }

        [Test]
        public async Task A_wait_can_be_cancelled()
        {
            using var held = await this.Lock().AcquireAsync();
            using var cancellation = new CancellationTokenSource();
            var waiting = this.Lock(TimeSpan.FromMinutes(1)).AcquireAsync(cancellation.Token);

            await cancellation.CancelAsync();

            Assert.That(() => waiting, Throws.InstanceOf<OperationCanceledException>());
        }

        [Test]
        public async Task Many_at_once_never_hold_it_together()
        {
            var holders = 0;
            var most = 0;

            await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(async () =>
            {
                using var held = await this.Lock(TimeSpan.FromMinutes(1)).AcquireAsync();

                most = Math.Max(most, Interlocked.Increment(ref holders));
                await Task.Delay(5);
                Interlocked.Decrement(ref holders);
            })));

            Assert.That(most, Is.EqualTo(1));
        }

        private EditionOperationLock Lock(TimeSpan wait = default) =>
            new(new SageLayout(this.home), new SageKnowledgeOptions { OperationWait = wait });
    }
}
