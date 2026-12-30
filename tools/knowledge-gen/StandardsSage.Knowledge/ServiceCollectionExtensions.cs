// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge
{
    using System;

    using Microsoft.Extensions.DependencyInjection;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Sources;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Registers the knowledge services, so every host composes them in one place.
    /// </summary>
    public static class ServiceCollectionExtensions
    {
        /// <summary>Adds the knowledge services.</summary>
        /// <param name="services">The collection to add to.</param>
        /// <param name="configure">Adjusts the options; every setting has a working default.</param>
        /// <returns><paramref name="services"/>, so calls can be chained.</returns>
        public static IServiceCollection AddSageKnowledge(
            this IServiceCollection services, Action<SageKnowledgeOptions>? configure = null)
        {
            ArgumentNullException.ThrowIfNull(services);

            var options = new SageKnowledgeOptions();
            configure?.Invoke(options);

            services.AddSingleton(options);

            // No providers, so nothing is written unless the host adds one; it keeps ILogger<T>
            // resolvable everywhere.
            services.AddLogging();

            services.AddSingleton<ISageLayout>(_ => new SageLayout(
                SageHome.ResolveRoot(options.RepositoryRoot, () => SageLayout.FindCheckout())));
            services.AddSingleton<IEditionManifestStore, EditionManifestStore>();

            services.AddSingleton(TimeProvider.System);
            services.AddSingleton(EcssCatalog.Known);
            services
                .AddHttpClient(EcssSite.ClientName, client =>
                {
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("standards-sage");

                    // Only the page is read into memory, and it is about 60 KB.
                    client.MaxResponseContentBufferSize = 10 * 1024 * 1024;
                })
                .AddStandardResilienceHandler();
            services.AddSingleton<EcssSite>();
            services.AddSingleton<IEarmReader, EarmReader>();
            services.AddSingleton<IWordReader, WordReader>();
            services.AddSingleton<ILegacyWordConverter, LegacyWordConverter>();
            services.AddSingleton<WordImporter>();
            services.AddSingleton<WordFolderReader>();
            services.AddSingleton<WordEnrichment>();

            // Registered as a collection: one source per body.
            services.AddSingleton<IStandardsSource, EcssSource>();

            // Registered as a collection: one generator per artifact.
            services.AddSingleton<ISageGenerator, RequirementsGenerator>();
            services.AddSingleton<ISageGenerator, TablesGenerator>();
            services.AddSingleton<ISageGenerator, DefinitionsGenerator>();
            services.AddSingleton<ISageGenerator, SearchIndexGenerator>();
            services.AddSingleton<ISageBuilder, SageBuilder>();

            services.AddSingleton<IEditionOperationLock, EditionOperationLock>();
            services.AddSingleton<IEditionOperations, EditionOperations>();
            services.AddSingleton<IEditionCheck, EditionCheck>();

            services.AddSingleton<IDocumentCache, DocumentCache>();
            services.AddSingleton<ISageQuery, SageQuery>();

            return services;
        }
    }
}
