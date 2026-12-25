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

    using Microsoft.Extensions.Logging.Abstractions;

    using Moq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Progress;
    using StandardsSage.Knowledge.Sources;

    /// <summary>
    /// Tests <see cref="EditionOperations"/>: what is recorded, what stays when something fails, and that one
    /// runs at a time.
    /// </summary>
    [TestFixture]
    public class EditionOperationsTests
    {
        private static readonly EditionId Old = EditionId.Parse("ecss-2025-11-01");
        private static readonly EditionId New = EditionId.Parse("ecss-2026-02-03");
        private static readonly EditionId Foreign = EditionId.Parse("body2-2024-01-01");

        private DirectoryInfo home = null!;
        private SageLayout layout = null!;
        private EditionManifestStore manifests = null!;
        private Mock<ISageBuilder> builder = null!;
        private EditionOperations operations = null!;
        private Func<EditionId, Task<SageBuild>> build = null!;

        [SetUp]
        public void SetUp()
        {
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-operations-{Guid.NewGuid():N}"));
            this.layout = new SageLayout(this.home);
            this.manifests = new EditionManifestStore(this.layout);
            this.build = edition => Task.FromResult(new SageBuild(edition, [], null));

            this.builder = new Mock<ISageBuilder>();
            this.builder.Setup(each => each.Artifacts).Returns(["requirements"]);
            this.builder
                .Setup(each => each.BuildAsync(
                    It.IsAny<EditionId>(), It.IsAny<string?>(), It.IsAny<IProgress<KnowledgeProgress>?>(), It.IsAny<CancellationToken>()))
                .Returns((EditionId edition, string? _, IProgress<KnowledgeProgress>? _, CancellationToken _) => this.build(edition));

            var source = new Mock<IStandardsSource>();
            source.Setup(each => each.Body).Returns("ecss");
            source
                .Setup(each => each.ImportAsync(It.IsAny<ImportRequest>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((ImportRequest request, CancellationToken _) => this.Import(request));

            this.operations = new EditionOperations(
                new EditionOperationLock(this.layout, new SageKnowledgeOptions()),
                [source.Object],
                this.builder.Object,
                this.manifests,
                this.layout,
                NullLogger<EditionOperations>.Instance);
        }

        [TearDown]
        public void TearDown() => this.home.Delete(recursive: true);

        [Test]
        public async Task An_installed_edition_becomes_the_default()
        {
            await this.operations.InstallAsync(Request(Old));

            var setup = await this.operations.InstallAsync(Request(New));

            Assert.Multiple(() =>
            {
                Assert.That((setup.IsInstalled, setup.IsDefault), Is.EqualTo((true, true)));
                Assert.That(this.manifests.Read().GetIds(), Is.EqualTo(new[] { New, Old }));
                Assert.That(this.manifests.Read().DefaultOf("ecss"), Is.EqualTo(New));
            });
        }

        [Test]
        public async Task An_install_can_leave_the_default_alone_except_for_the_first()
        {
            var first = await this.operations.InstallAsync(Request(Old), makeDefault: false);
            var second = await this.operations.InstallAsync(Request(New), makeDefault: false);

            Assert.Multiple(() =>
            {
                Assert.That((first.IsInstalled, first.IsDefault), Is.EqualTo((true, true)));
                Assert.That((second.IsInstalled, second.IsDefault), Is.EqualTo((true, false)));
                Assert.That(this.manifests.Read().DefaultOf("ecss"), Is.EqualTo(Old));
            });
        }

        [Test]
        public async Task A_new_edition_that_cannot_be_generated_is_not_installed_and_the_default_stays()
        {
            await this.operations.InstallAsync(Request(Old));
            this.build = edition => Task.FromResult(Refused(edition));

            var setup = await this.operations.InstallAsync(Request(New));

            Assert.Multiple(() =>
            {
                Assert.That(setup.Build.Refusal, Is.Not.Null);
                Assert.That((setup.IsInstalled, setup.IsDefault), Is.EqualTo((false, false)));
                Assert.That(this.manifests.Read().GetIds(), Is.EqualTo(new[] { Old }));
                Assert.That(this.manifests.Read().DefaultOf("ecss"), Is.EqualTo(Old));
            });
        }

        [Test]
        public async Task An_edition_is_not_recorded_before_it_is_generated()
        {
            var during = -1;
            this.build = edition =>
            {
                during = this.manifests.Read().Editions.Count;

                return Task.FromResult(new SageBuild(edition, [], null));
            };

            await this.operations.InstallAsync(Request(New));

            Assert.That((during, this.manifests.Read().Editions.Count), Is.EqualTo((0, 1)));
        }

        [Test]
        public async Task An_edition_that_is_installed_again_keeps_its_record_up_to_date_when_it_cannot_be_generated()
        {
            await this.operations.InstallAsync(Request(New));
            this.build = edition => Task.FromResult(Refused(edition));

            var setup = await this.operations.InstallAsync(Request(New, "second.xlsx"));

            Assert.Multiple(() =>
            {
                Assert.That((setup.IsInstalled, setup.IsDefault), Is.EqualTo((true, true)));
                Assert.That(this.manifests.Read().Editions.Single().Source.FileName, Is.EqualTo("second.xlsx"));
            });
        }

        [Test]
        public async Task An_edition_that_is_installed_again_but_refused_does_not_become_the_default()
        {
            await this.operations.InstallAsync(Request(Old));
            await this.operations.InstallAsync(Request(New));
            this.build = edition => Task.FromResult(Refused(edition));

            var setup = await this.operations.InstallAsync(Request(Old));

            Assert.Multiple(() =>
            {
                Assert.That((setup.IsInstalled, setup.IsDefault), Is.EqualTo((true, false)));
                Assert.That(this.manifests.Read().DefaultOf("ecss"), Is.EqualTo(New));
            });
        }

        [Test]
        public void A_cancelled_install_records_nothing_and_releases_the_lock()
        {
            this.build = _ => throw new OperationCanceledException();

            Assert.Multiple(() =>
            {
                Assert.That(() => this.operations.InstallAsync(Request(New)), Throws.InstanceOf<OperationCanceledException>());
                Assert.That(this.manifests.Read().Editions, Is.Empty);
                Assert.That(() => this.operations.ImportAsync(Request(New)), Throws.Nothing);
            });
        }

        [Test]
        public async Task An_import_records_the_edition_and_generates_nothing()
        {
            var imported = await this.operations.ImportAsync(Request(New));

            Assert.Multiple(() =>
            {
                Assert.That(this.manifests.Read().Editions, Is.EqualTo(new[] { imported }));
                Assert.That(this.Built(), Is.Empty);
            });
        }

        [Test]
        public void An_edition_of_a_body_without_a_source_is_refused()
        {
            Assert.That(
                () => this.operations.ImportAsync(Request(Foreign)),
                Throws.InstanceOf<SourceRefusedException>().With.Message.Contains("body2-2024-01-01").And.Message.Contains("ecss"));
        }

        [Test]
        public async Task A_generation_covers_every_edition_or_the_one_named()
        {
            await this.operations.ImportAsync(Request(Old));
            await this.operations.ImportAsync(Request(New));

            var all = await this.operations.GenerateAsync();
            var one = await this.operations.GenerateAsync(Old, "requirements");

            Assert.Multiple(() =>
            {
                Assert.That(all.Select(each => each.Edition), Is.EqualTo(new[] { New, Old }));
                Assert.That(one.Select(each => each.Edition), Is.EqualTo(new[] { Old }));
                this.builder.Verify(each => each.BuildAsync(
                    Old, "requirements", It.IsAny<IProgress<KnowledgeProgress>?>(), It.IsAny<CancellationToken>()));
            });
        }

        [Test]
        public async Task A_generation_stops_at_the_first_edition_that_is_refused()
        {
            await this.operations.ImportAsync(Request(Old));
            await this.operations.ImportAsync(Request(New));
            this.build = edition => Task.FromResult(Refused(edition));

            var builds = await this.operations.GenerateAsync();

            Assert.That(builds.Select(each => each.Edition), Is.EqualTo(new[] { New }));
        }

        [Test]
        public void Without_an_edition_there_is_nothing_to_generate()
        {
            Assert.That(
                () => this.operations.GenerateAsync(),
                Throws.InstanceOf<EditionOperationException>().With.Message.Contains("no edition"));
        }

        [Test]
        public async Task The_default_can_be_changed_to_an_installed_edition()
        {
            await this.operations.ImportAsync(Request(Old));
            await this.operations.ImportAsync(Request(New));

            var changed = await this.operations.UseAsync(New);
            var same = await this.operations.UseAsync(New);

            Assert.Multiple(() =>
            {
                Assert.That(changed, Is.EqualTo(new EditionSelection(New, Old)));
                Assert.That((changed.Changed, same.Changed), Is.EqualTo((true, false)));
                Assert.That(this.manifests.Read().DefaultOf("ecss"), Is.EqualTo(New));
            });
        }

        [Test]
        public async Task An_edition_that_is_not_installed_cannot_be_used_generated_or_removed()
        {
            await this.operations.ImportAsync(Request(Old));

            Assert.Multiple(() =>
            {
                Assert.That(() => this.operations.UseAsync(New), MissesNew());
                Assert.That(() => this.operations.GenerateAsync(New), MissesNew());
                Assert.That(() => this.operations.RemoveAsync(New, force: true), MissesNew());
            });

            static NUnit.Framework.Constraints.IResolveConstraint MissesNew() => Throws.InstanceOf<EditionOperationException>()
                .With.Message.Contains("ecss-2026-02-03 is not installed").And.Message.Contains("ecss-2025-11-01");
        }

        [Test]
        public async Task Removing_an_edition_deletes_its_files_and_leaves_the_others()
        {
            await this.operations.InstallAsync(Request(Old));
            await this.operations.InstallAsync(Request(New));
            this.layout.Knowledge(Old).CreateSubdirectory("standards");
            this.layout.Knowledge(New).Create();

            await this.operations.RemoveAsync(Old);

            Assert.Multiple(() =>
            {
                Assert.That(this.manifests.Read().GetIds(), Is.EqualTo(new[] { New }));
                Assert.That((this.layout.Sources(Old).Exists, this.layout.Knowledge(Old).Exists), Is.EqualTo((false, false)));
                Assert.That((this.layout.Sources(New).Exists, this.layout.Knowledge(New).Exists), Is.EqualTo((true, true)));
            });
        }

        [Test]
        public async Task The_default_is_not_removed_while_there_are_others_even_by_force()
        {
            await this.operations.InstallAsync(Request(Old));
            await this.operations.InstallAsync(Request(New));

            Assert.Multiple(() =>
            {
                Assert.That(
                    () => this.operations.RemoveAsync(New, force: true),
                    Throws.InstanceOf<EditionOperationException>().With.Message.Contains("default"));
                Assert.That(this.layout.Sources(New).Exists, Is.True);
            });
        }

        [Test]
        public async Task The_only_edition_is_removed_only_by_force()
        {
            await this.operations.InstallAsync(Request(New));

            Assert.That(
                () => this.operations.RemoveAsync(New),
                Throws.InstanceOf<EditionOperationException>().With.Message.Contains("only installed edition of ECSS"));
            Assert.That(this.layout.Sources(New).Exists, Is.True);

            await this.operations.RemoveAsync(New, force: true);

            Assert.Multiple(() =>
            {
                Assert.That(this.manifests.Read(), Is.EqualTo(EditionManifest.Empty).Using<EditionManifest>(
                    (one, other) => one.Editions.Count == other.Editions.Count && one.Defaults.Count == other.Defaults.Count));
                Assert.That(this.layout.Sources(New).Exists, Is.False);
            });
        }

        [Test]
        public async Task Every_operation_is_refused_while_another_one_runs()
        {
            await this.operations.ImportAsync(Request(Old));
            var release = new TaskCompletionSource();
            this.build = async edition =>
            {
                // Not for ever: without a working lock, the operations below would wait here too.
                await release.Task.WaitAsync(TimeSpan.FromSeconds(5));

                return new SageBuild(edition, [], null);
            };

            var running = this.operations.InstallAsync(Request(New));

            Assert.Multiple(() =>
            {
                Assert.That(() => this.operations.InstallAsync(Request(New)), IsBusy());
                Assert.That(() => this.operations.ImportAsync(Request(New)), IsBusy());
                Assert.That(() => this.operations.GenerateAsync(), IsBusy());
                Assert.That(() => this.operations.UseAsync(Old), IsBusy());
                Assert.That(() => this.operations.RemoveAsync(Old, force: true), IsBusy());
            });

            release.SetResult();
            await running;

            Assert.That(this.manifests.Read().GetIds(), Is.EqualTo(new[] { New, Old }));

            static NUnit.Framework.Constraints.IResolveConstraint IsBusy() =>
                Throws.InstanceOf<EditionOperationException>().With.Message.Contains("another Standards Sage");
        }

        private static ImportRequest Request(EditionId edition, string file = "first.xlsx") =>
            new() { File = new FileInfo(file), Edition = edition, LicenceAccepted = true };

        private static SageBuild Refused(EditionId edition) => new(edition, [], new ArtifactRefusal("requirements", "a row would be lost"));

        private InstalledEdition Import(ImportRequest request)
        {
            this.layout.Sources(request.Edition!).Create();

            return new InstalledEdition
            {
                Edition = request.Edition!.ToString(),
                LicenceAcceptedOn = new DateOnly(2026, 12, 25),
                Source = new EditionFile { FileName = request.File.Name, Sha256 = "00", Verified = false },
            };
        }

        private List<EditionId> Built() =>
            [.. this.builder.Invocations.Where(call => call.Method.Name == nameof(ISageBuilder.BuildAsync)).Select(call => (EditionId)call.Arguments[0]!)];
    }
}
