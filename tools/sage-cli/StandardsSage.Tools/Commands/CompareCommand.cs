// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Commands
{
    using System;
    using System.CommandLine;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;

    using StandardsSage.Knowledge.Query;

    /// <summary>
    /// <c>standards-sage query compare</c>: what changed between two revisions of a standard, or between two editions.
    /// </summary>
    internal sealed class CompareCommand : SageCommand
    {
        /// <summary>The older revision.</summary>
        private readonly Option<string?> from = new("--from")
        {
            Description = "The older revision, such as ECSS-E-ST-10-02C. Omit it to compare two editions as a whole.",
        };

        /// <summary>The newer revision.</summary>
        private readonly Option<string?> to = new("--to")
        {
            Description = "The newer revision, such as \"ECSS-E-ST-10-02C Rev.1\". When omitted: the one in force, and with --from-edition what --from names in the newer edition.",
        };

        /// <summary>Where the page starts.</summary>
        private readonly Option<string?> cursor = new("--cursor") { Description = "The nextCursor of the page before. The first page when omitted." };

        /// <summary>The size of a page.</summary>
        private readonly Option<int> limit = QueryCommand.Limit("How many differences a page has. Without --from there are no pages.", 25, SageQuery.MaximumPage);

        /// <summary>The edition, or the newer of two.</summary>
        private readonly Option<string?> edition = QueryCommand.Edition();

        /// <summary>The older of two editions.</summary>
        private readonly Option<string?> fromEdition = new("--from-edition") { Description = "The older edition, to compare it with --edition." };

        /// <summary>Initializes a new instance of the <see cref="CompareCommand"/> class.</summary>
        public CompareCommand()
            : base("compare", "What changed between two revisions of a standard, in pages, or between two editions")
        {
            this.Options.Add(this.from);
            this.Options.Add(this.to);
            this.Options.Add(this.cursor);
            this.Options.Add(this.limit);
            this.Options.Add(this.edition);
            this.Options.Add(this.fromEdition);
            this.Options.Add(JsonOutput.CreateOption());

            this.Validators.Add(result =>
            {
                if (result.GetResult(this.from) is not null)
                {
                    return;
                }

                if (result.GetResult(this.fromEdition) is null)
                {
                    result.AddError("Give --from, the older revision, or --from-edition, the older of two editions to compare as a whole.");
                }
                else if (result.GetResult(this.to) is not null || result.GetResult(this.cursor) is not null)
                {
                    result.AddError("--to and --cursor need --from. Two editions as a whole are compared without them.");
                }
            });
        }

        /// <summary>Compares, and writes what differs or why there is no answer.</summary>
        /// <param name="services">The services, made for this run.</param>
        /// <param name="parseResult">The command line.</param>
        /// <param name="cancellationToken">Cancels the run.</param>
        /// <returns>0, or 1 when there is no answer.</returns>
        protected override Task<int> RunAsync(IServiceProvider services, ParseResult parseResult, CancellationToken cancellationToken)
        {
            var query = services.GetRequiredService<ISageQuery>();
            var newer = parseResult.GetValue(this.edition);
            var older = parseResult.GetValue(this.fromEdition);

            return parseResult.GetValue(this.from) is { } standard
                ? QueryOutput.WriteAsync(
                    query.Compare(standard, parseResult.GetValue(this.to), parseResult.GetValue(this.cursor), parseResult.GetValue(this.limit), newer, older),
                    parseResult)
                : QueryOutput.WriteAsync(query.CompareEditions(older!, newer), parseResult);
        }
    }
}
