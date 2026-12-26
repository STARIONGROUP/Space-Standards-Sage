// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Mcp.Tools
{
    using StandardsSage.Knowledge.Editions;

    /// <summary>What was installed.</summary>
    /// <param name="Edition">The edition, its file, and the date the licence was accepted.</param>
    /// <param name="IsDefault">Whether it answers now when no edition is named.</param>
    internal sealed record InstallAnswer(InstalledEdition Edition, bool IsDefault);
}
