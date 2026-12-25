// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.IO;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Tests <see cref="DocumentCache"/>.
    /// </summary>
    [TestFixture]
    public class DocumentCacheTests
    {
        private FileInfo file = null!;
        private DocumentCache cache = null!;

        [SetUp]
        public void SetUp()
        {
            this.file = new FileInfo(Path.Combine(Path.GetTempPath(), $"standards-sage-cache-{Guid.NewGuid():N}.json"));
            this.cache = new DocumentCache();
        }

        [TearDown]
        public void TearDown() => this.file.Delete();

        [Test]
        public void A_document_is_read_once_until_its_file_changes()
        {
            this.Write("ecss-2026-02-03", new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

            var first = this.Get();
            var again = this.Get();

            // The same size, so only the write time tells.
            this.Write("ecss-2025-11-01", new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc));

            Assert.Multiple(() =>
            {
                Assert.That(first.Edition, Is.EqualTo("ecss-2026-02-03"));
                Assert.That(again, Is.SameAs(first));
                Assert.That(this.Get().Edition, Is.EqualTo("ecss-2025-11-01"));
            });
        }

        [Test]
        public void A_document_whose_file_is_gone_is_not_given_from_memory()
        {
            this.Write("ecss-2026-02-03", DateTime.UtcNow);
            this.Get();
            File.Delete(this.file.FullName);

            this.Unreadable("does not exist");
        }

        [TestCase("", "not a valid generated file")]
        [TestCase("null", "is empty")]
        [TestCase("{", "not a valid generated file")]
        [TestCase("{\"schemaVersion\":\"1.0.0\",\"edition\":\"ecss-2026-02-03\"}", "not a valid generated file")]
        [TestCase("{\"schemaVersion\":\"1.0.0\",\"edition\":null,\"standards\":[]}", "not a valid generated file")]
        [TestCase("{\"schemaVersion\":\"2.0.0\",\"edition\":\"ecss-2026-02-03\",\"standards\":[]}", "another version")]
        public void A_file_that_is_no_current_document_is_an_error_that_names_it(string content, string reason)
        {
            File.WriteAllText(this.file.FullName, content);

            this.Unreadable(reason);
        }

        [Test]
        public void A_file_that_cannot_be_read_is_an_error_that_names_it()
        {
            this.Write("ecss-2026-02-03", DateTime.UtcNow);

            // Held open by another program for longer than a read is tried again.
            using var held = new FileStream(this.file.FullName, FileMode.Open, FileAccess.Read, FileShare.None);

            this.Unreadable("could not be read");
        }

        private void Write(string edition, DateTime written)
        {
            File.WriteAllText(this.file.FullName, $"{{\"schemaVersion\":\"1.0.0\",\"edition\":\"{edition}\",\"standards\":[]}}");
            File.SetLastWriteTimeUtc(this.file.FullName, written);
        }

        private StandardsDocument Get() => this.cache.Get(
            this.file,
            RecordsJsonContext.Default.StandardsDocument,
            document => document.SchemaVersion == StandardsDocument.CurrentSchemaVersion);

        private void Unreadable(string reason) => Assert.That(
            this.Get,
            Throws.InstanceOf<KnowledgeUnreadableException>().With.Message.Contains(reason).And.Message.Contains(this.file.FullName));
    }
}
