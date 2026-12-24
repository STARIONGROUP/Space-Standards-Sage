// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using System;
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
    }
}
