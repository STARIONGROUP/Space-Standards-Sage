// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using StandardsSage.Knowledge.Generation;

    /// <summary>What an install did.</summary>
    /// <param name="Edition">The edition, as it was imported.</param>
    /// <param name="Build">What was generated, or why that was refused.</param>
    /// <param name="IsInstalled">Whether the edition is installed now.</param>
    /// <param name="IsDefault">Whether it answers by default now.</param>
    public sealed record EditionSetup(InstalledEdition Edition, SageBuild Build, bool IsInstalled, bool IsDefault);
}
