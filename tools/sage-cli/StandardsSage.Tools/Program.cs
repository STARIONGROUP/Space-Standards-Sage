// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools
{
    using System;
    using System.CommandLine;
    using System.Linq;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;

    using StandardsSage.Tools.Commands;
    using StandardsSage.Tools.Hosting;

    /// <summary>
    /// The entry point of the <c>standards-sage</c> command.
    /// </summary>
    public static class Program
    {
        /// <summary>Runs the command line application.</summary>
        /// <param name="args">The command line, without the program name.</param>
        /// <returns>The exit code of the command that ran.</returns>
        public static Task<int> Main(string[] args) => RunAsync(args);

        /// <summary>Runs the command line application, with a say in its services.</summary>
        /// <param name="args">The command line, without the program name.</param>
        /// <param name="services">Changes the services after they are registered; <c>null</c> to leave them as they are.</param>
        /// <returns>The exit code of the command that ran.</returns>
        internal static async Task<int> RunAsync(string[] args, Action<IServiceCollection>? services = null)
        {
            ArgumentNullException.ThrowIfNull(args);

            using var encoding = new Utf8Output();

            var parseResult = BuildRootCommand().Parse(args);

            // The help that is printed for a mistake is no JSON, and a caller who asked for JSON reads nothing else.
            if (parseResult.Errors.Count > 0 && args.Contains(JsonOutput.OptionName))
            {
                await JsonOutput.WriteErrorAsync(string.Join(' ', parseResult.Errors.Select(error => error.Message)));

                return 1;
            }

            return await parseResult.InvokeAsync(new SageInvocation { Services = services });
        }

        /// <summary>
        /// Assembles the commands.
        /// </summary>
        /// <remarks>
        /// Internal so the tests can parse against exactly the command line the tool exposes.
        /// </remarks>
        /// <returns>The root command.</returns>
        internal static RootCommand BuildRootCommand() => new(
            "Builds a local knowledge base on engineering standards and serves it to AI clients.")
        {
            GlobalOptions.RepositoryRoot,
            GlobalOptions.LogLevel,
            GlobalOptions.NoLogo,
            new InstallCommand(),
            new FetchCommand(),
            new ImportCommand(),
            new ImportWordCommand(),
            new GenerateCommand(),
            new ListCommand(),
            new DiscoverCommand(),
            new CheckCommand(),
            new UseCommand(),
            new RemoveCommand(),
            new QueryCommand(),
            new ServeCommand(),
        };
    }
}
