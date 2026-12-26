// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Mcp.Tools
{
    /// <summary>
    /// The descriptions of the arguments that several tools have.
    /// </summary>
    internal static class Describe
    {
        /// <summary>The standard.</summary>
        public const string Standard =
            "The standard, such as ECSS-E-ST-10-02 for the revision in force, or \"ECSS-E-ST-10-02C Rev.1\" for that one.";

        /// <summary>The issue.</summary>
        public const string Issue = "The issue, such as C, when it is not in 'standard'.";

        /// <summary>The revision.</summary>
        public const string Revision = "The revision, such as 1, or 0 for none, when it is not in 'standard'.";

        /// <summary>The edition.</summary>
        public const string Edition = "The installed edition to answer from, such as ecss-2026-02-03. The default one when left out.";
    }
}
