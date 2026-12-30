// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;

    using StandardsSage.Knowledge.Editions;

    /// <summary>
    /// A link to an EARM export.
    /// </summary>
    /// <param name="Address">Where the file is.</param>
    /// <param name="FileName">The name of the file.</param>
    /// <param name="Edition">The edition its name says it is, or <c>null</c> when there is no date in it.</param>
    /// <param name="IsExpected">
    /// Whether its address and name are as ECSS writes them. A link for which they are not is never followed, only told of.
    /// </param>
    public sealed record EarmLink(Uri Address, string FileName, EditionId? Edition, bool IsExpected);
}
