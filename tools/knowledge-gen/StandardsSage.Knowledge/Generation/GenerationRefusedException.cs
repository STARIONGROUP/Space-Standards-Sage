// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Generation
{
    using System;

    /// <summary>
    /// A generator has its inputs, but would give wrong or incomplete output from them. The message is
    /// written for the user.
    /// </summary>
    public sealed class GenerationRefusedException : Exception
    {
        /// <summary>Initializes a new instance of the <see cref="GenerationRefusedException"/> class.</summary>
        /// <param name="message">What is wrong, and where.</param>
        /// <param name="innerException">What caused it, if anything did.</param>
        public GenerationRefusedException(string message, Exception? innerException = null)
            : base(message, innerException)
        {
        }
    }
}
