// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Lets one operation at a time change the installed editions of a home folder, also when several
    /// processes share that folder.
    /// </summary>
    public interface IEditionOperationLock
    {
        /// <summary>
        /// Takes the lock, waiting for it while <see cref="SageKnowledgeOptions.OperationWait"/> lasts.
        /// </summary>
        /// <param name="cancellationToken">Cancels the wait.</param>
        /// <returns>The held lock; disposing it releases the lock. It is not re-entrant.</returns>
        /// <exception cref="EditionOperationException">Another operation still holds it once the wait is over.</exception>
        Task<IDisposable> AcquireAsync(CancellationToken cancellationToken = default);
    }
}
