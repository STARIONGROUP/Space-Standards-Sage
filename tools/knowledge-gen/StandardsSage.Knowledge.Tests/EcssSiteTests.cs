// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net.Http;
    using System.Net.Sockets;
    using System.Security.Cryptography;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;

    using Moq;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Progress;
    using StandardsSage.Knowledge.Sources;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Tests <see cref="EcssSite"/> on a website that is not there: what it downloads, and what it says when that fails.
    /// </summary>
    [TestFixture]
    public class EcssSiteTests
    {
        private const string Name = "EARM_2Jan2031.xlsx";

        private DirectoryInfo workspace = null!;
        private FileInfo target = null!;
        private FakeSite fake = null!;
        private List<KnowledgeProgress> reports = null!;

        [SetUp]
        public void SetUp()
        {
            this.workspace = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-site-{Guid.NewGuid():N}"));
            this.target = new FileInfo(Path.Combine(this.workspace.FullName, "copy"));
            this.fake = new FakeSite();
            this.reports = [];
        }

        [TearDown]
        public void TearDown()
        {
            this.fake.Dispose();
            this.workspace.Delete(recursive: true);
        }

        [TestCase(true, "1.4 of 1.4 MB", 1401)]
        [TestCase(false, "1.4 MB", 0, Description = "the site does not say how large it is")]
        public async Task A_download_is_complete_and_reports_how_much_is_there(bool hasSize, string last, int total)
        {
            var content = RandomNumberGenerator.GetBytes((1400 * 1024) + 1);
            this.fake.Publish(FakeSite.AddressOf(Name), () => hasSize ? new ByteArrayContent(content) : new StreamContent(new Unsized(content)));

            var hash = await this.Download();
            var done = this.reports.Select(report => report.Done).ToList();

            Assert.Multiple(() =>
            {
                Assert.That(File.ReadAllBytes(this.target.FullName), Is.EqualTo(content));
                Assert.That(hash, Is.EqualTo(Convert.ToHexStringLower(SHA256.HashData(content))));
                Assert.That(done, Is.Ordered.And.Count.InRange(4, 8), "now and then, and not for every piece");
                Assert.That(this.reports[^1], Is.EqualTo(new KnowledgeProgress("fetch", "ecss-2031-01-02", 1401, total, last)));
            });
        }

        [Test]
        public void What_is_not_there_is_refused_with_its_address_and_another_way()
        {
            Assert.That(
                () => this.Download(),
                Refused($"{FakeSite.AddressOf(Name)} could not be downloaded: the site answered 404 (NotFound). You can download it with a browser from https://ecss.nl/earm/"));
        }

        [Test]
        public void The_page_is_refused_when_it_cannot_be_read()
        {
            Assert.That(() => this.Site().ReadLinksAsync(), Refused("https://ecss.nl/earm/ could not be read: the site answered 404 (NotFound)"));
        }

        [Test]
        public void A_site_that_cannot_be_reached_is_refused_with_the_reason()
        {
            this.fake.Publish(EcssSite.Page, () => throw new HttpRequestException("No such host is known."));

            Assert.That(() => this.Site().ReadLinksAsync(), Refused("could not be read: No such host is known"));
        }

        [Test]
        public void A_download_that_stands_still_is_given_up()
        {
            this.fake.Publish(FakeSite.AddressOf(Name), () => new StreamContent(new Slow(TimeSpan.FromSeconds(10), 1)));

            Assert.That(() => this.Download(stall: TimeSpan.FromMilliseconds(50)), Refused("the site takes too long to answer"));
        }

        [Test]
        public void A_download_that_is_too_large_is_given_up()
        {
            this.fake.Publish(FakeSite.AddressOf(Name), () => new StreamContent(new Slow(TimeSpan.Zero, 2 * EcssSite.MaximumSize)));

            Assert.Multiple(() =>
            {
                Assert.That(() => this.Download(), Refused("it is larger than 200 MB"));
                Assert.That(new FileInfo(this.target.FullName).Length, Is.LessThanOrEqualTo(EcssSite.MaximumSize));
            });
        }

        [Test]
        public void A_download_that_breaks_off_is_refused_with_another_way([Values] bool isReset)
        {
            this.fake.Publish(FakeSite.AddressOf(Name), () => new StreamContent(new Slow(TimeSpan.Zero, 1000, () => throw (isReset
                ? new IOException("The connection was reset.", new SocketException())
                : new HttpIOException(HttpRequestError.ResponseEnded, "The connection was closed.")))));

            Assert.That(
                () => this.Download(),
                Throws.InstanceOf<SourceRefusedException>().With.Message.Contains(FakeSite.AddressOf(Name).AbsoluteUri)
                    .And.Message.Contains("The connection was").And.Message.Contains("https://ecss.nl/earm/"));
        }

        [Test]
        public void A_file_that_cannot_be_written_is_no_fault_of_the_site()
        {
            this.fake.Publish(FakeSite.AddressOf(Name), () => new ByteArrayContent([1]));
            File.WriteAllText(this.target.FullName, "there already");

            Assert.That(() => this.Download(), Throws.InstanceOf<IOException>());
        }

        [TestCase("https://example.com/EARM.xlsx", "https://example.com")]
        [TestCase("http://ecss.nl/EARM.xlsx", "http://ecss.nl")]
        public void What_a_redirect_takes_from_another_site_is_refused(string origin, string named)
        {
            var elsewhere = new Uri(origin);
            this.fake.Redirect(EcssSite.Page, elsewhere).Redirect(FakeSite.AddressOf(Name), elsewhere);

            Assert.Multiple(() =>
            {
                Assert.That(() => this.Site().ReadLinksAsync(), Refused($"the site refers to {named}, which is not the website of ECSS"));
                Assert.That(() => this.Download(), Refused($"the site refers to {named}, which is not the website of ECSS"));
                Assert.That(File.Exists(this.target.FullName), Is.False);
            });
        }

        [Test]
        public async Task A_redirect_within_the_site_is_followed()
        {
            this.fake.Redirect(FakeSite.AddressOf(Name), new Uri("https://ecss.nl/elsewhere/EARM.xlsx"));

            await this.Download();

            Assert.That(File.Exists(this.target.FullName), Is.True);
        }

        [Test]
        public void A_user_who_cancels_is_not_told_that_the_site_failed()
        {
            using var cancellation = new CancellationTokenSource();
            this.fake.Publish(FakeSite.AddressOf(Name), () => new StreamContent(new Slow(TimeSpan.FromSeconds(10), 1, cancellation.Cancel)));

            Assert.That(() => this.Download(cancellationToken: cancellation.Token), Throws.InstanceOf<OperationCanceledException>());
        }

        [Test]
        public void The_client_says_who_asks_and_nothing_about_the_user()
        {
            using var provider = new ServiceCollection().AddSageKnowledge().BuildServiceProvider();
            using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(EcssSite.ClientName);

            Assert.That(client.DefaultRequestHeaders.Select(header => (header.Key, header.Value.Single())), Is.EqualTo(new[] { ("User-Agent", "standards-sage") }));
        }

        private static NUnit.Framework.Constraints.IResolveConstraint Refused(string message) =>
            Throws.InstanceOf<SourceRefusedException>().With.Message.Contains(message);

        private EcssSite Site(TimeSpan? stall = null) => new(this.fake, new SageKnowledgeOptions { DownloadStall = stall ?? TimeSpan.FromMinutes(1) });

        private Task<string> Download(TimeSpan? stall = null, CancellationToken cancellationToken = default)
        {
            var progress = new Mock<IProgress<KnowledgeProgress>>();
            progress.Setup(each => each.Report(It.IsAny<KnowledgeProgress>())).Callback<KnowledgeProgress>(this.reports.Add);

            return this.Site(stall).DownloadAsync(FakeSite.AddressOf(Name), this.target, "ecss-2031-01-02", progress.Object, cancellationToken);
        }

        /// <summary>A file whose size the site does not say.</summary>
        private sealed class Unsized(byte[] content) : MemoryStream(content)
        {
            public override bool CanSeek => false;
        }

        /// <summary>A file of some size, with a pause before each piece. It has an end, so that a fault cannot fill the disk.</summary>
        private sealed class Slow(TimeSpan pause, long size, Action? started = null) : MemoryStream
        {
            private long left = size;

            public override bool CanSeek => false;

            public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            {
                started?.Invoke();
                await Task.Delay(pause, cancellationToken);

                var count = (int)Math.Min(buffer.Length, this.left);
                this.left -= count;

                return count;
            }
        }
    }
}
