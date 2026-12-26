// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    /// <summary>
    /// What tells that a paragraph is a requirement of the EARM.
    /// </summary>
    public enum WordMatchKind
    {
        /// <summary>The identifier of ECSS, printed with it.</summary>
        Identifier,

        /// <summary>The same text, in the same order.</summary>
        Text,

        /// <summary>A text that is much the same, between the same two neighbours.</summary>
        SimilarText,
    }
}
