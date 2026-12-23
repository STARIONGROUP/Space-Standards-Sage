// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using StandardsSage.Knowledge.Editions;

    /// <summary>
    /// The EARM exports Standards Sage knows. ECSS publishes no hashes, so each entry was read from the
    /// file downloaded from ecss.nl.
    /// </summary>
    public sealed class EcssCatalog
    {
        /// <summary>Initializes a new instance of the <see cref="EcssCatalog"/> class.</summary>
        /// <param name="entries">The known exports.</param>
        public EcssCatalog(IReadOnlyList<CatalogEntry> entries)
        {
            ArgumentNullException.ThrowIfNull(entries);

            this.Entries = entries;
        }

        /// <summary>Gets the exports known when this version was released.</summary>
        public static EcssCatalog Known { get; } = new(
        [
            new CatalogEntry(
                EditionId.Parse("ecss-2026-02-03"),
                "EARM_ECSS_export(DOORS-v1.0_3Feb2026).xlsx",
                "6bb28912ac028df00bfcf672b597ec33cc57b83284ac3307e1ab7a78d098b157"),
        ]);

        /// <summary>Gets the known exports.</summary>
        public IReadOnlyList<CatalogEntry> Entries { get; }

        /// <summary>Finds the export with a given content.</summary>
        /// <param name="sha256">The SHA-256 of the file, in lower-case hexadecimal.</param>
        /// <returns>The export, or <c>null</c> when it is not a known one.</returns>
        public CatalogEntry? FindByHash(string sha256) =>
            this.Entries.FirstOrDefault(entry => string.Equals(entry.Sha256, sha256, StringComparison.Ordinal));

        /// <summary>Finds the export of a given edition.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The export, or <c>null</c> when it is not a known one.</returns>
        public CatalogEntry? FindByEdition(EditionId edition) =>
            this.Entries.FirstOrDefault(entry => entry.Edition == edition);
    }
}
