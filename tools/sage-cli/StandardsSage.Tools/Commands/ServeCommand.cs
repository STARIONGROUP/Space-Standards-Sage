// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Commands
{
    using System;
    using System.CommandLine;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;

    using ModelContextProtocol.Server;

    using StandardsSage.Knowledge.Layout;

    /// <summary>
    /// <c>standards-sage serve</c>: the MCP server, on standard input and output.
    /// </summary>
    public sealed class ServeCommand : SageCommand
    {
        /// <summary>
        /// How long an install waits for another one. Each client starts a server of its own, on the same
        /// editions, so two at once is no mistake there.
        /// </summary>
        public static readonly TimeSpan OperationWait = TimeSpan.FromMinutes(10);

        /// <summary>Initializes a new instance of the <see cref="ServeCommand"/> class.</summary>
        public ServeCommand()
            : base("serve", "Run the MCP server on standard input and output. An AI client starts it")
        {
        }

        /// <summary>Whether the server runs, and standard output is for the protocol alone.</summary>
        /// <param name="parseResult">The command line.</param>
        /// <returns><c>true</c> for this command.</returns>
        public static bool Runs(ParseResult parseResult)
        {
            ArgumentNullException.ThrowIfNull(parseResult);

            return parseResult.CommandResult.Command is ServeCommand;
        }

        /// <summary>Answers a client until it goes away.</summary>
        /// <param name="services">The services, made for this run.</param>
        /// <param name="parseResult">The command line.</param>
        /// <param name="cancellationToken">Cancels the run.</param>
        /// <returns>0</returns>
        protected override async Task<int> RunAsync(
            IServiceProvider services, ParseResult parseResult, CancellationToken cancellationToken)
        {
            // Now, since a wrong setting of the home folder would otherwise fail every call without a reason.
            services.GetRequiredService<ISageLayout>();

            await services.GetRequiredService<McpServer>().RunAsync(cancellationToken);

            return 0;
        }
    }
}
