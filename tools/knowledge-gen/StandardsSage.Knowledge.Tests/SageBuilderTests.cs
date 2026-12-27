// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging.Abstractions;

    using Moq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Progress;

    /// <summary>
    /// Tests <see cref="SageBuilder"/>: the order, the choice of one artifact, and where it stops.
    /// </summary>
    [TestFixture]
    public class SageBuilderTests
    {
        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");

        private readonly List<string> ran = [];

        [SetUp]
        public void SetUp() => this.ran.Clear();

        [Test]
        public async Task The_generators_run_in_their_order_and_report_each_artifact()
        {
            var progress = new Recorder();
            var builder = Builder(
                this.Generator("pages", 30, () => GenerationResult.Skipped("nothing to do")),
                this.Generator("requirements", 10, () => GenerationResult.Generated([new FileInfo("a"), new FileInfo("b")])));

            var build = await builder.BuildAsync(Edition, progress: progress);

            Assert.Multiple(() =>
            {
                Assert.That(builder.Artifacts, Is.EqualTo(new[] { "requirements", "pages" }));
                Assert.That(this.ran, Is.EqualTo(new[] { "requirements", "pages" }));
                Assert.That(build.Artifacts.Select(artifact => artifact.Artifact), Is.EqualTo(new[] { "requirements", "pages" }));
                Assert.That(build.Refusal, Is.Null);
                Assert.That(progress.Reported, Is.EqualTo(new[]
                {
                    new KnowledgeProgress("generate", "ecss-2026-02-03", 1, 2, "requirements: 2 files"),
                    new KnowledgeProgress("generate", "ecss-2026-02-03", 2, 2, "pages: skipped, nothing to do"),
                }));
            });
        }

        [Test]
        public async Task A_refusal_stops_the_run_and_says_why()
        {
            var build = await Builder(
                this.Generator("first", 1, () => GenerationResult.Generated([])),
                this.Generator("second", 2, () => throw new GenerationRefusedException("a row would be lost")),
                this.Generator("third", 3, () => GenerationResult.Generated([]))).BuildAsync(Edition);

            Assert.Multiple(() =>
            {
                Assert.That(this.ran, Is.EqualTo(new[] { "first", "second" }));
                Assert.That(build.Artifacts, Has.Count.EqualTo(1));
                Assert.That(build.Refusal, Is.EqualTo(new ArtifactRefusal("second", "a row would be lost")));
            });
        }

        [Test]
        public void Any_other_failure_is_not_hidden()
        {
            Assert.That(
                () => Builder(this.Generator("first", 1, () => throw new IOException("the disk is full"))).BuildAsync(Edition),
                Throws.InstanceOf<IOException>());
        }

        [Test]
        public async Task One_artifact_can_be_generated()
        {
            var builder = Builder(
                this.Generator("first", 1, () => GenerationResult.Generated([])),
                this.Generator("second", 2, () => GenerationResult.Generated([])));

            await builder.BuildAsync(Edition, "second");

            Assert.Multiple(() =>
            {
                Assert.That(this.ran, Is.EqualTo(new[] { "second" }));
                Assert.That(
                    () => builder.BuildAsync(Edition, "third"),
                    Throws.ArgumentException.With.Message.Contains("first, second"));
            });
        }

        [Test]
        public void A_cancelled_run_generates_nothing()
        {
            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();

            Assert.Multiple(() =>
            {
                Assert.That(
                    () => Builder(this.Generator("first", 1, () => GenerationResult.Generated([]))).BuildAsync(Edition, cancellationToken: cancelled.Token),
                    Throws.InstanceOf<OperationCanceledException>());
                Assert.That(this.ran, Is.Empty);
            });
        }

        [Test]
        public void The_registered_builder_generates_the_requirements_and_then_their_index()
        {
            using var provider = new ServiceCollection().AddSageKnowledge().BuildServiceProvider();

            Assert.That(provider.GetRequiredService<ISageBuilder>().Artifacts, Is.EqualTo(new[] { "requirements", "tables", "definitions", "search-index" }));
        }

        private static SageBuilder Builder(params ISageGenerator[] generators) => new(generators, NullLogger<SageBuilder>.Instance);

        private ISageGenerator Generator(string artifact, int order, Func<GenerationResult> result)
        {
            var generator = new Mock<ISageGenerator>();
            generator.SetupGet(mock => mock.Artifact).Returns(artifact);
            generator.SetupGet(mock => mock.Order).Returns(order);
            generator
                .Setup(mock => mock.GenerateAsync(Edition, It.IsAny<CancellationToken>()))
                .Returns(() =>
                {
                    this.ran.Add(artifact);

                    return Task.FromResult(result());
                });

            return generator.Object;
        }

        private sealed class Recorder : IProgress<KnowledgeProgress>
        {
            public List<KnowledgeProgress> Reported { get; } = [];

            public void Report(KnowledgeProgress value) => this.Reported.Add(value);
        }
    }
}
