// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Threading;
    using System.Threading.Tasks;

    using Moq;

    using NUnit.Framework;

    using Quillwright.Doc;
    using Quillwright.Model;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Progress;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources;
    using StandardsSage.Knowledge.Sources.Ecss;

    [TestFixture]
    public class WordImporterTests
    {
        private static readonly EditionId Edition = EditionId.Parse("ecss-2026-02-03");
        private static readonly StandardDesignation[] Standards =
            [StandardDesignation.Parse("ECSS-X-ST-10C-Rev.1"), StandardDesignation.Parse("ECSS-X-ST-20C")];

        private DirectoryInfo workspace = null!;
        private SageLayout layout = null!;

        [SetUp]
        public void SetUp()
        {
            this.workspace = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-import-{Guid.NewGuid():N}"));
            this.layout = new SageLayout(this.workspace.CreateSubdirectory("home"));
        }

        [TearDown]
        public void TearDown() => this.workspace.Delete(recursive: true);

        [Test]
        public async Task A_file_is_copied_to_the_folder_of_its_standard_and_replaces_the_earlier_one()
        {
            await this.Import(this.Word("ECSS-X-ST-10C-Rev.1(1May2019)_Annex A.docx"));
            await this.Import(this.Word("ECSS-X-ST-10C-Rev.1(1May2019).docx"));
            var file = this.Word("ECSS-X-ST-10C_Rev.1(2May2019).docx");
            file.IsReadOnly = true;

            var import = await this.Import(file);
            await this.Import(file);
            file.IsReadOnly = false;

            Assert.Multiple(() =>
            {
                Assert.That(import.Refused, Is.Empty);
                Assert.That(import.Imported, Is.EqualTo(new[]
                {
                    new EditionDocument
                    {
                        Standard = "ECSS-X-ST-10C-Rev.1",
                        FileName = "ECSS-X-ST-10C_Rev.1(2May2019).docx",
                        Sha256 = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file.FullName))),
                        IsAnnex = false,
                    },
                }));
                Assert.That(this.Sources(), Is.EqualTo(new[]
                {
                    "word/ECSS-X-ST-10C-Rev.1/ECSS-X-ST-10C-Rev.1(1May2019)_Annex A.docx",
                    "word/ECSS-X-ST-10C-Rev.1/ECSS-X-ST-10C_Rev.1(2May2019).docx",
                }));
            });
        }

        [Test]
        public async Task The_glossary_is_taken_although_the_edition_does_not_have_it()
        {
            var import = await this.Import(this.Word("ECSS-S-ST-00-01C_Rev.1(1May2019).docx"));

            Assert.Multiple(() =>
            {
                Assert.That(import.Imported.Single().Standard, Is.EqualTo("ECSS-S-ST-00-01C-Rev.1"));
                Assert.That(this.Sources(), Is.EqualTo(new[] { "word/ECSS-S-ST-00-01C-Rev.1/ECSS-S-ST-00-01C_Rev.1(1May2019).docx" }));
                Assert.That(
                    () => this.Import(this.Word("ECSS-S-ST-00-01C-DRAFT1(1May2029).docx")),
                    Throws.InstanceOf<SourceRefusedException>().With.Message.Contains("is a draft"),
                    "a draft defines nothing yet");
                Assert.That(() => this.Import(this.Word("ECSS-S-ST-00-02C(1May2029).docx")), Throws.InstanceOf<SourceRefusedException>());
            });
        }

        [Test]
        public async Task A_draft_does_not_replace_the_standard_it_is_named_after()
        {
            await this.Import(this.Word("ECSS-X-ST-20C(1May2019).docx"));

            Assert.Multiple(() =>
            {
                Assert.That(
                    () => this.Import(this.Word("ECSS-X-ST-20C(Draft for review).docx")),
                    Throws.InstanceOf<SourceRefusedException>().With.Message.EqualTo("'ECSS-X-ST-20C(Draft for review).docx' is a draft. Import the published standard"));
                Assert.That(this.Sources(), Is.EqualTo(new[] { "word/ECSS-X-ST-20C/ECSS-X-ST-20C(1May2019).docx" }));
            });
        }

        [Test]
        public async Task Of_a_package_a_draft_is_named_and_the_published_standard_is_imported()
        {
            string[] names = ["ECSS-X-ST-20C DIR1.docx", "ECSS-X-ST-20C(1May2019).docx", "ECSS-X-ST-99C-DFR1.docx"];

            foreach (var name in names)
            {
                this.Word(name);
            }

            var import = await this.Importer().ImportAsync(this.Package([.. names.Select(name => (name, name))]), Edition, Standards);

            Assert.Multiple(() =>
            {
                Assert.That(import.Imported.Select(document => document.FileName), Is.EqualTo(new[] { names[1] }));
                Assert.That(import.Refused.Select(refused => refused.FileName), Is.EqualTo(new[] { names[0], names[2] }));
                Assert.That(import.Refused.Select(refused => refused.Reason), Has.All.Contains("is a draft"), "also of a standard that the edition does not have");
                Assert.That(this.Sources(), Is.EqualTo(new[] { "word/ECSS-X-ST-20C/ECSS-X-ST-20C(1May2019).docx" }));
            });
        }

        [Test]
        public async Task Of_a_package_the_files_that_can_be_used_are_imported_and_the_others_are_named()
        {
            this.Word("ECSS-X-ST-10C_Rev.1.docx");
            this.Word("ECSS-X-ST-20C(1).docx");
            this.Word("ECSS-X-ST-20C(2).docx");
            this.Word("ECSS-X-ST-99C.docx");
            File.WriteAllText(this.PathOf("ECSS-X-ST-20C(3).docx"), "damaged");
            var package = this.Package(
                ("a/ECSS-X-ST-10C_Rev.1.docx", "ECSS-X-ST-10C_Rev.1.docx"),
                ("../../ECSS-X-ST-20C(1).docx", "ECSS-X-ST-20C(1).docx"),
                ("ECSS-X-ST-20C(2).docx", "ECSS-X-ST-20C(2).docx"),
                ("ECSS-X-ST-20C(3).docx", "ECSS-X-ST-20C(3).docx"),
                ("ECSS-X-ST-99C.docx", "ECSS-X-ST-99C.docx"),
                ("readme.txt", "ECSS-X-ST-99C.docx"));

            var told = new List<KnowledgeProgress>();
            var progress = new Mock<IProgress<KnowledgeProgress>>();
            progress.Setup(each => each.Report(It.IsAny<KnowledgeProgress>())).Callback((KnowledgeProgress each) =>
            {
                lock (told)
                {
                    told.Add(each);
                }
            });

            var import = await this.Importer().ImportAsync(package, Edition, Standards, progress.Object);

            Assert.Multiple(() =>
            {
                Assert.That(told, Has.Count.EqualTo(5));
                Assert.That(told.Select(each => (each.Operation, each.Total)).Distinct(), Is.EqualTo(new[] { ("import", 5) }));
                Assert.That(told.Select(each => each.Done), Is.EquivalentTo(new[] { 1, 2, 3, 4, 5 }));
                Assert.That(import.Imported.Select(document => document.FileName), Is.EqualTo(new[] { "ECSS-X-ST-10C_Rev.1.docx", "ECSS-X-ST-20C(1).docx" }));
                Assert.That(import.Refused.Select(document => document.FileName), Is.EqualTo(new[] { "ECSS-X-ST-20C(2).docx", "ECSS-X-ST-20C(3).docx", "ECSS-X-ST-99C.docx" }));
                Assert.That(import.Refused[0].Reason, Does.Contain("in 'ECSS-X-ST-20C(1).docx' too"));
                Assert.That(import.Refused[1].Reason, Does.StartWith("'ECSS-X-ST-20C(3).docx' cannot be read"), "the name is that of the user's file");
                Assert.That(import.Refused[2].Reason, Does.Contain("not named after a standard"));
                Assert.That(
                    this.Sources(),
                    Is.EqualTo(new[] { "word/ECSS-X-ST-10C-Rev.1/ECSS-X-ST-10C_Rev.1.docx", "word/ECSS-X-ST-20C/ECSS-X-ST-20C(1).docx" }),
                    "nothing is written outside the sources, whatever path the package gives");
            });
        }

        [Test]
        public async Task Of_a_standard_in_both_formats_the_newer_one_is_used_and_of_two_with_one_name_the_first_that_can_be_read()
        {
            await this.OldWord("ECSS-X-ST-10C-Rev.1.doc");
            this.Word("ECSS-X-ST-10C-Rev.1.docx");
            await this.OldWord("ECSS-X-ST-10C-Rev.1 Annex A.doc");
            this.Word("ECSS-X-ST-10C-Rev.1 Annex A.docx");
            this.Word("good.docx");
            await File.WriteAllTextAsync(this.PathOf("damaged.docx"), "damaged");

            var import = await this.Import(this.Package(
                ("ECSS-X-ST-10C-Rev.1.doc", "ECSS-X-ST-10C-Rev.1.doc"),
                ("ECSS-X-ST-10C-Rev.1.docx", "ECSS-X-ST-10C-Rev.1.docx"),
                ("ECSS-X-ST-10C-Rev.1 Annex A.doc", "ECSS-X-ST-10C-Rev.1 Annex A.doc"),
                ("ECSS-X-ST-10C-Rev.1 Annex A.docx", "ECSS-X-ST-10C-Rev.1 Annex A.docx"),
                ("a/ECSS-X-ST-20C.docx", "damaged.docx"),
                ("b/ECSS-X-ST-20C.docx", "good.docx"),
                ("c/ECSS-X-ST-20C.docx", "good.docx")));

            Assert.Multiple(() =>
            {
                Assert.That(
                    import.Imported.Select(document => document.FileName),
                    Is.EqualTo(new[] { "ECSS-X-ST-10C-Rev.1 Annex A.docx", "ECSS-X-ST-10C-Rev.1.docx", "ECSS-X-ST-20C.docx" }));
                Assert.That(
                    import.Refused.Select(document => document.FileName),
                    Is.EqualTo(new[] { "ECSS-X-ST-20C.docx", "ECSS-X-ST-20C.docx", "ECSS-X-ST-10C-Rev.1 Annex A.doc", "ECSS-X-ST-10C-Rev.1.doc" }));
                Assert.That(this.Sources(), Has.Count.EqualTo(3));
            });
        }

        [Test]
        public async Task An_import_that_fails_leaves_the_earlier_file()
        {
            var good = this.Word("ECSS-X-ST-20C(1).docx");
            await this.Import(good);
            await File.WriteAllTextAsync(this.PathOf("ECSS-X-ST-20C(2).docx"), "damaged");
            using var cancelled = new CancellationTokenSource();
            var old = await this.OldWord("ECSS-X-ST-20C(3).doc");

            this.Refused("ECSS-X-ST-20C(2).docx", "'ECSS-X-ST-20C(2).docx' cannot be read");
            Assert.That(
                () => this.Importer(this.Cancelling(cancelled)).ImportAsync(old, Edition, Standards, null, cancelled.Token),
                Throws.InstanceOf<OperationCanceledException>());

            Assert.Multiple(() =>
            {
                Assert.That(this.Sources(), Is.EqualTo(new[] { "word/ECSS-X-ST-20C/ECSS-X-ST-20C(1).docx" }));
                Assert.That(
                    File.ReadAllBytes(this.layout.Word(Edition, Standards[1]).GetFiles().Single().FullName),
                    Is.EqualTo(File.ReadAllBytes(good.FullName)));
            });
        }

        [Test]
        public async Task A_cancelled_conversion_is_not_a_refusal()
        {
            var file = await this.OldWord("ECSS-X-ST-20C.doc");
            var target = new FileInfo(this.PathOf("target.docx"));

            Assert.Multiple(() =>
            {
                Assert.That(
                    () => new LegacyWordConverter(new SageKnowledgeOptions()).ConvertAsync(file, target, new CancellationToken(canceled: true)),
                    Throws.InstanceOf<OperationCanceledException>());
                Assert.That(target.Exists, Is.False);
            });
        }

        [Test]
        public async Task A_file_in_the_older_format_is_converted()
        {
            var file = await this.OldWord("ECSS-X-ST-20C.doc");

            var import = await this.Import(file);
            var converted = this.layout.Word(Edition, Standards[1]).GetFiles().Single();

            Assert.Multiple(() =>
            {
                Assert.That(import.Imported.Single().FileName, Is.EqualTo("ECSS-X-ST-20C.doc"));
                Assert.That(converted.Name, Is.EqualTo("ECSS-X-ST-20C.docx"));
                Assert.That(new WordReader().Read(converted).Paragraphs.Select(paragraph => paragraph.Text), Is.EqualTo(new[] { "The gizmo is blue." }));
            });
        }

        [Test]
        public void What_cannot_be_used_is_refused_and_leaves_nothing_behind()
        {
            File.WriteAllText(this.PathOf("ECSS-X-ST-20C.doc"), "damaged");
            File.WriteAllText(this.PathOf("ECSS-X-ST-20C.pdf"), "a pdf");
            File.WriteAllText(this.PathOf("damaged.zip"), "damaged");
            this.Word("other.docx");
            new SyntheticWord().Paragraph("heading 1", string.Empty).Save(this.PathOf("ECSS-X-ST-20C.docx"));

            Assert.Multiple(() =>
            {
                this.Refused("nothing.docx", "there is no file");
                this.Refused("ECSS-X-ST-20C.doc", "cannot be converted");
                this.Refused("ECSS-X-ST-20C.pdf", "is not a Word file");
                this.Refused("ECSS-X-ST-20C.docx", "holds no text");
                this.Refused("damaged.zip", "cannot be opened as a package");
                this.Refused(this.Package(("readme.txt", "other.docx")).Name, "holds no Word file");
                this.Refused(this.Package(("a.docx", "other.docx"), ("b.docx", "other.docx")).Name, "none of the 2 Word files");
                Assert.That(this.Sources(), Is.Empty);
                Assert.That(this.layout.Sources(Edition).GetDirectories(), Is.Empty);
            });
        }

        [Test]
        public async Task A_conversion_that_takes_too_long_is_given_up()
        {
            var file = await this.OldWord("ECSS-X-ST-20C.doc");
            var target = new FileInfo(this.PathOf("target.docx"));

            Assert.Multiple(() =>
            {
                Assert.That(
                    () => new LegacyWordConverter(new SageKnowledgeOptions { ConversionLimit = TimeSpan.Zero }).ConvertAsync(file, target),
                    Throws.InstanceOf<SourceRefusedException>().With.Message.Contains("not converted within 0 seconds"));
                Assert.That(target.Exists, Is.False);
            });
        }

        [Test]
        public void A_cancelled_import_changes_nothing()
        {
            using var cancelled = new CancellationTokenSource();
            var file = new FileInfo(this.PathOf("ECSS-X-ST-20C.doc"));
            File.WriteAllText(file.FullName, "anything");

            Assert.Multiple(() =>
            {
                Assert.That(
                    () => this.Importer(this.Cancelling(cancelled)).ImportAsync(file, Edition, Standards, null, cancelled.Token),
                    Throws.InstanceOf<OperationCanceledException>());
                Assert.That(this.Sources(), Is.Empty);
            });
        }

        private WordImporter Importer(ILegacyWordConverter? converter = null) =>
            new(this.layout, converter ?? new LegacyWordConverter(new SageKnowledgeOptions()), new WordReader());

        private Task<DocumentsImport> Import(FileInfo file) => this.Importer().ImportAsync(file, Edition, Standards);

        private ILegacyWordConverter Cancelling(CancellationTokenSource source)
        {
            var converter = new Mock<ILegacyWordConverter>();
            converter
                .Setup(each => each.ConvertAsync(It.IsAny<FileInfo>(), It.IsAny<FileInfo>(), It.IsAny<CancellationToken>()))
                .Returns((FileInfo _, FileInfo target, CancellationToken _) =>
                {
                    this.Word("ready.docx").CopyTo(target.FullName);
                    source.Cancel();

                    return Task.CompletedTask;
                });

            return converter.Object;
        }

        private void Refused(string name, string reason) =>
            Assert.That(
                () => this.Import(new FileInfo(this.PathOf(name))),
                Throws.InstanceOf<SourceRefusedException>().With.Message.Contains(reason));

        private FileInfo Word(string name) => new SyntheticWord().Paragraph("require:level1", "The gizmo is blue.").Save(this.PathOf(name));

        private async Task<FileInfo> OldWord(string name)
        {
            var file = new FileInfo(this.PathOf(name));
            await DocWriter.SaveAsync(await WordDocument.LoadAsync(this.Word("new.docx").FullName), file.FullName);

            return file;
        }

        private FileInfo Package(params (string Entry, string File)[] files)
        {
            var package = new FileInfo(this.PathOf($"{Guid.NewGuid():N}.zip"));
            using var archive = ZipFile.Open(package.FullName, ZipArchiveMode.Create);

            foreach (var (entry, file) in files)
            {
                archive.CreateEntryFromFile(this.PathOf(file), entry);
            }

            return package;
        }

        private string PathOf(string name) => Path.Combine(this.workspace.FullName, name);

        private List<string> Sources() =>
            [
                .. this.workspace.CreateSubdirectory("home").EnumerateFiles("*", SearchOption.AllDirectories)
                    .Select(file => Path.GetRelativePath(this.layout.Sources(Edition).FullName, file.FullName).Replace('\\', '/'))
                    .Order(StringComparer.Ordinal),
            ];
    }
}
