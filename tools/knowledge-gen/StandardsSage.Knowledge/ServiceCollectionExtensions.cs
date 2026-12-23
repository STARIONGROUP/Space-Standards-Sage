// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge
{
    using System;

    using Microsoft.Extensions.DependencyInjection;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;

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

            return services;
        }
    }
}
