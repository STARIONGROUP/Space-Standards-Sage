// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using StandardsSage.Knowledge.Editions;

    /// <summary>
    /// One EARM export that ECSS published.
    /// </summary>
    /// <param name="Edition">The edition, dated by the export.</param>
    /// <param name="FileName">The name it is published under.</param>
    /// <param name="Sha256">The SHA-256 of the file, in lower-case hexadecimal.</param>
    public sealed record CatalogEntry(EditionId Edition, string FileName, string Sha256);
}
