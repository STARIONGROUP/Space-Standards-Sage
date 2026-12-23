// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.IO;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;

    /// <summary>
    /// Tests <see cref="SageLayout"/>.
    /// </summary>
    [TestFixture]
    public class SageLayoutTests
    {
        private DirectoryInfo workspace = null!;

        [SetUp]
        public void SetUp() =>
            this.workspace = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-layout-{Guid.NewGuid():N}"));

        [TearDown]
        public void TearDown() => this.workspace.Delete(recursive: true);

        [Test]
        public void An_edition_has_a_folder_per_body_under_sources_and_knowledge()
        {
            var layout = new SageLayout(this.workspace);
            var edition = EditionId.Parse("ecss-2026-02-03");

            Assert.Multiple(() =>
            {
                Assert.That(layout.Sources(edition).FullName, Is.EqualTo(this.PathOf("sources", "ecss", "ecss-2026-02-03")));
                Assert.That(layout.Knowledge(edition).FullName, Is.EqualTo(this.PathOf("knowledge", "ecss", "ecss-2026-02-03")));
                Assert.That(layout.EditionManifest.FullName, Is.EqualTo(this.PathOf("knowledge", "editions.json")));
                Assert.That(this.workspace.GetFileSystemInfos(), Is.Empty, "asking for a path creates nothing");
            });
        }

        [Test]
        public void A_checkout_is_found_from_a_folder_inside_it()
        {
            this.workspace.CreateSubdirectory("sources");
            this.workspace.CreateSubdirectory("knowledge");
            File.WriteAllText(this.PathOf("standards-sage.slnx"), string.Empty);
            var inside = this.workspace.CreateSubdirectory(Path.Combine("tools", "bin"));

            Assert.That(SageLayout.FindCheckout(inside)?.FullName, Is.EqualTo(this.workspace.FullName));
        }

        [Test]
        public void Folders_named_sources_and_knowledge_alone_are_not_a_checkout()
        {
            this.workspace.CreateSubdirectory("knowledge");
            var inside = this.workspace.CreateSubdirectory("sources");

            Assert.That(SageLayout.FindCheckout(inside), Is.Null);
        }

        private string PathOf(params string[] segments) => Path.Combine([this.workspace.FullName, .. segments]);
    }
}
