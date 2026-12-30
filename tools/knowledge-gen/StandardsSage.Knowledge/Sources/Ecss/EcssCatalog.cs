// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using StandardsSage.Knowledge.Editions;

    /// <summary>
    /// The EARM exports Standards Sage knows and can read. ECSS publishes no hashes, so each entry was read from the
    /// file downloaded from ecss.nl. An export whose name has no day is of the first of the month.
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
                new Uri("https://ecss.nl/wp-content/uploads/2026/02/EARM_ECSS_export(DOORS-v1.0_3Feb2026).xlsx"),
                "6bb28912ac028df00bfcf672b597ec33cc57b83284ac3307e1ab7a78d098b157"),
            new CatalogEntry(
                EditionId.Parse("ecss-2025-11-01"),
                new Uri("https://ecss.nl/wp-content/uploads/2026/01/EARM_ECSS_export(DOORS-v1.0_November2025).xlsx"),
                "f15b7c856ec5fe89b7f8b287f33e9a871ad49a244a42073b2d848509e8aa5b31"),
            new CatalogEntry(
                EditionId.Parse("ecss-2024-12-01"),
                new Uri("https://ecss.nl/wp-content/uploads/2025/02/EARM_ECSS_export(DOORS-v1.0_Dec2024).xlsx"),
                "52533f2924bc7e709092a8657ae28a121fec2455868378ed24c8a2f4538a53b4"),
            new CatalogEntry(
                EditionId.Parse("ecss-2023-02-21"),
                new Uri("https://ecss.nl/wp-content/uploads/2023/02/EARM_ECSS_export(DOORS-v0.9_v2_21Feb2023).xlsx"),
                "88392c8000e18b2f0c2128dd29d41021060d6ecd2b03cdaf6b022cf36f835fa8"),
        ]);

        /// <summary>Gets the known exports.</summary>
        public IReadOnlyList<CatalogEntry> Entries { get; }

        /// <summary>Gets the newest known export; <c>null</c> when there is none.</summary>
        public CatalogEntry? Newest => this.Entries.MaxBy(entry => entry.Edition.Date);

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
