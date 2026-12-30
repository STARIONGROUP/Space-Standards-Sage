// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources
{
    using System;

    using StandardsSage.Knowledge.Editions;

    /// <summary>
    /// An edition that a body offers for download.
    /// </summary>
    /// <param name="Edition">The edition.</param>
    /// <param name="FileName">The name of the file it is published as.</param>
    /// <param name="Address">Where the file is.</param>
    /// <param name="Verified">Whether its content can be checked against a known hash.</param>
    public sealed record EditionOffer(EditionId Edition, string FileName, Uri Address, bool Verified);
}
