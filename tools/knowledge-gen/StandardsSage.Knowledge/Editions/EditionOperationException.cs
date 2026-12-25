// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using System;

    /// <summary>
    /// The installed editions could not be changed as asked, for a reason the user can act on. The message is
    /// written for the user.
    /// </summary>
    public sealed class EditionOperationException : Exception
    {
        /// <summary>Initializes a new instance of the <see cref="EditionOperationException"/> class.</summary>
        /// <param name="message">Why, and what the user can do.</param>
        /// <param name="innerException">What caused it, if anything did.</param>
        public EditionOperationException(string message, Exception? innerException = null)
            : base(message, innerException)
        {
        }
    }
}
