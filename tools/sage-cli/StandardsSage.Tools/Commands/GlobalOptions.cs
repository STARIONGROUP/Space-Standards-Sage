// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Commands
{
    using System.CommandLine;
    using System.IO;

    using Serilog.Events;

    /// <summary>
    /// The options every command has.
    /// </summary>
    public static class GlobalOptions
    {
        /// <summary>The home folder.</summary>
        public static readonly Option<DirectoryInfo?> RepositoryRoot = new("--repository-root", "-r")
        {
            Description =
                "The folder that holds sources/ and knowledge/. When omitted: the STANDARDS_SAGE_HOME folder, when that is set; "
                + "else the source checkout above the program; else 'standards-sage' in the per-user application data folder.",
            Recursive = true,
        };

        /// <summary>How much is logged.</summary>
        public static readonly Option<LogEventLevel> LogLevel = new("--log-level")
        {
            Description = "Verbose, Debug, Information, Warning, Error or Fatal.",
            DefaultValueFactory = _ => LogEventLevel.Information,
            Recursive = true,
        };

        /// <summary>Whether the name and version are left out.</summary>
        public static readonly Option<bool> NoLogo = new("--no-logo")
        {
            Description = "Leave out the name and version at the start.",
            Recursive = true,
        };
    }
}
