// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Serialization;

    /// <summary>
    /// One installed edition, as the manifest records it.
    /// </summary>
    public sealed record InstalledEdition
    {
        /// <summary>Gets the edition's identifier, in the form <see cref="EditionId"/> reads.</summary>
        [JsonPropertyName("edition")]
        public required string Edition { get; init; }

        /// <summary>Gets the date the user accepted the body's licence for this edition.</summary>
        [JsonPropertyName("licenceAcceptedOn")]
        public required DateOnly LicenceAcceptedOn { get; init; }

        /// <summary>Gets the file the edition is generated from.</summary>
        [JsonPropertyName("source")]
        public required EditionFile Source { get; init; }

        /// <summary>Gets the documents that were imported beside it, by standard; <c>null</c> when there are none.</summary>
        [JsonPropertyName("documents")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<EditionDocument>? Documents { get; init; }

        /// <summary>
        /// Adds documents. A document takes the place of the one before it: of a standard there is one, and one of each
        /// of its annexes.
        /// </summary>
        /// <param name="documents">The documents.</param>
        /// <returns>The changed edition.</returns>
        public InstalledEdition WithDocuments(IReadOnlyList<EditionDocument> documents)
        {
            ArgumentNullException.ThrowIfNull(documents);

            var kept = (this.Documents ?? []).Where(earlier => !documents.Any(earlier.IsSamePart));

            return this with
            {
                Documents =
                [
                    .. kept.Concat(documents)
                        .OrderBy(document => document.Standard, StringComparer.Ordinal)
                        .ThenBy(document => document.IsAnnex)
                        .ThenBy(document => document.FileName, StringComparer.Ordinal),
                ],
            };
        }
    }
}
