// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources
{
    using System;

    /// <summary>
    /// A source refused what it was asked, for a reason the user can act on. The message is written for
    /// the user.
    /// </summary>
    public sealed class SourceRefusedException : Exception
    {
        /// <summary>Initializes a new instance of the <see cref="SourceRefusedException"/> class.</summary>
        /// <param name="message">Why, and what the user can do.</param>
        /// <param name="innerException">What caused it, if anything did.</param>
        public SourceRefusedException(string message, Exception? innerException = null)
            : base(message, innerException)
        {
        }
    }
}
