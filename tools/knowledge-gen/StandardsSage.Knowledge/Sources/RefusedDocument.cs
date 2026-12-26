// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources
{
    /// <summary>
    /// A document that is not imported.
    /// </summary>
    /// <param name="FileName">The name of the file.</param>
    /// <param name="Reason">Why not, in a sentence without its full stop.</param>
    public sealed record RefusedDocument(string FileName, string Reason);
}
