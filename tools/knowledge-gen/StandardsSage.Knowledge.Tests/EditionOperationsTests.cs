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
            source
                .Setup(each => each.FetchAsync(It.IsAny<FetchRequest>(), It.IsAny<IProgress<KnowledgeProgress>?>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((FetchRequest request, IProgress<KnowledgeProgress>? progress, CancellationToken _) =>
                {
                    progress?.Report(new KnowledgeProgress(KnowledgeProgress.Fetch, "ecss", 1, 1, "there"));

                    return this.Import(Request(request.Edition ?? New, "fetched.xlsx"));
                });
            source
                .Setup(each => each.ImportDocumentsAsync(
                    It.IsAny<ImportRequest>(), It.IsAny<IProgress<KnowledgeProgress>?>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((ImportRequest request, IProgress<KnowledgeProgress>? _, CancellationToken _) => new DocumentsImport([Document(request.File.Name)], []));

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
        public async Task A_downloaded_edition_is_installed_like_a_file()
        {
            var progress = new Mock<IProgress<KnowledgeProgress>>();
            await this.operations.InstallAsync(Request(Old));

            var kept = await this.operations.InstallAsync(new FetchRequest { LicenceAccepted = true }, makeDefault: false, progress.Object);
            var setup = await this.operations.InstallAsync(new FetchRequest { Edition = New, LicenceAccepted = true });

            Assert.Multiple(() =>
            {
                Assert.That((kept.Edition.Source.FileName, kept.IsInstalled, kept.IsDefault), Is.EqualTo(("fetched.xlsx", true, false)));
                Assert.That((setup.IsInstalled, setup.IsDefault), Is.EqualTo((true, true)));
                Assert.That(progress.Invocations.Select(call => ((KnowledgeProgress)call.Arguments[0]!).Operation), Is.EqualTo(new[] { "fetch", "generate" }));
                Assert.That(this.Built(), Is.EqualTo(new[] { Old, New, New }));
            });
        }

        [Test]
        public async Task A_download_alone_is_recorded_and_not_generated()
        {
            var progress = new Mock<IProgress<KnowledgeProgress>>();

            var fetched = await this.operations.FetchAsync(new FetchRequest { Edition = Old, LicenceAccepted = true }, progress.Object);

            Assert.Multiple(() =>
            {
                Assert.That(this.manifests.Read().Editions.Single(), Is.EqualTo(fetched));
                Assert.That(progress.Invocations, Has.Count.EqualTo(1));
                Assert.That(this.Built(), Is.Empty);
            });
        }

        [Test]
        public void A_download_of_a_body_without_a_source_is_refused()
        {
            var request = new FetchRequest { Edition = Foreign, LicenceAccepted = true };

            Assert.Multiple(() =>
            {
                Assert.That(() => this.operations.FetchAsync(request), Throws.InstanceOf<SourceRefusedException>().With.Message.Contains("the bodies are ecss"));
                Assert.That(() => this.operations.InstallAsync(request), Throws.InstanceOf<SourceRefusedException>().With.Message.Contains("the bodies are ecss"));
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
                Assert.That(() => this.operations.ImportDocumentsAsync(Request(Old)), IsBusy());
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

        [Test]
        public async Task Documents_go_to_the_default_edition_and_stay_when_its_source_is_imported_again()
        {
            await this.operations.InstallAsync(Request(New));
            this.build = async edition =>
            {
                this.layout.Knowledge(edition).Create();
                await File.WriteAllTextAsync(
                    this.layout.WordReport(edition).FullName,
                    """{"schemaVersion":"1.0.0","edition":"ecss-2026-02-03","standards":[],"missing":["ECSS-X-ST-10C"]}""");

                return new SageBuild(edition, [], null);
            };

            var setup = await this.operations.ImportDocumentsAsync(Request(New, "one.docx") with { Edition = null });
            await this.operations.ImportAsync(Request(New, "second.xlsx"));
            var installed = this.manifests.Read().Editions.Single();

            Assert.Multiple(() =>
            {
                Assert.That(setup.Edition, Is.EqualTo(New));
                Assert.That(setup.Report.Missing, Is.EqualTo(new[] { "ECSS-X-ST-10C" }));
                Assert.That(installed.Source.FileName, Is.EqualTo("second.xlsx"));
                Assert.That(installed.Documents, Is.EqualTo(new[] { Document("one.docx") }));
                Assert.That(
                    this.builder.Invocations.Where(call => call.Method.Name == nameof(ISageBuilder.BuildAsync)).Select(call => call.Arguments[1]).Last(),
                    Is.Null, "the titles are in every artifact");
            });
        }

        [Test]
        public async Task Documents_need_an_installed_edition_and_a_report_that_can_be_made()
        {
            Assert.That(
                () => this.operations.ImportDocumentsAsync(Request(New) with { Edition = null }),
                Throws.InstanceOf<EditionOperationException>().With.Message.Contains("no edition is installed"));

            await this.operations.InstallAsync(Request(New));
            this.build = edition => Task.FromResult(Refused(edition));

            Assert.Multiple(() =>
            {
                Assert.That(
                    () => this.operations.ImportDocumentsAsync(Request(Old)),
                    Throws.InstanceOf<EditionOperationException>().With.Message.Contains(Old.ToString()));
                Assert.That(
                    () => this.operations.ImportDocumentsAsync(Request(New)),
                    Throws.InstanceOf<EditionOperationException>().With.Message.Contains("a row would be lost"));
                Assert.That(
                    this.manifests.Read().Editions.Single().Documents,
                    Is.EqualTo(new[] { Document("first.xlsx") }), "the file is imported, so it stays recorded");
            });
        }

        [Test]
        public async Task Documents_are_not_reported_on_when_the_knowledge_stayed_as_it_was()
        {
            await this.operations.InstallAsync(Request(New));
            this.layout.Knowledge(New).Create();
            await File.WriteAllTextAsync(
                this.layout.WordReport(New).FullName, """{"schemaVersion":"1.0.0","edition":"ecss-2026-02-03","standards":[],"missing":[]}""");
            this.build = edition => Task.FromResult(
                new SageBuild(edition, [new ArtifactBuild("requirements", GenerationResult.Skipped("there is no workbook"))], null));

            Assert.That(
                () => this.operations.ImportDocumentsAsync(Request(New)),
                Throws.InstanceOf<EditionOperationException>().With.Message.Contains("there is no workbook"));
        }

        [Test]
        public void A_document_leaves_those_of_other_standards_alone()
        {
            var installed = this.Import(Request(New)).WithDocuments([Document("b.docx", standard: "ECSS-X-ST-20C"), Document("one.docx")])
                .WithDocuments([Document("two.docx")]);

            Assert.That(
                installed.Documents!.Select(document => (document.Standard, document.FileName)),
                Is.EqualTo(new[] { ("ECSS-X-ST-10C", "two.docx"), ("ECSS-X-ST-20C", "b.docx") }));
        }

        [Test]
        public void An_annex_takes_the_place_of_the_same_annex_in_another_format()
        {
            var installed = this.Import(Request(New)).WithDocuments([Document("Annex A.doc", isAnnex: true), Document("Annex B.doc", isAnnex: true)])
                .WithDocuments([Document("Annex A.docx", isAnnex: true)]);

            Assert.That(installed.Documents!.Select(document => document.FileName), Is.EqualTo(new[] { "Annex A.docx", "Annex B.doc" }));
        }

        [Test]
        public void A_document_takes_the_place_of_the_one_before_it_and_an_annex_stands_beside_it()
        {
            var installed = this.Import(Request(New)).WithDocuments([Document("one.doc"), Document("b.docx", isAnnex: true)])
                .WithDocuments([Document("two.docx"), Document("a.docx", isAnnex: true)]);

            Assert.That(installed.Documents!.Select(document => document.FileName), Is.EqualTo(new[] { "two.docx", "a.docx", "b.docx" }));
        }

        private static EditionDocument Document(string fileName, bool isAnnex = false, string standard = "ECSS-X-ST-10C") =>
            new() { Standard = standard, FileName = fileName, Sha256 = "00", IsAnnex = isAnnex };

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
