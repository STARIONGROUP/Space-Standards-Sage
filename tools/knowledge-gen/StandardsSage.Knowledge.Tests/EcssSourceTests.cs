// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging.Abstractions;

    using Moq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Sources;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Tests <see cref="EcssSource"/>: which files it imports, as which edition, and what it refuses.
    /// </summary>
    [TestFixture]
    public class EcssSourceTests
    {
        private static readonly EditionId Known = EditionId.Parse("ecss-2026-02-03");
        private static readonly EditionId Other = EditionId.Parse("ecss-2025-11-01");

        private DirectoryInfo workspace = null!;
        private SageLayout layout = null!;
        private FileInfo file = null!;
        private EcssSource source = null!;

        [SetUp]
        public void SetUp()
        {
            this.workspace = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-ecss-{Guid.NewGuid():N}"));
            this.layout = new SageLayout(this.workspace.CreateSubdirectory("home"));
            this.file = SyntheticEarm.Small().Save(Path.Combine(this.workspace.FullName, "my copy (1).xlsx"));
            this.source = this.Source(new CatalogEntry(Known, "EARM.xlsx", Hash(this.file)));
        }

        [TearDown]
        public void TearDown() => this.workspace.Delete(recursive: true);

        [Test]
        public async Task Word_files_are_only_imported_with_the_licence_into_an_edition_with_requirements()
        {
            await this.source.ImportAsync(this.Request());

            Assert.Multiple(() =>
            {
                Assert.That(
                    () => this.source.ImportDocumentsAsync(this.Request(Known) with { LicenceAccepted = false }),
                    Throws.InstanceOf<SourceRefusedException>().With.Message.Contains("licence"));
                Assert.That(
                    () => this.source.ImportDocumentsAsync(this.Request()),
                    Throws.InstanceOf<SourceRefusedException>().With.Message.Contains("name the edition"));
                Assert.That(
                    () => this.source.ImportDocumentsAsync(this.Request(Known)),
                    Throws.InstanceOf<SourceRefusedException>().With.Message.Contains("not generated"));
                Assert.That(this.Sources(), Is.EqualTo(new[] { "ecss-2026-02-03/earm.xlsx" }));
            });
        }

        [Test]
        public async Task A_known_export_is_recognised_copied_and_verified()
        {
            var installed = await this.source.ImportAsync(this.Request());

            Assert.Multiple(() =>
            {
                Assert.That(installed, Is.EqualTo(new InstalledEdition
                {
                    Edition = "ecss-2026-02-03",
                    LicenceAcceptedOn = new DateOnly(2026, 12, 23),
                    Source = new EditionFile { FileName = "my copy (1).xlsx", Sha256 = Hash(this.file), Verified = true },
                }));
                Assert.That(this.Sources(), Is.EqualTo(new[] { "ecss-2026-02-03/earm.xlsx" }));
                Assert.That(this.file.Exists, Is.True, "the user's own file stays where it is");
            });
        }

        [Test]
        public async Task An_unknown_export_is_imported_under_the_edition_named_and_is_not_verified()
        {
            var installed = await this.Source().ImportAsync(this.Request(Other));

            Assert.Multiple(() =>
            {
                Assert.That(installed.Edition, Is.EqualTo("ecss-2025-11-01"));
                Assert.That(installed.Source.Verified, Is.False);
                Assert.That(this.Sources(), Is.EqualTo(new[] { "ecss-2025-11-01/earm.xlsx" }));
            });
        }

        [Test]
        public async Task Importing_an_edition_again_replaces_its_file()
        {
            var unknown = this.Source();
            await unknown.ImportAsync(this.Request(Other));
            var second = new SyntheticEarm().DataSheet("Current").DataSheet("Superseded")
                .Save(Path.Combine(this.workspace.FullName, "second.xlsx"));

            var installed = await unknown.ImportAsync(this.Request(Other) with { File = second });

            Assert.Multiple(() =>
            {
                Assert.That(this.Sources(), Is.EqualTo(new[] { "ecss-2025-11-01/earm.xlsx" }));
                Assert.That(
                    Hash(new FileInfo(Path.Combine(this.layout.Sources(Other).FullName, "earm.xlsx"))),
                    Is.EqualTo(installed.Source.Sha256).And.EqualTo(Hash(second)));
            });
        }

        [Test]
        public void Without_licence_acceptance_nothing_is_touched()
        {
            Assert.Multiple(() =>
            {
                Assert.That(
                    () => this.source.ImportAsync(this.Request() with { LicenceAccepted = false }),
                    Throws.InstanceOf<SourceRefusedException>().With.Message.Contains("licence"));
                Assert.That(this.layout.Root.GetFileSystemInfos(), Is.Empty);
            });
        }

        [Test]
        public void An_unknown_export_needs_an_edition()
        {
            this.Refused(this.Source(), this.Request(), "name its edition");
        }

        [Test]
        public void A_known_export_under_another_edition_is_refused()
        {
            this.Refused(this.source, this.Request(Other), "is edition ecss-2026-02-03, not ecss-2025-11-01");
        }

        [Test]
        public void Another_file_under_a_known_edition_is_refused()
        {
            this.Refused(this.Source(new CatalogEntry(Known, "EARM.xlsx", "00")), this.Request(Known), "differs");
        }

        [Test]
        public void An_edition_of_another_body_is_refused()
        {
            this.Refused(this.source, this.Request(EditionId.Parse("nasa-2026-02-03")), "not an ECSS edition");
        }

        [Test]
        public void A_missing_file_is_refused_with_its_path()
        {
            var missing = new FileInfo(Path.Combine(this.workspace.FullName, "missing.xlsx"));

            this.Refused(this.source, this.Request() with { File = missing }, missing.FullName);
        }

        [Test]
        public void An_export_of_another_layout_is_refused()
        {
            var other = new SyntheticEarm().Sheet("Data").Save(Path.Combine(this.workspace.FullName, "other.xlsx"));

            this.Refused(this.Source(), this.Request(Other) with { File = other }, "'Data'");
        }

        [Test]
        public void A_cancelled_import_leaves_nothing_behind()
        {
            using var cancellation = new CancellationTokenSource();
            var reader = new Mock<IEarmReader>();
            reader.Setup(check => check.Check(It.IsAny<FileInfo>())).Callback(cancellation.Cancel);

            Assert.Multiple(() =>
            {
                Assert.That(
                    () => this.Source(reader.Object).ImportAsync(this.Request(Other), cancellation.Token),
                    Throws.InstanceOf<OperationCanceledException>());
                Assert.That(this.Sources(), Is.Empty);
            });
        }

        [TestCase("ECSS-E-ST-10-02", true)]
        [TestCase("ecss-e-st-10-02c", true)]
        [TestCase("NASA-STD-7009", false)]
        [TestCase("ECSSX", false)]
        public void It_owns_the_identifiers_of_ECSS(string identifier, bool owned)
        {
            Assert.That(this.source.Owns(identifier), Is.EqualTo(owned));
        }

        [Test]
        public void It_is_registered_with_the_export_of_3_February_2026()
        {
            using var provider = new ServiceCollection()
                .AddSageKnowledge(options => options.RepositoryRoot = this.layout.Root)
                .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });

            Assert.Multiple(() =>
            {
                Assert.That(provider.GetServices<IStandardsSource>().Single().Body, Is.EqualTo("ecss"));
                Assert.That(provider.GetRequiredService<EcssCatalog>().FindByEdition(Known)?.Sha256, Has.Length.EqualTo(64));
            });
        }

        private static string Hash(FileInfo file) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file.FullName)));

        private ImportRequest Request(EditionId? edition = null) =>
            new() { File = this.file, Edition = edition, LicenceAccepted = true };

        private EcssSource Source(params CatalogEntry[] entries) => this.Source(new EarmReader(), entries);

        private EcssSource Source(IEarmReader reader, params CatalogEntry[] entries)
        {
            var clock = new Mock<TimeProvider>();
            clock.Setup(time => time.GetUtcNow()).Returns(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));
            clock.Setup(time => time.LocalTimeZone).Returns(TimeZoneInfo.Utc);

            return new EcssSource(this.layout, new EcssCatalog(entries), reader, this.WordFiles(), clock.Object, NullLogger<EcssSource>.Instance);
        }

        private WordImporter WordFiles() => new(this.layout, new LegacyWordConverter(new SageKnowledgeOptions()), new WordReader());

        private void Refused(EcssSource refusing, ImportRequest request, string reason)
        {
            Assert.Multiple(() =>
            {
                Assert.That(
                    () => refusing.ImportAsync(request),
                    Throws.InstanceOf<SourceRefusedException>().With.Message.Contains(reason));
                Assert.That(this.Sources(), Is.Empty, "a refused import leaves no file behind");
            });
        }

        /// <summary>Every file in the ECSS sources folder, relative to it.</summary>
        private string[] Sources()
        {
            var folder = new DirectoryInfo(Path.Combine(this.layout.Root.FullName, "sources", "ecss"));

            return folder.Exists
                ? folder.GetFiles("*", SearchOption.AllDirectories)
                    .Select(found => Path.GetRelativePath(folder.FullName, found.FullName).Replace('\\', '/'))
                    .ToArray()
                : [];
        }
    }
}
