// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using Moq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Sources;

    /// <summary>
    /// Tests <see cref="EditionCheck"/>: what is offered beside what is installed, and whether it is newer.
    /// </summary>
    [TestFixture]
    public class EditionCheckTests
    {
        [TestCase("ecss-2030-01-01 ecss-2029-01-01", "ecss-2029-01-01", "ecss-2030-01-01")]
        [TestCase("ecss-2030-01-01 ecss-2029-01-01", "ecss-2030-01-01 ecss-2029-01-01", null)]
        [TestCase("ecss-2030-01-01", "ecss-2031-01-01", null, Description = "an installed one can be newer than what is offered")]
        [TestCase("ecss-2030-01-01 ecss-2029-01-01", "", "ecss-2030-01-01")]
        [TestCase("ecss-2030-01-01", "other-2031-01-01", "ecss-2030-01-01", Description = "that is of another body")]
        [TestCase("", "ecss-2030-01-01", null)]
        [TestCase("", "", null)]
        public async Task The_newest_one_offered_is_named_when_nothing_installed_is_as_new(string offered, string installed, string? newer)
        {
            var body = (await Check(offered, installed)).Bodies.Single();

            Assert.That(body.Newer, Is.EqualTo(newer));
        }

        [Test]
        public async Task The_answer_has_what_is_offered_and_what_is_installed()
        {
            var body = (await Check("ecss-2030-01-01 ecss-2029-01-01", "ecss-2028-01-01 ecss-2029-01-01 other-2031-01-01", "careful")).Bodies.Single();

            Assert.Multiple(() =>
            {
                Assert.That((body.Body, body.Default), Is.EqualTo(("ecss", "ecss-2028-01-01")));
                Assert.That(body.Installed, Is.EqualTo(new[] { "ecss-2029-01-01", "ecss-2028-01-01" }));
                Assert.That(body.Offered, Is.EqualTo(new[]
                {
                    new OfferedEdition("ecss-2030-01-01", "a file.xlsx", "https://ecss.nl/a%20file.xlsx", Verified: true, IsInstalled: false),
                    new OfferedEdition("ecss-2029-01-01", "a file.xlsx", "https://ecss.nl/a%20file.xlsx", Verified: true, IsInstalled: true),
                }));
                Assert.That(body.Warnings, Is.EqualTo(new[] { "careful" }));
            });
        }

        private static Task<EditionsAnswer> Check(string offered, string installed, params string[] warnings)
        {
            var source = new Mock<IStandardsSource>();
            source.Setup(each => each.Body).Returns("ecss");
            source.Setup(each => each.DiscoverAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new EditionOffers(
                [.. Ids(offered).Select(id => new EditionOffer(EditionId.Parse(id), "a file.xlsx", new Uri("https://ecss.nl/a file.xlsx"), Verified: true))],
                warnings));
            var manifests = new Mock<IEditionManifestStore>();
            manifests.Setup(each => each.Read()).Returns(Ids(installed).Aggregate(EditionManifest.Empty, (manifest, id) => manifest.WithEdition(new InstalledEdition
            {
                Edition = id,
                LicenceAcceptedOn = new DateOnly(2026, 12, 29),
                Source = new EditionFile { FileName = "earm.xlsx", Sha256 = new string('0', 64), Verified = true },
            })));

            return new EditionCheck([source.Object], manifests.Object).RunAsync();
        }

        private static IEnumerable<string> Ids(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }
}
