// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources
{
    using System.Collections.Generic;

    /// <summary>
    /// What a body offers.
    /// </summary>
    /// <param name="Offers">The editions, newest first.</param>
    /// <param name="Warnings">Why there can be newer ones than these, for the user; empty when the body was asked and understood.</param>
    public sealed record EditionOffers(IReadOnlyList<EditionOffer> Offers, IReadOnlyList<string> Warnings);
}
