// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Serialization;

    /// <summary>
    /// The record of which editions are installed and which one answers for each body by default. Written
    /// to <c>knowledge/editions.json</c>.
    /// </summary>
    /// <remarks>
    /// Made and changed through <see cref="Build"/> and the <c>With</c> methods, which keep it
    /// consistent: every body with an installed edition has exactly one default, and that is installed.
    /// </remarks>
    public sealed record EditionManifest
    {
        /// <summary>The version of the manifest's own shape.</summary>
        public const string CurrentSchemaVersion = "1.0.0";

        /// <summary>The file name, in the knowledge folder.</summary>
        public const string FileName = "editions.json";

        /// <summary>Gets the manifest of a home folder where nothing is installed.</summary>
        public static EditionManifest Empty { get; } = Build([], new Dictionary<string, string>());

        /// <summary>Gets the version of the manifest's shape.</summary>
        [JsonPropertyName("schemaVersion")]
        public required string SchemaVersion { get; init; }

        /// <summary>Gets the edition that answers by default, per body.</summary>
        [JsonPropertyName("defaults")]
        public required IReadOnlyDictionary<string, string> Defaults { get; init; }

        /// <summary>Gets the installed editions, by body and then newest first.</summary>
        [JsonPropertyName("editions")]
        public required IReadOnlyList<InstalledEdition> Editions { get; init; }

        /// <summary>
        /// Assembles a manifest, in a fixed order whatever the order of the input.
        /// </summary>
        /// <param name="editions">The installed editions.</param>
        /// <param name="defaults">The default edition per body.</param>
        /// <returns>The manifest.</returns>
        /// <exception cref="ArgumentException">
        /// An identifier is malformed or listed twice, a default is not installed or belongs to
        /// another body, or a body with an installed edition has no default.
        /// </exception>
        public static EditionManifest Build(
            IEnumerable<InstalledEdition> editions,
            IReadOnlyDictionary<string, string> defaults)
        {
            ArgumentNullException.ThrowIfNull(editions);
            ArgumentNullException.ThrowIfNull(defaults);

            var installed = new Dictionary<EditionId, InstalledEdition>();

            foreach (var edition in editions)
            {
                if (!installed.TryAdd(Id(edition.Edition, nameof(editions)), edition))
                {
                    throw new ArgumentException($"edition '{edition.Edition}' is listed twice", nameof(editions));
                }
            }

            foreach (var (body, text) in defaults)
            {
                var id = Id(text, nameof(defaults));

                if (!string.Equals(id.Body, body, StringComparison.Ordinal) || !installed.ContainsKey(id))
                {
                    throw new ArgumentException($"default '{text}' is not an installed edition of '{body}'", nameof(defaults));
                }
            }

            if (installed.Keys.FirstOrDefault(id => !defaults.ContainsKey(id.Body)) is { } orphan)
            {
                throw new ArgumentException($"'{orphan.Body}' has installed editions but no default", nameof(defaults));
            }

            return new EditionManifest
            {
                SchemaVersion = CurrentSchemaVersion,
                Defaults = new SortedDictionary<string, string>(
                    defaults.ToDictionary(entry => entry.Key, entry => entry.Value), StringComparer.Ordinal),
                Editions = installed
                    .OrderBy(entry => entry.Key.Body, StringComparer.Ordinal)
                    .ThenByDescending(entry => entry.Key.Date)
                    .Select(entry => entry.Value)
                    .ToList(),
            };
        }

        /// <summary>The installed editions' identifiers, by body and then newest first.</summary>
        /// <returns>The identifiers.</returns>
        public IReadOnlyList<EditionId> GetIds() =>
            this.Editions.Select(edition => EditionId.Parse(edition.Edition)).ToList();

        /// <summary>The edition that answers for a body when none is named.</summary>
        /// <param name="body">The body, such as <c>ecss</c>.</param>
        /// <returns>The edition, or <c>null</c> when none of that body is installed.</returns>
        public EditionId? DefaultOf(string body) =>
            this.Defaults.TryGetValue(body, out var edition) ? EditionId.Parse(edition) : null;

        /// <summary>
        /// Adds an installed edition, or replaces the entry of the same edition. The first edition of a
        /// body becomes its default; a later one does not.
        /// </summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The changed manifest.</returns>
        /// <exception cref="ArgumentException">The identifier is malformed.</exception>
        public EditionManifest WithEdition(InstalledEdition edition)
        {
            ArgumentNullException.ThrowIfNull(edition);

            var defaults = new Dictionary<string, string>(this.Defaults, StringComparer.Ordinal);
            defaults.TryAdd(Id(edition.Edition, nameof(edition)).Body, edition.Edition);

            return Build(
                this.Editions
                    .Where(other => !string.Equals(other.Edition, edition.Edition, StringComparison.Ordinal))
                    .Append(edition),
                defaults);
        }

        /// <summary>Makes an installed edition the default of its body.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The changed manifest.</returns>
        /// <exception cref="ArgumentException">The edition is not installed.</exception>
        public EditionManifest WithDefault(EditionId edition)
        {
            ArgumentNullException.ThrowIfNull(edition);

            var defaults = new Dictionary<string, string>(this.Defaults, StringComparer.Ordinal)
            {
                [edition.Body] = edition.ToString(),
            };

            return Build(this.Editions, defaults);
        }

        /// <summary>Takes out an edition, and the default of its body when it was the last one.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The changed manifest.</returns>
        /// <exception cref="ArgumentException">It is the default while other editions of its body are installed.</exception>
        public EditionManifest Without(EditionId edition)
        {
            ArgumentNullException.ThrowIfNull(edition);

            var name = edition.ToString();

            return Build(
                this.Editions.Where(other => other.Edition != name),
                this.Defaults.Where(entry => entry.Value != name).ToDictionary());
        }

        /// <summary>Reads an identifier that came in as an argument.</summary>
        /// <param name="text">The identifier.</param>
        /// <param name="parameter">The argument it came in with.</param>
        /// <returns>The identifier.</returns>
        /// <exception cref="ArgumentException"><paramref name="text"/> is malformed.</exception>
        private static EditionId Id(string? text, string parameter) =>
            EditionId.TryParse(text, out var id)
                ? id
                : throw new ArgumentException($"'{text}' is not an edition, such as ecss-2026-02-03", parameter);
    }
}
