// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Mcp.Tools
{
    /// <summary>Which edition answers now when none is named.</summary>
    /// <param name="Default">That edition.</param>
    /// <param name="Previous">The one before; the same one when nothing changed.</param>
    internal sealed record UseAnswer(string Default, string Previous);
}
