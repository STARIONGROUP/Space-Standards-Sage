// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    /// <summary>
    /// Where a part of a text stands on its line.
    /// </summary>
    internal enum WordHeight
    {
        /// <summary>On the line.</summary>
        Normal,

        /// <summary>Raised, such as an exponent.</summary>
        Raised,

        /// <summary>Lowered, such as an index.</summary>
        Lowered,

        /// <summary>No text, but a mark for something else.</summary>
        Mark,
    }
}
