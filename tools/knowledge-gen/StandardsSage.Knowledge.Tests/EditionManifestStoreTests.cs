// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.IO;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;

    /// <summary>
    /// Tests the edition manifest on disk, through the registered services.
    /// </summary>
    [TestFixture]
    public class EditionManifestStoreTests
    {
        private static readonly EditionManifest Manifest = EditionManifest.Empty
            .WithEdition(Edition("ecss-2025-06-01"))
            .WithEdition(Edition("ecss-2026-02-03"))
            .WithDefault(EditionId.Parse("ecss-2026-02-03"));

        private DirectoryInfo home = null!;

        private string FilePath => Path.Combine(this.home.FullName, "knowledge", "editions.json");

        [SetUp]
        public void SetUp() =>
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-home-{Guid.NewGuid():N}"));

        [TearDown]
        public void TearDown() => this.home.Delete(recursive: true);

        [Test]
        public void A_home_folder_without_a_manifest_reads_as_empty_and_stays_empty()
        {
            using var provider = this.Services();

            Assert.Multiple(() =>
            {
                Assert.That(provider.GetRequiredService<IEditionManifestStore>().Read(), Is.SameAs(EditionManifest.Empty));
                Assert.That(this.home.GetFileSystemInfos(), Is.Empty);
            });
        }

        [Test]
        public void A_manifest_written_by_one_instance_is_read_back_by_another()
        {
            using var first = this.Services();
            using var second = this.Services();

            first.GetRequiredService<IEditionManifestStore>().Write(Manifest);
            var read = second.GetRequiredService<IEditionManifestStore>().Read();

            Assert.Multiple(() =>
            {
                Assert.That(read.GetIds(), Is.EqualTo(Manifest.GetIds()));
                Assert.That(read.DefaultOf("ecss"), Is.EqualTo(EditionId.Parse("ecss-2026-02-03")));
                Assert.That(read.Editions, Is.EqualTo(Manifest.Editions));
            });
        }

        [Test]
        public void The_file_has_a_fixed_form()
        {
            using var provider = this.Services();
            provider.GetRequiredService<IEditionManifestStore>().Write(Manifest);

            const string expected = """
                {
                  "schemaVersion": "1.0.0",
                  "defaults": {
                    "ecss": "ecss-2026-02-03"
                  },
                  "editions": [
                    {
                      "edition": "ecss-2026-02-03",
                      "licenceAcceptedOn": "2026-12-23",
                      "source": {
                        "fileName": "export (1).xlsx",
                        "sha256": "00ff",
                        "verified": true
                      }
                    },
                    {
                      "edition": "ecss-2025-06-01",
                      "licenceAcceptedOn": "2026-12-23",
                      "source": {
                        "fileName": "export (1).xlsx",
                        "sha256": "00ff",
                        "verified": true
                      }
                    }
                  ]
                }

                """;

            Assert.That(File.ReadAllText(this.FilePath), Is.EqualTo(expected.ReplaceLineEndings("\n")));
        }

        [TestCase("")]
        [TestCase("null")]
        [TestCase("{")]
        [TestCase("{}")]
        [TestCase("""{"schemaVersion":"1.0.0","defaults":null,"editions":[]}""")]
        [TestCase("""{"schemaVersion":"1.0.0","defaults":{},"editions":[{"edition":"../../x","licenceAcceptedOn":"2026-12-23","source":{"fileName":"a","sha256":"b","verified":true}}]}""")]
        [TestCase("""{"schemaVersion":"1.0.0","defaults":{"ecss":"ecss-2026-02-03"},"editions":[]}""")]
        public void An_invalid_file_is_refused_with_its_path(string content)
        {
            ReaderSafeFile.WriteAllText(this.FilePath, content);
            using var provider = this.Services();

            Assert.That(
                () => provider.GetRequiredService<IEditionManifestStore>().Read(),
                Throws.InstanceOf<InvalidDataException>().With.Message.Contains(this.FilePath));
        }

        [Test]
        public async Task A_reader_sees_a_whole_manifest_while_another_instance_writes()
        {
            using var first = this.Services();
            using var second = this.Services();
            var writer = first.GetRequiredService<IEditionManifestStore>();
            var reader = second.GetRequiredService<IEditionManifestStore>();
            writer.Write(Manifest);

            var writing = Task.Run(() =>
            {
                for (var i = 0; i < 50; i++)
                {
                    writer.Write(i % 2 == 0 ? EditionManifest.Empty : Manifest);
                }
            });

            while (!writing.IsCompleted)
            {
                Assert.That(reader.Read().Editions, Has.Count.EqualTo(0).Or.Count.EqualTo(2));
                await Task.Delay(5);
            }

            await writing;

            Assert.That(reader.Read().Editions, Has.Count.EqualTo(2));
        }

        private static InstalledEdition Edition(string edition) => new()
        {
            Edition = edition,
            LicenceAcceptedOn = new DateOnly(2026, 12, 23),
            Source = new EditionFile { FileName = "export (1).xlsx", Sha256 = "00ff", Verified = true },
        };

        private ServiceProvider Services() =>
            new ServiceCollection().AddSageKnowledge(options => options.RepositoryRoot = this.home).BuildServiceProvider(
                new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }
}
