// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// One installed edition, as the manifest records it.
    /// </summary>
    public sealed record InstalledEdition
    {
        /// <summary>Gets the edition's identifier, in the form <see cref="EditionId"/> reads.</summary>
        [JsonPropertyName("edition")]
        public required string Edition { get; init; }
    }
}
