// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    /// <summary>
    /// An edition that is offered for download.
    /// </summary>
    /// <param name="Edition">The edition.</param>
    /// <param name="FileName">The name of its file.</param>
    /// <param name="DownloadAddress">Where the file is.</param>
    /// <param name="Verified">
    /// Whether Standards Sage knows its content, and can tell that the file is the published one. It does not for an edition that
    /// came out later than this version of Standards Sage.
    /// </param>
    /// <param name="IsInstalled">Whether it is installed.</param>
    public sealed record OfferedEdition(string Edition, string FileName, string DownloadAddress, bool Verified, bool IsInstalled);
}
