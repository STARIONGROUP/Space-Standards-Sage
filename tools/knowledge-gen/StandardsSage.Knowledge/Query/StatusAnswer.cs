// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>What is installed.</summary>
    /// <param name="Editions">The editions, by body and then newest first; empty when there are none.</param>
    public sealed record StatusAnswer(IReadOnlyList<EditionStatus> Editions);
}
