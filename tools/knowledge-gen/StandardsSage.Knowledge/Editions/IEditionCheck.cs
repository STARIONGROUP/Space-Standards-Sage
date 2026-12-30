// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Compares the installed editions with those the bodies offer.
    /// </summary>
    public interface IEditionCheck
    {
        /// <summary>Asks every body what it offers. This uses the network, and changes nothing.</summary>
        /// <param name="cancellationToken">Cancels the requests.</param>
        /// <returns>What each body offers, and what is installed of it.</returns>
        Task<EditionsAnswer> RunAsync(CancellationToken cancellationToken = default);
    }
}
