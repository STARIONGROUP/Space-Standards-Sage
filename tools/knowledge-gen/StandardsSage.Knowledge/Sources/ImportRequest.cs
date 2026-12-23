// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources
{
    using System.IO;

    using StandardsSage.Knowledge.Editions;

    /// <summary>
    /// The import of a file the user already has.
    /// </summary>
    public sealed record ImportRequest
    {
        /// <summary>Gets the file.</summary>
        public required FileInfo File { get; init; }

        /// <summary>
        /// Gets the edition the file holds, or <c>null</c> when the file is a published one that the
        /// source recognises.
        /// </summary>
        public EditionId? Edition { get; init; }

        /// <summary>
        /// Gets a value indicating whether the user accepted the body's licence for this import. It is
        /// asked at every import.
        /// </summary>
        public required bool LicenceAccepted { get; init; }
    }
}
