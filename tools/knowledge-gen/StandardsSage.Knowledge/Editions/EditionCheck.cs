// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using StandardsSage.Knowledge.Sources;

    /// <summary>
    /// Compares the installed editions with those the bodies offer.
    /// </summary>
    public sealed class EditionCheck : IEditionCheck
    {
        /// <summary>Say what is offered, one for each body.</summary>
        private readonly IReadOnlyList<IStandardsSource> sources;

        /// <summary>Says what is installed.</summary>
        private readonly IEditionManifestStore manifests;

        /// <summary>Initializes a new instance of the <see cref="EditionCheck"/> class.</summary>
        /// <param name="sources">Say what is offered, one for each body.</param>
        /// <param name="manifests">Says what is installed.</param>
        public EditionCheck(IEnumerable<IStandardsSource> sources, IEditionManifestStore manifests)
        {
            ArgumentNullException.ThrowIfNull(sources);
            ArgumentNullException.ThrowIfNull(manifests);

            this.sources = [.. sources];
            this.manifests = manifests;
        }

        /// <summary>Asks every body what it offers. This uses the network, and changes nothing.</summary>
        /// <param name="cancellationToken">Cancels the requests.</param>
        /// <returns>What each body offers, and what is installed of it.</returns>
        public async Task<EditionsAnswer> RunAsync(CancellationToken cancellationToken = default)
        {
            var manifest = this.manifests.Read();
            var bodies = new List<BodyEditions>();

            foreach (var source in this.sources)
            {
                var (offers, warnings) = await source.DiscoverAsync(cancellationToken);
                var installed = manifest.GetIds().Where(id => id.Body == source.Body).OrderByDescending(id => id.Date).ToList();
                var newest = offers.Select(offer => offer.Edition).MaxBy(edition => edition.Date);

                bodies.Add(new BodyEditions
                {
                    Body = source.Body,
                    Default = manifest.DefaultOf(source.Body)?.ToString(),
                    Installed = [.. installed.Select(id => id.ToString())],
                    Newer = installed.TrueForAll(id => id.Date < newest?.Date) ? newest?.ToString() : null,
                    Offered =
                    [
                        .. offers.Select(offer => new OfferedEdition(
                            offer.Edition.ToString(), offer.FileName, offer.Address.AbsoluteUri, offer.Verified, installed.Contains(offer.Edition))),
                    ],
                    Warnings = warnings,
                });
            }

            return new EditionsAnswer(bodies);
        }
    }
}
