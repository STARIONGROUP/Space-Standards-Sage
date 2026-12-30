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
    using StandardsSage.Knowledge.Progress;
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

        private const string KnownFile = "EARM_ECSS_export(DOORS-v1.0_3Feb2026).xlsx";
        private const string NewerFile = "EARM_ECSS_export(DOORS-v1.1_2 Jan 2031).xlsx";

        private DirectoryInfo workspace = null!;
        private FakeSite site = null!;
        private SageLayout layout = null!;
        private FileInfo file = null!;
        private EcssSource source = null!;

        [SetUp]
        public void SetUp()
        {
            this.workspace = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-ecss-{Guid.NewGuid():N}"));
            this.layout = new SageLayout(this.workspace.CreateSubdirectory("home"));
            this.file = SyntheticEarm.Small().Save(Path.Combine(this.workspace.FullName, "my copy (1).xlsx"));
            this.site = new FakeSite();
            this.source = this.Source(new CatalogEntry(Known, FakeSite.AddressOf(KnownFile), Hash(this.file)));
        }

        [TearDown]
        public void TearDown()
        {
            this.site.Dispose();
            this.workspace.Delete(recursive: true);
        }

        [Test]
        public async Task The_newest_known_export_is_downloaded_and_verified_without_asking_the_page()
        {
            var progress = new Mock<IProgress<KnowledgeProgress>>();
            this.site.Publish(KnownFile, this.file);

            var installed = await this.source.FetchAsync(Fetch(), progress.Object);

            Assert.Multiple(() =>
            {
                Assert.That(installed, Is.EqualTo(new InstalledEdition
                {
                    Edition = "ecss-2026-02-03",
                    LicenceAcceptedOn = new DateOnly(2026, 12, 23),
                    Source = new EditionFile { FileName = KnownFile, Sha256 = Hash(this.file), Verified = true },
                }));
                Assert.That(this.Sources(), Is.EqualTo(new[] { "ecss-2026-02-03/earm.xlsx" }));
                Assert.That(this.site.Requests, Is.EqualTo(new[] { FakeSite.AddressOf(KnownFile).AbsoluteUri }));
                progress.Verify(each => each.Report(It.Is<KnowledgeProgress>(value => value.Operation == "fetch" && value.Step == "ecss-2026-02-03")));
            });
        }

        [Test]
        public async Task An_edition_that_only_the_page_lists_is_downloaded_and_not_verified()
        {
            var newer = this.Another();
            this.site.List(KnownFile, NewerFile).Publish(NewerFile, newer);

            var installed = await this.source.FetchAsync(Fetch("ecss-2031-01-02"));

            Assert.Multiple(() =>
            {
                Assert.That((installed.Edition, installed.Source.FileName, installed.Source.Verified), Is.EqualTo(("ecss-2031-01-02", NewerFile, false)));
                Assert.That(installed.Source.Sha256, Is.EqualTo(Hash(newer)));
                Assert.That(this.Sources(), Is.EqualTo(new[] { "ecss-2031-01-02/earm.xlsx" }));
            });
        }

        [Test]
        public async Task A_download_that_fails_leaves_the_copy_there_is()
        {
            this.site.Publish(KnownFile, this.file);
            await this.source.FetchAsync(Fetch());
            this.site.Publish(KnownFile, this.Another());

            Assert.Multiple(() =>
            {
                Assert.That(() => this.source.FetchAsync(Fetch()), Refusal("is not the export Standards Sage knows as ecss-2026-02-03"));
                Assert.That(this.Sources(), Is.EqualTo(new[] { "ecss-2026-02-03/earm.xlsx" }));
                Assert.That(Hash(new FileInfo(Path.Combine(this.layout.Sources(Known).FullName, "earm.xlsx"))), Is.EqualTo(Hash(this.file)));
            });
        }

        [Test]
        public void Nothing_is_asked_without_the_licence_or_for_another_body()
        {
            Assert.Multiple(() =>
            {
                Assert.That(() => this.source.FetchAsync(Fetch() with { LicenceAccepted = false }), Refusal("licence"));
                Assert.That(() => this.source.FetchAsync(Fetch("nasa-2026-02-03")), Refusal("not an ECSS edition"));
                Assert.That(this.site.Requests, Is.Empty);
                Assert.That(this.layout.Root.GetFileSystemInfos(), Is.Empty);
            });
        }

        [Test]
        public void An_edition_that_is_not_offered_is_refused_with_those_that_are()
        {
            this.site.List(KnownFile, NewerFile);

            Assert.Multiple(() =>
            {
                Assert.That(
                    () => this.source.FetchAsync(Fetch("ecss-2030-01-01")),
                    Refusal("ECSS does not offer ecss-2030-01-01; offered: ecss-2031-01-02, ecss-2026-02-03."));
                Assert.That(() => this.Source().FetchAsync(Fetch()), Refusal("no edition is named; offered: ecss-2031-01-02, ecss-2026-02-03."));
                Assert.That(this.Sources(), Is.Empty);
            });
        }

        [Test]
        public void When_the_page_cannot_be_read_a_newer_edition_is_refused_with_the_reason()
        {
            Assert.That(() => this.source.FetchAsync(Fetch("ecss-2031-01-02")), Refusal("404 (NotFound)"));
        }

        [Test]
        public void A_known_file_under_another_date_is_refused()
        {
            this.site.List(NewerFile).Publish(NewerFile, this.file);

            Assert.That(() => this.source.FetchAsync(Fetch("ecss-2031-01-02")), Refusal("is edition ecss-2026-02-03, not ecss-2031-01-02"));
        }

        [Test]
        public async Task What_is_offered_is_what_is_known_and_what_the_page_has_that_is_newer()
        {
            this.site.List("EARM_5Oct2022.xlsx", KnownFile, "EARM_1Mar2026.xlsx", NewerFile, "EARM_2Jan2031_incl.-Statistics.xlsx");

            var (offers, warnings) = await this.source.DiscoverAsync();

            Assert.Multiple(() =>
            {
                Assert.That(
                    offers.Select(offer => (offer.Edition.ToString(), offer.FileName, offer.Verified)),
                    Is.EqualTo(new[] { ("ecss-2031-01-02", NewerFile, false), ("ecss-2026-03-01", "EARM_1Mar2026.xlsx", false), ("ecss-2026-02-03", KnownFile, true) }));
                Assert.That(offers[0].Address, Is.EqualTo(FakeSite.AddressOf(NewerFile)));
                Assert.That(warnings, Is.Empty);
            });
        }

        [TestCase(null, "404 (NotFound). These are the editions Standards Sage knows")]
        [TestCase("<p>We moved.</p>", "lists no EARM export")]
        [TestCase("<a href=\"/a/EARM_v2.xlsx\">a</a>", "also lists https://ecss.nl/a/EARM_v2.xlsx, which can be a newer edition")]
        public async Task A_page_that_is_not_understood_gives_what_is_known_with_a_warning(string? html, string warning)
        {
            if (html is not null)
            {
                this.site.Page(html);
            }

            var (offers, warnings) = await this.source.DiscoverAsync();

            Assert.Multiple(() =>
            {
                Assert.That(offers.Single().Edition, Is.EqualTo(Known));
                Assert.That(warnings.Single(), Does.StartWith("https://ecss.nl/earm/").And.Contain(warning));
            });
        }

        [TestCase("https://www.ecss.nl/a/EARM_4Mar2027.xlsx", true)]
        [TestCase("http://ecss.nl/a/EARM_4Mar2027.xlsx", true)]
        [TestCase("https://ecss.nl/a/EARM_4Mar2027.xlsm", true)]
        [TestCase("https://ecss.nl/a/EARM_4Mar2027.zip", true)]
        [TestCase("https://ecss.nl/a/ECSS_EARM_4Mar2027.xlsx", true)]
        [TestCase("https://ecss.nl/a/EARM_export[4Mar2027].xlsx", true)]
        [TestCase("https://ecss.nl/a/EARM_v1.1_Feb2026.xlsx", true, Description = "of the month of the newest known one")]
        [TestCase("https://ecss.nl/a/EARM_v1.1_3Feb2026.xlsx", true, Description = "of the same day, but another file")]
        [TestCase("https://ecss.nl/a/EARM_31Jan2026.xlsx", false, Description = "older")]
        [TestCase("http://ecss.nl/a/EARM_5Oct2022.zip", false, Description = "older")]
        [TestCase("http://ecss.nl/wp-content/uploads/2031/01/" + KnownFile, false, Description = "the known file itself")]
        [TestCase("https://ecss.nl/a/EARM_2Jan2031.zip", false, Description = "also offered as a workbook")]
        [TestCase("https://ecss.nl/a/EARM_guide.pdf", false)]
        public async Task A_link_that_can_be_a_newer_edition_is_never_passed_over_in_silence(string address, bool isTold)
        {
            this.site.Page($"<a href=\"{FakeSite.AddressOf(KnownFile)}\">a</a><a href=\"{FakeSite.AddressOf(NewerFile)}\">b</a><a href=\"{address}\">c</a>");

            var (offers, warnings) = await this.source.DiscoverAsync();

            Assert.Multiple(() =>
            {
                Assert.That(offers.Select(offer => offer.FileName), Is.EqualTo(new[] { NewerFile, KnownFile }), "it is not offered");
                Assert.That(warnings, isTold ? Has.One.Contains($"also lists {new Uri(address).AbsoluteUri}, which") : Is.Empty);
            });
        }

        [Test]
        public void The_known_exports_are_named_by_the_date_in_their_file_name()
        {
            Assert.Multiple(() =>
            {
                Assert.That(EcssCatalog.Known.Newest?.Edition, Is.EqualTo(Known));
                Assert.That(
                    EcssCatalog.Known.Entries.Select(entry => EarmLinks.EditionOf(EarmLinks.FileNameOf(entry.Address))),
                    Is.EqualTo(EcssCatalog.Known.Entries.Select(entry => entry.Edition)).And.Unique);
                Assert.That(EcssCatalog.Known.Entries.Select(entry => entry.Sha256), Has.All.Match("^[0-9a-f]{64}$"));
                Assert.That(EcssCatalog.Known.Entries.Select(entry => entry.Sha256), Is.Unique);
            });
        }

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
            this.Refused(this.Source(new CatalogEntry(Known, FakeSite.AddressOf(KnownFile), "00")), this.Request(Known), "differs");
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

        private static FetchRequest Fetch(string? edition = null) =>
            new() { Edition = edition is null ? null : EditionId.Parse(edition), LicenceAccepted = true };

        private static NUnit.Framework.Constraints.IResolveConstraint Refusal(string reason) =>
            Throws.InstanceOf<SourceRefusedException>().With.Message.Contains(reason);

        private static string Hash(FileInfo file) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file.FullName)));

        private FileInfo Another() => new SyntheticEarm().DataSheet("Current").DataSheet("Superseded")
            .Save(Path.Combine(this.workspace.FullName, "another.xlsx"));

        private ImportRequest Request(EditionId? edition = null) =>
            new() { File = this.file, Edition = edition, LicenceAccepted = true };

        private EcssSource Source(params CatalogEntry[] entries) => this.Source(new EarmReader(), entries);

        private EcssSource Source(IEarmReader reader, params CatalogEntry[] entries)
        {
            var clock = new Mock<TimeProvider>();
            clock.Setup(time => time.GetUtcNow()).Returns(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));
            clock.Setup(time => time.LocalTimeZone).Returns(TimeZoneInfo.Utc);

            return new EcssSource(this.layout, new EcssCatalog(entries), new EcssSite(this.site, new SageKnowledgeOptions()), reader, this.WordFiles(), clock.Object, NullLogger<EcssSource>.Instance);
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
