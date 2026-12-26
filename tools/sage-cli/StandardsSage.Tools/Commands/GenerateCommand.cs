// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Commands
{
    using System;
    using System.CommandLine;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;

    using StandardsSage.Knowledge.Editions;

    /// <summary>
    /// <c>standards-sage generate</c>: generate the knowledge of imported editions.
    /// </summary>
    public sealed class GenerateCommand : SageCommand
    {
        /// <summary>The one artifact to generate.</summary>
        private readonly Argument<string?> artifact = new("artifact")
        {
            Description = "The artifact to generate, such as search-index. Every one, in their order, when omitted.",
            Arity = ArgumentArity.ZeroOrOne,
        };

        /// <summary>The edition.</summary>
        private readonly Option<EditionId?> edition = EditionOptions.Edition(
            "The edition to generate for, such as ecss-2026-02-03. Every installed one when omitted.");

        /// <summary>Initializes a new instance of the <see cref="GenerateCommand"/> class.</summary>
        public GenerateCommand()
            : base("generate", "Generate the knowledge of an edition that was imported")
        {
            this.Arguments.Add(this.artifact);
            this.Options.Add(this.edition);
        }

        /// <summary>Generates the knowledge, and writes what was done.</summary>
        /// <param name="services">The services, made for this run.</param>
        /// <param name="parseResult">The command line.</param>
        /// <param name="cancellationToken">Cancels the run.</param>
        /// <returns>0, or 1 when something was refused or skipped.</returns>
        protected override async Task<int> RunAsync(
            IServiceProvider services, ParseResult parseResult, CancellationToken cancellationToken)
        {
            var operations = services.GetRequiredService<IEditionOperations>();
            var builds = await ProgressDisplay.RunAsync(progress => operations.GenerateAsync(
                parseResult.GetValue(this.edition), parseResult.GetValue(this.artifact), progress, cancellationToken));

            BuildReport.Write(builds);

            return builds.All(BuildReport.IsComplete) ? 0 : 1;
        }
    }
}
