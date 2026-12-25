// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System;

    /// <summary>
    /// The knowledge of an installed edition cannot be read: a file is missing, damaged or of another
    /// version. A question without an answer is not an error; that is a <see cref="Miss"/>. The message is
    /// written for the user.
    /// </summary>
    public sealed class KnowledgeUnreadableException : Exception
    {
        /// <summary>Initializes a new instance of the <see cref="KnowledgeUnreadableException"/> class.</summary>
        /// <param name="message">What is wrong, and what the user can do.</param>
        /// <param name="innerException">What caused it, if anything did.</param>
        public KnowledgeUnreadableException(string message, Exception? innerException = null)
            : base(message, innerException)
        {
        }
    }
}
