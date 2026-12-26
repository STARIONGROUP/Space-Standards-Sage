// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Sources;

    /// <summary>
    /// What importing the documents of an edition did.
    /// </summary>
    /// <param name="Edition">The edition they are for.</param>
    /// <param name="Import">What was imported, and what was not.</param>
    /// <param name="Report">What was found in every document the edition has.</param>
    public sealed record DocumentsSetup(EditionId Edition, DocumentsImport Import, WordReport Report);
}
