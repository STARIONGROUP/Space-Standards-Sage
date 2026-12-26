// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using System;
    using System.IO;
    using System.Text.Json.Serialization;

    /// <summary>
    /// A document of a standard that was imported beside the source of an edition: for ECSS, a Word file.
    /// </summary>
    public sealed record EditionDocument
    {
        /// <summary>Gets the standard, with its issue and revision, such as <c>ECSS-E-ST-10-02C-Rev.1</c>.</summary>
        [JsonPropertyName("standard")]
        public required string Standard { get; init; }

        /// <summary>Gets the name the file had when it was imported, without its folder.</summary>
        [JsonPropertyName("fileName")]
        public required string FileName { get; init; }

        /// <summary>Gets the SHA-256 of the file as it was imported, in lower-case hexadecimal.</summary>
        [JsonPropertyName("sha256")]
        public required string Sha256 { get; init; }

        /// <summary>Gets a value indicating whether it holds only an annex, and the standard is in another file.</summary>
        [JsonPropertyName("isAnnex")]
        public required bool IsAnnex { get; init; }

        /// <summary>
        /// Whether two documents are the same part of a standard, so that there can only be one of them: both the standard
        /// itself, or both the same annex, whatever the format of the file.
        /// </summary>
        /// <param name="other">The other.</param>
        /// <returns><c>true</c> when they are.</returns>
        public bool IsSamePart(EditionDocument other)
        {
            ArgumentNullException.ThrowIfNull(other);

            return this.Standard == other.Standard && this.IsAnnex == other.IsAnnex
                && (!this.IsAnnex || string.Equals(
                    Path.GetFileNameWithoutExtension(this.FileName),
                    Path.GetFileNameWithoutExtension(other.FileName),
                    StringComparison.OrdinalIgnoreCase));
        }
    }
}
