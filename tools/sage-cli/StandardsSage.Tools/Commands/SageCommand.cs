// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Commands
{
    using System;
    using System.CommandLine;
    using System.Threading;
    using System.Threading.Tasks;

    using StandardsSage.Tools.Hosting;

    /// <summary>
    /// A command that does something with the knowledge base. A command is made before the services are, since
    /// the options that decide on them are parsed first; so it gets them when it runs.
    /// </summary>
    public abstract class SageCommand : Command
    {
        /// <summary>Initializes a new instance of the <see cref="SageCommand"/> class.</summary>
        /// <param name="name">The name.</param>
        /// <param name="description">What it does.</param>
        protected SageCommand(string name, string description)
            : base(name, description)
        {
            this.SetAction((parseResult, cancellationToken) =>
                CommandHost.RunAsync(parseResult, services => this.RunAsync(services, parseResult, cancellationToken)));
        }

        /// <summary>Does it.</summary>
        /// <param name="services">The services, made for this run.</param>
        /// <param name="parseResult">The command line.</param>
        /// <param name="cancellationToken">Cancels the run.</param>
        /// <returns>The exit code.</returns>
        protected abstract Task<int> RunAsync(IServiceProvider services, ParseResult parseResult, CancellationToken cancellationToken);
    }
}
