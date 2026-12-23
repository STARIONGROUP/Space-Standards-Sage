// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using System;
    using System.IO;
    using System.Text.Json;

    using StandardsSage.Knowledge.Layout;

    /// <summary>
    /// Keeps the edition manifest in <c>knowledge/editions.json</c>.
    /// </summary>
    public sealed class EditionManifestStore : IEditionManifestStore
    {
        /// <summary>Where the manifest is.</summary>
        private readonly ISageLayout layout;

        /// <summary>Initializes a new instance of the <see cref="EditionManifestStore"/> class.</summary>
        /// <param name="layout">Says where the manifest is.</param>
        public EditionManifestStore(ISageLayout layout)
        {
            ArgumentNullException.ThrowIfNull(layout);

            this.layout = layout;
        }

        /// <inheritdoc/>
        public EditionManifest Read()
        {
            var path = this.layout.EditionManifest.FullName;

            if (!File.Exists(path))
            {
                return EditionManifest.Empty;
            }

            try
            {
                var manifest = JsonSerializer.Deserialize(
                    ReaderSafeFile.ReadAllText(path), EditionManifestJsonContext.Default.EditionManifest)
                    ?? throw new InvalidDataException($"not a valid edition manifest: {path}");

                // Built again, so a file that was edited by hand is held to the same rules.
                return EditionManifest.Build(manifest.Editions, manifest.Defaults, manifest.Licences);
            }
            catch (Exception exception) when (exception is JsonException or ArgumentException)
            {
                throw new InvalidDataException($"not a valid edition manifest: {path}: {exception.Message}", exception);
            }
        }

        /// <inheritdoc/>
        public void Write(EditionManifest manifest)
        {
            ArgumentNullException.ThrowIfNull(manifest);

            ReaderSafeFile.WriteAllText(
                this.layout.EditionManifest.FullName,
                JsonSerializer.Serialize(manifest, EditionManifestJsonContext.Default.EditionManifest) + "\n");
        }
    }
}
