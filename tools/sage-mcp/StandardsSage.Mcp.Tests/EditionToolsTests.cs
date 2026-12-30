// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Mcp.Tests
{
    using System;
    using System.IO;
    using System.Threading;

    using ModelContextProtocol;

    using Moq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Progress;
    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Sources;
    using StandardsSage.Mcp.Tools;

    /// <summary>
    /// Tests what <see cref="EditionTools"/> says when an edition cannot be generated, which no workbook does on
    /// purpose.
    /// </summary>
    [TestFixture]
    public class EditionToolsTests
    {
        [TestCase(false, "The edition is not installed.")]
        [TestCase(true, "can now be out of date")]
        public void An_edition_that_cannot_be_generated_is_an_error_that_says_what_is_left(bool isInstalled, string expected)
        {
            var edition = EditionId.Parse("ecss-2031-01-02");
            var operations = new Mock<IEditionOperations>();
            operations
                .Setup(each => each.InstallAsync(
                    It.IsAny<ImportRequest>(), true, It.IsAny<IProgress<KnowledgeProgress>?>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new EditionSetup(
                    new InstalledEdition
                    {
                        Edition = edition.ToString(),
                        LicenceAcceptedOn = new DateOnly(2026, 12, 26),
                        Source = new EditionFile { FileName = "export.xlsx", Sha256 = "00", Verified = false },
                    },
                    new SageBuild(edition, [], new ArtifactRefusal("requirements", "a row would be lost")),
                    isInstalled,
                    IsDefault: false));
            var tools = new EditionTools(Mock.Of<ISageQuery>(), operations.Object, Mock.Of<IEditionCheck>());

            Assert.That(
                () => tools.Install(acceptLicence: true, Path.Combine(Path.GetTempPath(), "export.xlsx")),
                Throws.InstanceOf<McpException>().With.Message.Contains("a row would be lost").And.Message.Contains(expected));
        }
    }
}
