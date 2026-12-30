// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources
{
    using StandardsSage.Knowledge.Editions;

    /// <summary>
    /// The download of an edition that a body offers.
    /// </summary>
    public sealed record FetchRequest
    {
        /// <summary>
        /// Gets the edition, or <c>null</c> for the newest one whose content can be verified.
        /// </summary>
        public EditionId? Edition { get; init; }

        /// <summary>
        /// Gets a value indicating whether the user accepted the body's licence for this download. It is asked at every download.
        /// </summary>
        public required bool LicenceAccepted { get; init; }
    }
}
