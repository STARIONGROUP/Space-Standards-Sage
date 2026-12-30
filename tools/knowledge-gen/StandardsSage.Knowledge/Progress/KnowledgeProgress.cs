// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Progress
{
    /// <summary>
    /// How far an operation has come: one unit of it finished. The command line shows it, and the MCP server
    /// sends it as a progress notification.
    /// </summary>
    /// <param name="Operation">The operation, such as <see cref="Generate"/>.</param>
    /// <param name="Step">What the units belong to: for a generation, the edition.</param>
    /// <param name="Done">How many units have finished, the skipped ones included.</param>
    /// <param name="Total">How many units there are; 0 when that is not known.</param>
    /// <param name="Message">What just finished, for a person.</param>
    public readonly record struct KnowledgeProgress(string Operation, string Step, int Done, int Total, string Message)
    {
        /// <summary>The <see cref="Operation"/> of downloading an edition. Its units are kilobytes.</summary>
        public const string Fetch = "fetch";

        /// <summary>The <see cref="Operation"/> of generating the knowledge of an edition.</summary>
        public const string Generate = "generate";

        /// <summary>The <see cref="Operation"/> of importing the documents of an edition.</summary>
        public const string Import = "import";
    }
}
