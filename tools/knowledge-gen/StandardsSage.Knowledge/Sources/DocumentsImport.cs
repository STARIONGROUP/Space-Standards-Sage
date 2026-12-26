// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources
{
    using System.Collections.Generic;

    using StandardsSage.Knowledge.Editions;

    /// <summary>
    /// What an import of documents did.
    /// </summary>
    /// <param name="Imported">The documents that are imported.</param>
    /// <param name="Refused">The documents that are not.</param>
    public sealed record DocumentsImport(IReadOnlyList<EditionDocument> Imported, IReadOnlyList<RefusedDocument> Refused);
}
