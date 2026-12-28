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
    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Installs a made-up workbook as an edition, without the checks of an import.
    /// </summary>
    internal static class SyntheticEdition
    {
        /// <summary>Installs, or replaces, an edition. The first one is the default.</summary>
        /// <param name="services">The services of the home folder.</param>
        /// <param name="edition">The edition.</param>
        /// <param name="workbook">What it holds.</param>
        /// <returns>A task that ends when its knowledge is generated.</returns>
        public static async Task InstallAsync(IServiceProvider services, EditionId edition, SyntheticEarm workbook)
        {
            var sources = services.GetRequiredService<ISageLayout>().Sources(edition);
            sources.Create();
            workbook.Save(Path.Combine(sources.FullName, EcssSource.WorkbookFileName));

            Assert.That((await services.GetRequiredService<ISageBuilder>().BuildAsync(edition)).Refusal, Is.Null);

            var manifests = services.GetRequiredService<IEditionManifestStore>();
            manifests.Write(manifests.Read().WithEdition(new InstalledEdition
            {
                Edition = edition.ToString(),
                LicenceAcceptedOn = new DateOnly(2026, 12, 1),
                Source = new EditionFile { FileName = "earm.xlsx", Sha256 = new string('0', 64), Verified = false },
            }));
        }
    }
}
