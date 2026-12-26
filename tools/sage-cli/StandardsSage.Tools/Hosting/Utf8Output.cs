// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Hosting
{
    using System;
    using System.IO;
    using System.Security;
    using System.Text;

    /// <summary>
    /// Writes to the console as UTF-8 until it is disposed. In the older encodings of Windows the text of a
    /// requirement loses its quotation marks and symbols, and a quotation has to be exact.
    /// </summary>
    internal sealed class Utf8Output : IDisposable
    {
        /// <summary>The encoding to put back, since the terminal keeps the last one; <c>null</c> when it did not change.</summary>
        private readonly Encoding? previous;

        /// <summary>Initializes a new instance of the <see cref="Utf8Output"/> class.</summary>
        public Utf8Output()
        {
            var current = Console.OutputEncoding;

            if (current.CodePage != Encoding.UTF8.CodePage && TrySet(new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
            {
                this.previous = current;
            }
        }

        /// <summary>Puts the encoding back that the console had before.</summary>
        public void Dispose()
        {
            if (this.previous is not null)
            {
                TrySet(this.previous);
            }
        }

        /// <summary>Changes the encoding.</summary>
        /// <param name="encoding">The encoding.</param>
        /// <returns><c>false</c> when this console does not allow it, which is no reason to stop.</returns>
        private static bool TrySet(Encoding encoding)
        {
            try
            {
                Console.OutputEncoding = encoding;

                return true;
            }
            catch (Exception exception) when (exception is IOException or SecurityException)
            {
                return false;
            }
        }
    }
}
