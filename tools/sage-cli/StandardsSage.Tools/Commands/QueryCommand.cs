// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Commands
{
    using System;
    using System.Collections.Generic;
    using System.CommandLine;
    using System.IO;
    using System.Text.Json;

    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// <c>standards-sage query</c>: a command for each question of <see cref="ISageQuery"/>.
    /// </summary>
    public sealed class QueryCommand : Command
    {
        /// <summary>Initializes a new instance of the <see cref="QueryCommand"/> class.</summary>
        public QueryCommand()
            : base("query", "Ask the knowledge base a question. The exit code is 1 when what is asked for is not there")
        {
            this.Add(Standards());
            this.Add(Standard());
            this.Add(Requirement());
            this.Add(Definition());
            this.Add(Search());
            this.Add(Find());
            this.Add(Checklist());
            this.Add(Verify());
            this.Add(Compare());
            this.Add(Resolve());
        }

        /// <summary>Makes the command that lists the standards.</summary>
        /// <returns>The command.</returns>
        private static QueryVerb<IReadOnlyList<StandardRecord>> Standards()
        {
            var branch = new Option<string?>("--branch") { Description = "Only this branch, such as E." };
            var discipline = new Option<string?>("--discipline") { Description = "Only this discipline, such as E-10." };
            var status = ChoiceOptions.One<SearchStatus>("--status", "The standards to list. The active ones when omitted.");
            var edition = Edition();

            return new(
                "standards",
                "The standards of an edition",
                (query, line) => query.Standards(
                    line.GetValue(branch), line.GetValue(discipline), line.GetValue(status), line.GetValue(edition)),
                branch, discipline, status, edition);
        }

        /// <summary>Makes the command that describes a standard.</summary>
        /// <returns>The command.</returns>
        private static QueryVerb<StandardAnswer> Standard()
        {
            var (standard, issue, revision, edition) = (Named(), Issue(), Revision(), Edition());

            return new(
                "standard",
                "One standard, with its clauses and annexes",
                (query, line) => query.Standard(
                    line.GetRequiredValue(standard), line.GetValue(issue), line.GetValue(revision), line.GetValue(edition)),
                standard, issue, revision, edition);
        }

        /// <summary>Makes the command that gives a requirement.</summary>
        /// <returns>The command.</returns>
        private static QueryVerb<RequirementAnswer> Requirement()
        {
            var (standard, issue, revision, edition) = (Named(), Issue(), Revision(), Edition());
            var number = new Option<string>("--number", "-n")
            {
                Description = "The number of the requirement, such as 5.2.1a, or the identifier the source gives it.",
                Required = true,
            };

            return new(
                "requirement",
                "One requirement: its exact text with its citation",
                (query, line) => query.Requirement(
                    line.GetRequiredValue(standard), line.GetRequiredValue(number), line.GetValue(issue), line.GetValue(revision), line.GetValue(edition)),
                standard, number, issue, revision, edition);
        }

        /// <summary>Makes the command that gives the meaning of a term.</summary>
        /// <returns>The command.</returns>
        private static QueryVerb<DefinitionsAnswer> Definition()
        {
            var term = new Option<string>("--term", "-t") { Description = "The term or its abbreviation.", Required = true };
            var standard = new Option<string?>("--standard", "-s")
            {
                Description = "The standard whose meaning counts. Every active standard that defines the term when omitted.",
            };
            var (issue, revision, edition) = (Issue(), Revision(), Edition());

            return new(
                "definition",
                "What the standards mean by a term: the exact definition with its citation",
                (query, line) => query.Definition(
                    line.GetRequiredValue(term), line.GetValue(standard), line.GetValue(issue), line.GetValue(revision), line.GetValue(edition)),
                term, standard, issue, revision, edition);
        }

        /// <summary>Makes the command that searches.</summary>
        /// <returns>The command.</returns>
        private static QueryVerb<SearchAnswer> Search()
        {
            var text = new Option<string>("--text", "-t") { Description = "The words to look for.", Required = true };
            var standard = new Option<string?>("--standard", "-s") { Description = "Only this standard." };
            var branch = new Option<string?>("--branch") { Description = "Only this branch, such as E." };
            var discipline = new Option<string?>("--discipline") { Description = "Only this discipline, such as E-10." };
            var kind = ChoiceOptions.One<RequirementKind>("--kind", "Only this kind.");
            var status = ChoiceOptions.One<SearchStatus>("--status", "The standards to search. The active ones when omitted.");
            var limit = Limit("How many hits to give.", 10, SageQuery.MaximumHits);
            var edition = Edition();

            return new(
                "search",
                "Requirements, tables and definitions by topic. It matches words, not meaning",
                (query, line) => query.Search(
                    line.GetRequiredValue(text),
                    new SearchFilter
                    {
                        Standard = line.GetValue(standard),
                        Branch = line.GetValue(branch),
                        Discipline = line.GetValue(discipline),
                        Kind = line.GetValue(kind),
                        Status = line.GetValue(status),
                    },
                    line.GetValue(limit),
                    line.GetValue(edition)),
                text, standard, branch, discipline, kind, status, limit, edition);
        }

        /// <summary>Makes the command that finds standards.</summary>
        /// <returns>The command.</returns>
        private static QueryVerb<TopicAnswer> Find()
        {
            var topic = new Option<string>("--topic", "-t") { Description = "The words to look for.", Required = true };
            var branch = new Option<string?>("--branch") { Description = "Only this branch, such as E." };
            var discipline = new Option<string?>("--discipline") { Description = "Only this discipline, such as E-10." };
            var limit = Limit("How many standards to give.", 10, SageQuery.MaximumHits);
            var edition = Edition();

            return new(
                "find",
                "The standards that deal with a topic, with their best-matching clauses. It matches words, not meaning",
                (query, line) => query.FindStandards(
                    line.GetRequiredValue(topic), line.GetValue(branch), line.GetValue(discipline), line.GetValue(limit), line.GetValue(edition)),
                topic, branch, discipline, limit, edition);
        }

        /// <summary>Makes the command that gives a checklist.</summary>
        /// <returns>The command.</returns>
        private static QueryVerb<ChecklistAnswer> Checklist()
        {
            var scope = new ScopeOptions();
            var cursor = new Option<string?>("--cursor") { Description = "The nextCursor of the page before. The first page when omitted." };
            var limit = Limit("How many requirements a page has.", 50, SageQuery.MaximumPage);

            return new(
                "checklist",
                "Every requirement to review, in pages",
                (query, line) => query.Checklist(scope.Of(line), line.GetValue(cursor), line.GetValue(limit)),
                [.. scope.All, cursor, limit]);
        }

        /// <summary>Makes the command that checks a finished review.</summary>
        /// <returns>The command.</returns>
        private static QueryVerb<ReviewCheck> Verify()
        {
            var scope = new ScopeOptions();
            var review = new Option<FileInfo>("--review")
            {
                Description = "A JSON file with the items of the review: a list of objects with requirement, verdict and quote, and "
                    + "standard if they cite one.",
                Required = true,
            };

            return new(
                "verify",
                "Check a finished review against its checklist",
                (query, line) => query.VerifyReview(scope.Of(line), Items(line.GetRequiredValue(review))),
                [.. scope.All, review]);
        }

        /// <summary>Makes the command that compares two revisions.</summary>
        /// <returns>The command.</returns>
        private static QueryVerb<ComparisonAnswer> Compare()
        {
            var from = new Option<string>("--from") { Description = "The older revision, such as ECSS-E-ST-10-02C.", Required = true };
            var to = new Option<string?>("--to") { Description = "The newer revision, such as \"ECSS-E-ST-10-02C Rev.1\". The one in force when omitted." };
            var cursor = new Option<string?>("--cursor") { Description = "The nextCursor of the page before. The first page when omitted." };
            var limit = Limit("How many differences a page has.", 25, SageQuery.MaximumPage);
            var edition = Edition();

            return new(
                "compare",
                "What changed between two revisions of a standard, in pages",
                (query, line) => query.Compare(
                    line.GetRequiredValue(from), line.GetValue(to), line.GetValue(cursor), line.GetValue(limit), line.GetValue(edition)),
                from, to, cursor, limit, edition);
        }

        /// <summary>Makes the command that resolves an address.</summary>
        /// <returns>The command.</returns>
        private static QueryVerb<ResolvedAddress> Resolve()
        {
            var address = new Option<string>("--address", "-a") { Description = "The standardssage:// address.", Required = true };
            var row = new Option<int>("--row") { Description = "For a large table: the first row to give, from 1.", DefaultValueFactory = _ => 1 };

            return new(
                "resolve",
                "What an address names",
                (query, line) => query.Resolve(line.GetRequiredValue(address), line.GetValue(row)),
                address,
                row);
        }

        /// <summary>Reads the items of a review.</summary>
        /// <param name="file">The file.</param>
        /// <returns>The items.</returns>
        /// <exception cref="InvalidDataException">It does not hold them.</exception>
        private static IReadOnlyList<ReviewItem> Items(FileInfo file)
        {
            try
            {
                return JsonSerializer.Deserialize(File.ReadAllText(file.FullName), QueryJsonContext.Readable.IReadOnlyListReviewItem)
                    ?? throw new InvalidDataException($"'{file.FullName}' holds no review");
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException($"'{file.FullName}' is not a review: {exception.Message}", exception);
            }
        }

        /// <summary>Makes the option that names a standard.</summary>
        /// <returns>The option.</returns>
        private static Option<string> Named() => new("--standard", "-s")
        {
            Description = "The standard, such as ECSS-E-ST-10-02 or \"ECSS-E-ST-10-02C Rev.1\".",
            Required = true,
        };

        /// <summary>Makes the option that names an issue.</summary>
        /// <returns>The option.</returns>
        private static Option<string?> Issue() => new("--issue") { Description = "The issue, such as C." };

        /// <summary>Makes the option that names a revision.</summary>
        /// <returns>The option.</returns>
        private static Option<int?> Revision() => new("--revision") { Description = "The revision, such as 1." };

        /// <summary>Makes the option that names an edition.</summary>
        /// <returns>The option.</returns>
        private static Option<string?> Edition() => new("--edition", "-e")
        {
            Description = "The installed edition to answer from. The default one when omitted.",
        };

        /// <summary>Makes the option that limits the size of an answer.</summary>
        /// <param name="description">What it limits.</param>
        /// <param name="usual">The number when it is omitted.</param>
        /// <param name="most">The largest number.</param>
        /// <returns>The option.</returns>
        private static Option<int> Limit(string description, int usual, int most)
        {
            var limit = new Option<int>("--limit") { Description = $"{description} At most {most}.", DefaultValueFactory = _ => usual };

            limit.Validators.Add(result =>
            {
                if (result.GetValueOrDefault<int>() is var asked && (asked < 1 || asked > most))
                {
                    result.AddError($"--limit is from 1 to {most}.");
                }
            });

            return limit;
        }

        /// <summary>The options that say what a review covers.</summary>
        private sealed class ScopeOptions
        {
            /// <summary>The standard.</summary>
            private readonly Option<string> standard = Named();

            /// <summary>The issue.</summary>
            private readonly Option<string?> issue = Issue();

            /// <summary>The revision.</summary>
            private readonly Option<int?> revision = Revision();

            /// <summary>The edition.</summary>
            private readonly Option<string?> edition = Edition();

            /// <summary>The clauses.</summary>
            private readonly Option<string[]> clauses = new("--clause", "-c")
            {
                Description = "Only this clause or annex, with its subclauses; repeatable. The whole standard when omitted.",
            };

            /// <summary>The kinds.</summary>
            private readonly Option<RequirementKind[]> kinds = ChoiceOptions.Many<RequirementKind>(
                "--kind", "Only this kind; repeatable. Every kind when omitted.");

            /// <summary>Gets all of them.</summary>
            public IReadOnlyList<Option> All => [this.standard, this.issue, this.revision, this.clauses, this.kinds, this.edition];

            /// <summary>Reads the scope.</summary>
            /// <param name="line">The command line.</param>
            /// <returns>The scope.</returns>
            public ReviewScope Of(ParseResult line) => new()
            {
                Standard = line.GetRequiredValue(this.standard),
                Issue = line.GetValue(this.issue),
                Revision = line.GetValue(this.revision),
                Clauses = line.GetValue(this.clauses) ?? [],
                Kinds = line.GetValue(this.kinds) ?? [],
                Edition = line.GetValue(this.edition),
            };
        }
    }
}
