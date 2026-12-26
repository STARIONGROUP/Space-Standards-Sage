// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using System;
    using System.Diagnostics;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;

    using StandardsSage.Knowledge.Layout;

    /// <summary>
    /// The lock, as a file in the home folder that is held open without sharing it.
    /// </summary>
    /// <remarks>
    /// The operating system releases it when the process ends, however it ends, so a lock is never left behind.
    /// The empty file stays: deleting it would let two processes each hold another file of the same name.
    /// </remarks>
    public sealed class EditionOperationLock : IEditionOperationLock
    {
        /// <summary>The name of the file, in the home folder.</summary>
        public const string FileName = ".edition-operation.lock";

        /// <summary>How long to pause between two tries.</summary>
        private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(50);

        /// <summary>Says where the home folder is.</summary>
        private readonly ISageLayout layout;

        /// <summary>How long to keep trying.</summary>
        private readonly TimeSpan wait;

        /// <summary>Initializes a new instance of the <see cref="EditionOperationLock"/> class.</summary>
        /// <param name="layout">Says where the home folder is.</param>
        /// <param name="options">Says how long to wait for another operation.</param>
        public EditionOperationLock(ISageLayout layout, SageKnowledgeOptions options)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(options);

            this.layout = layout;
            this.wait = options.OperationWait;
        }

        /// <summary>
        /// Takes the lock, waiting for it while <see cref="SageKnowledgeOptions.OperationWait"/> lasts.
        /// </summary>
        /// <param name="cancellationToken">Cancels the wait.</param>
        /// <returns>The held lock; disposing it releases the lock. It is not re-entrant.</returns>
        /// <exception cref="EditionOperationException">Another operation still holds it once the wait is over.</exception>
        public async Task<IDisposable> AcquireAsync(CancellationToken cancellationToken = default)
        {
            var path = Path.Combine(Directory.CreateDirectory(this.layout.Root.FullName).FullName, FileName);
            var started = Stopwatch.GetTimestamp();

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                }
                catch (IOException exception) when (IsHeld(exception))
                {
                    if (Stopwatch.GetElapsedTime(started) >= this.wait)
                    {
                        throw new EditionOperationException(
                            "another Standards Sage is changing the installed editions; try again when it is done", exception);
                    }
                }

                await Task.Delay(Pause, cancellationToken);
            }
        }

        /// <summary>Whether opening the file failed because it is open already.</summary>
        /// <param name="exception">The failure.</param>
        /// <returns><c>false</c> for any other failure, such as a full disk.</returns>
        private static bool IsHeld(IOException exception)
        {
            // ERROR_SHARING_VIOLATION and ERROR_LOCK_VIOLATION; EWOULDBLOCK of Linux and of macOS.
            return OperatingSystem.IsWindows()
                ? (exception.HResult & 0xFFFF) is 32 or 33
                : exception.HResult is 11 or 35;
        }
    }
}
