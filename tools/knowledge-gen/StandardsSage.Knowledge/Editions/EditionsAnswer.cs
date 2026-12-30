// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using System.Collections.Generic;

    /// <summary>
    /// The installed editions beside those that are offered.
    /// </summary>
    /// <param name="Bodies">Each body.</param>
    public sealed record EditionsAnswer(IReadOnlyList<BodyEditions> Bodies);
}
