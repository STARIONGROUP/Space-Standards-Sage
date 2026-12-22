// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools
{
    using System.CommandLine;
    using System.Threading.Tasks;

    /// <summary>
    /// The entry point of the <c>standards-sage</c> command.
    /// </summary>
    public static class Program
    {
        /// <summary>Runs the command line application.</summary>
        /// <param name="args">The command line, without the program name.</param>
        /// <returns>The exit code of the command that ran.</returns>
        public static Task<int> Main(string[] args)
        {
            return BuildRootCommand().Parse(args).InvokeAsync();
        }

        /// <summary>
        /// Assembles the commands.
        /// </summary>
        /// <remarks>
        /// Internal so the tests can parse against exactly the command line the tool exposes.
        /// </remarks>
        /// <returns>The root command.</returns>
        internal static RootCommand BuildRootCommand()
        {
            return new RootCommand("Builds a local knowledge base on engineering standards and serves it to AI clients.");
        }
    }
}
