// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// The file an edition is generated from, so it can be told later which one that was.
    /// </summary>
    public sealed record EditionFile
    {
        /// <summary>Gets the name the file had when it was imported, without its folder.</summary>
        [JsonPropertyName("fileName")]
        public required string FileName { get; init; }

        /// <summary>Gets the SHA-256 of the file, in lower-case hexadecimal.</summary>
        [JsonPropertyName("sha256")]
        public required string Sha256 { get; init; }

        /// <summary>Gets a value indicating whether the file is one Standards Sage knows as published by the body.</summary>
        [JsonPropertyName("verified")]
        public required bool Verified { get; init; }
    }
}
