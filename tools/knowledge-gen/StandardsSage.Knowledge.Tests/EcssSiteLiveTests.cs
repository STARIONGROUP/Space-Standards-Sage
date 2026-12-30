// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System.Linq;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;

    using NUnit.Framework;

    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Asks the real website of ECSS whether its page is still as Standards Sage reads it. It downloads no standards, and runs
    /// only when somebody asks for it: <c>dotnet test --filter "TestCategory=Live"</c>.
    /// </summary>
    [TestFixture]
    [Explicit("It asks ecss.nl.")]
    [Category("Live")]
    public class EcssSiteLiveTests
    {
        [Test]
        public async Task The_page_lists_every_known_export_and_says_the_date_of_each()
        {
            await using var provider = new ServiceCollection().AddSageKnowledge().BuildServiceProvider();

            var links = await provider.GetRequiredService<EcssSite>().ReadLinksAsync();

            Assert.Multiple(() =>
            {
                Assert.That(links.Select(link => link.Edition), Has.None.Null);
                Assert.That(links.Select(link => link.IsExpected), Has.All.True);
                Assert.That(
                    links.Select(link => (link.Edition, link.Address)),
                    Is.SupersetOf(EcssCatalog.Known.Entries.Select(entry => ((StandardsSage.Knowledge.Editions.EditionId?)entry.Edition, entry.Address))));
            });
        }
    }
}
