// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Diagnostics.CodeAnalysis;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources;

    /// <summary>
    /// Answers questions from the generated files. The manifest is read on every query and the files again
    /// when they change, so an edition that another process installs is seen at once.
    /// </summary>
    public sealed partial class SageQuery : ISageQuery
    {
        /// <summary>How many requirements of a clause are named when a clause is given as a number.</summary>
        private const int MaximumOfClause = 50;

        /// <summary>What to say when there is no edition at all.</summary>
        private const string NothingInstalled = "No edition is installed. Install one first.";

        /// <summary>Says where the files are.</summary>
        private readonly ISageLayout layout;

        /// <summary>Says which editions are installed.</summary>
        private readonly IEditionManifestStore manifests;

        /// <summary>Reads the files.</summary>
        private readonly IDocumentCache documents;

        /// <summary>Tell which body a standard is of.</summary>
        private readonly IReadOnlyList<IStandardsSource> sources;

        /// <summary>Initializes a new instance of the <see cref="SageQuery"/> class.</summary>
        /// <param name="layout">Says where the files are.</param>
        /// <param name="manifests">Says which editions are installed.</param>
        /// <param name="documents">Reads the files.</param>
        /// <param name="sources">Tell which body a standard is of.</param>
        public SageQuery(
            ISageLayout layout,
            IEditionManifestStore manifests,
            IDocumentCache documents,
            IEnumerable<IStandardsSource> sources)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(manifests);
            ArgumentNullException.ThrowIfNull(documents);
            ArgumentNullException.ThrowIfNull(sources);

            this.layout = layout;
            this.manifests = manifests;
            this.documents = documents;
            this.sources = [.. sources];
        }

        /// <summary>Lists the standards of an edition.</summary>
        /// <param name="branch">Only this branch, such as <c>E</c>; <c>null</c> for every one.</param>
        /// <param name="discipline">Only this discipline, such as <c>E-10</c>; <c>null</c> for every one.</param>
        /// <param name="status">Only this status; <c>null</c> for the active standards, as in a search.</param>
        /// <param name="edition">The edition; <c>null</c> for the default one.</param>
        /// <returns>
        /// The revisions, by standard and then from old to new. It is a miss when none is of the branch or
        /// discipline.
        /// </returns>
        /// <exception cref="KnowledgeUnreadableException">The knowledge of the edition cannot be read.</exception>
        public QueryResult<IReadOnlyList<StandardRecord>> Standards(
            string? branch = null, string? discipline = null, SearchStatus? status = null, string? edition = null)
        {
            if (!TryEdition(this.Manifest(), edition, null, out var id, out var miss))
            {
                return QueryResult<IReadOnlyList<StandardRecord>>.Missed(miss, null);
            }

            var grounding = this.Ground(GroundingTier.Derived, id, this.layout.Standards(id));

            return Limit(this.StandardsOf(id).Standards, branch, discipline, status, out var standards) is { } filtered
                ? QueryResult<IReadOnlyList<StandardRecord>>.Missed(filtered, grounding)
                : QueryResult<IReadOnlyList<StandardRecord>>.Found(standards, grounding);
        }

        /// <summary>Gives a standard with its outline.</summary>
        /// <param name="standard">The standard, with or without its issue and revision.</param>
        /// <param name="issue">The issue, such as <c>C</c>; <c>null</c> to leave it open.</param>
        /// <param name="revision">The revision, 0 for none; <c>null</c> to leave it open.</param>
        /// <param name="edition">The edition; <c>null</c> for the default one of the body.</param>
        /// <returns>The standard.</returns>
        /// <exception cref="ArgumentException"><paramref name="standard"/> is blank.</exception>
        /// <exception cref="KnowledgeUnreadableException">The knowledge of the edition cannot be read.</exception>
        public QueryResult<StandardAnswer> Standard(
            string standard, string? issue = null, int? revision = null, string? edition = null) =>
            this.InStandard(standard, issue, revision, edition, this.Describe);

        /// <summary>Gives one requirement.</summary>
        /// <param name="standard">The standard, with or without its issue and revision.</param>
        /// <param name="number">
        /// The number, such as <c>5.2.1a</c>, or the source's own identifier. When a deleted placeholder has the
        /// same number as a requirement, the requirement answers and a warning mentions the placeholder.
        /// </param>
        /// <param name="issue">The issue, such as <c>C</c>; <c>null</c> to leave it open.</param>
        /// <param name="revision">The revision, 0 for none; <c>null</c> to leave it open.</param>
        /// <param name="edition">The edition; <c>null</c> for the default one of the body.</param>
        /// <returns>The requirement.</returns>
        /// <exception cref="ArgumentException"><paramref name="standard"/> or <paramref name="number"/> is blank.</exception>
        /// <exception cref="KnowledgeUnreadableException">The knowledge of the edition cannot be read.</exception>
        public QueryResult<RequirementAnswer> Requirement(
            string standard, string number, string? issue = null, int? revision = null, string? edition = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(number);

            var asked = TextForm.Stored(number);

            return this.InStandard(standard, issue, revision, edition, located =>
                this.Find(located, record => record.Number == asked)
                ?? this.Find(located, record => record.SourceId == asked)
                ?? this.NoRequirement(located, asked));
        }

        /// <summary>Gives what a <c>standardssage://</c> address names.</summary>
        /// <param name="address">The address.</param>
        /// <param name="row">For a large table: the first row to give, counted from 1 after the headings.</param>
        /// <returns>
        /// What it names. A table or a definition is unavailable when no Word file of the standard was read.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="address"/> is blank, or <paramref name="row"/> is less than 1.
        /// </exception>
        /// <exception cref="KnowledgeUnreadableException">The knowledge of the edition cannot be read.</exception>
        public QueryResult<ResolvedAddress> Resolve(string address, int row = 1)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(address);
            ArgumentOutOfRangeException.ThrowIfLessThan(row, 1);

            if (!SageAddress.TryParse(address.Trim(), out var parsed))
            {
                return QueryResult<ResolvedAddress>.Missed(
                    new Miss(
                        MissReason.Address,
                        $"'{address}' is not an address. An address names an edition, a standard with its issue, and what "
                        + "is meant in it, such as standardssage://ecss-2026-02-03/ECSS-E-ST-10-02C-Rev.1/req/5.2.1a.",
                        []),
                    null);
            }

            var target = parsed.Target ?? string.Empty;

            return this.InStandard(parsed.Designation.ToString(), null, null, parsed.Edition.ToString(), located => parsed.Kind switch
            {
                SageAddressKind.Standard => Resolved(
                    this.Describe(located), value => new ResolvedAddress { Kind = parsed.Kind, Standard = value }),
                SageAddressKind.Requirement => Resolved(
                    this.Find(located, record => record.Number == target) ?? this.NoRequirement(located, target),
                    value => new ResolvedAddress { Kind = parsed.Kind, Requirement = value }),
                SageAddressKind.SourceId => Resolved(
                    this.Find(located, record => record.SourceId == target) ?? this.NoRequirement(located, target),
                    value => new ResolvedAddress { Kind = parsed.Kind, Requirement = value }),
                SageAddressKind.Clause => Resolved(
                    this.Clause(located, target), value => new ResolvedAddress { Kind = parsed.Kind, Clause = value }),
                SageAddressKind.Table => Resolved(
                    this.Table(located, TableKind.Table, target, row), value => new ResolvedAddress { Kind = parsed.Kind, Table = value }),
                SageAddressKind.Figure => Resolved(
                    this.Table(located, TableKind.Figure, target, row), value => new ResolvedAddress { Kind = parsed.Kind, Table = value }),
                SageAddressKind.Definition => Resolved(
                    this.Definition(located, target), value => new ResolvedAddress { Kind = parsed.Kind, Definition = value }),
                _ => throw new UnreachableException($"nothing resolves an address of kind {parsed.Kind}"),
            });
        }

        /// <summary>Wraps the result of a query in what an address resolves to.</summary>
        /// <typeparam name="T">What the query returns.</typeparam>
        /// <param name="result">The result.</param>
        /// <param name="wrap">Wraps its value.</param>
        /// <returns>The same result, with the value wrapped.</returns>
        private static QueryResult<ResolvedAddress> Resolved<T>(QueryResult<T> result, Func<T, ResolvedAddress> wrap)
            where T : class
        {
            if (result is { Value: { } value, Grounding: { } grounding })
            {
                return QueryResult<ResolvedAddress>.Found(wrap(value), grounding);
            }

            return result.Unavailable is { } reason
                ? QueryResult<ResolvedAddress>.NotGenerated(reason)
                : QueryResult<ResolvedAddress>.Missed(result.Miss!, result.Grounding);
        }

        /// <summary>Settles which edition answers.</summary>
        /// <param name="manifest">What is installed.</param>
        /// <param name="text">The edition asked for, or <c>null</c>.</param>
        /// <param name="body">The body of the standard asked for; <c>null</c> when none was named.</param>
        /// <param name="edition">The edition.</param>
        /// <param name="miss">Why there is none.</param>
        /// <returns><c>true</c> when there is one.</returns>
        private static bool TryEdition(
            EditionManifest manifest,
            string? text,
            string? body,
            [NotNullWhen(true)] out EditionId? edition,
            [NotNullWhen(false)] out Miss? miss)
        {
            var ids = manifest.GetIds().Where(id => body is null || id.Body == body).ToList();
            var installed = ids.Select(id => id.ToString()).ToList();
            var name = body is null ? "edition" : $"{body.ToUpperInvariant()} edition";

            (edition, miss) = (null, null);

            if (installed.Count == 0)
            {
                miss = new Miss(MissReason.Edition, body is null ? NothingInstalled : $"No {name} is installed. Install one first.", []);
            }
            else if (text is not null)
            {
                var asked = text.Trim();
                edition = ids.Find(id => id.ToString() == asked);
                miss = edition is null
                    ? new Miss(
                        MissReason.Edition,
                        $"There is no {name} '{asked}' installed. Installed: {string.Join(", ", installed)}.",
                        installed)
                    : null;
            }
            else if ((body ?? (manifest.Defaults.Count == 1 ? ids[0].Body : null)) is { } only)
            {
                edition = manifest.DefaultOf(only)!;
            }
            else
            {
                miss = new Miss(
                    MissReason.Edition,
                    $"Editions of several bodies are installed: name one of {string.Join(", ", installed)}.",
                    installed);
            }

            return edition is not null;
        }

        /// <summary>
        /// Writes a standard the way designations are written, whatever kind of hyphens, spaces and capitals it
        /// was typed with.
        /// </summary>
        /// <param name="text">The standard, with or without its issue and revision.</param>
        /// <returns>The text to look for.</returns>
        private static string Spelled(string text)
        {
            var spelled = TextForm.Comparison(text).ToUpperInvariant();

            spelled = RevisionPart().Replace(spelled, "-Rev.$1");
            spelled = CorrigendumPart().Replace(spelled, "-Corr.$1");

            spelled = IssueGap().Replace(spelled, string.Empty);

            return spelled.Replace(' ', '-');
        }

        /// <summary>Whether a revision is one that was asked for.</summary>
        /// <param name="record">The revision.</param>
        /// <param name="named">The designation asked for, or <c>null</c>.</param>
        /// <param name="issue">The issue asked for, or <c>null</c>.</param>
        /// <param name="revision">The revision asked for, or <c>null</c>.</param>
        /// <returns><c>true</c> when it contradicts none of them.</returns>
        private static bool Fits(StandardRecord record, StandardDesignation? named, string? issue, int? revision)
        {
            // "ECSS-X-ST-10C" beside "revision 1" is C Rev.1. On its own it is the issue before any revision.
            var issueOnly = named is { Revision: 0, Corrigendum: 0 } && revision is not null;

            return (named is null || record.Issue == named.Issue)
                && (named is null || issueOnly || (record.Revision, record.Corrigendum) == (named.Revision, named.Corrigendum))
                && (issue is null || record.Issue == issue)
                && (revision is null || record.Revision == revision);
        }

        /// <summary>Says in words which revision was asked for.</summary>
        /// <param name="named">The designation asked for, or <c>null</c>.</param>
        /// <param name="issue">The issue asked for, or <c>null</c>.</param>
        /// <param name="revision">The revision asked for, or <c>null</c>.</param>
        /// <returns>The words.</returns>
        private static string Asked(StandardDesignation? named, string? issue, int? revision) => string.Join(", ", new[]
        {
            named?.ToCitation(),
            issue is null ? null : $"issue {issue}",
            revision is null ? null : string.Create(CultureInfo.InvariantCulture, $"revision {revision}"),
        }.OfType<string>());

        /// <summary>Warns about a standard that is no longer in force.</summary>
        /// <param name="located">The standard.</param>
        /// <returns>The warning, if there is one.</returns>
        private static IEnumerable<string> Supersession(Located located)
        {
            if (located.Standard.Status != StandardStatus.Superseded)
            {
                yield break;
            }

            var successor = located.All.SingleOrDefault(other => other.Designation == located.Standard.SupersededBy);

            yield return $"{located.Designation.ToCitation()} is superseded. " + successor switch
            {
                null => $"Edition {located.Edition} holds no later revision.",
                { Status: StandardStatus.Active } => $"The revision in force is {Cited(successor)}.",
                _ => $"The newest revision in edition {located.Edition} is {Cited(successor)}, which is superseded too.",
            };
        }

        /// <summary>Warns about what the source left incomplete or contradictory.</summary>
        /// <param name="located">The standard.</param>
        /// <param name="record">The requirement.</param>
        /// <param name="sharing">The other records with the same number.</param>
        /// <returns>The warnings.</returns>
        private static IEnumerable<string> Irregularities(
            Located located, RequirementRecord record, IReadOnlyList<RequirementRecord> sharing)
        {
            if (record.Kind == RequirementKind.Deleted)
            {
                yield return $"This requirement was deleted in {located.Designation.ToCitation()}. What is left is a "
                    + "placeholder, which can say where it went.";
            }

            foreach (var flag in record.Flags)
            {
                yield return flag switch
                {
                    RequirementFlag.DifferingDuplicate =>
                        "The source holds this requirement twice, with a difference. This is the first of the two; check it "
                        + "in the standard itself.",
                    RequirementFlag.DifferingSymbols =>
                        "The source can have lost a symbol here, which can change a value or a unit. The Word file of the standard "
                        + $"differs: {string.Join("; ", record.SymbolDifferences.Select(each => $"'{each.Source}' is '{each.Word}' there"))}. "
                        + "Check it in the standard itself.",
                    RequirementFlag.MarkedDeleted =>
                        "The source marks this requirement as deleted, but gives its text. Check it in the standard itself.",
                    RequirementFlag.NoNumber => "The source gives no number for this requirement.",
                    RequirementFlag.NoText => "The source gives no text for this requirement. Read the standard itself.",
                    RequirementFlag.SharedNumber => $"The number {record.Number} is also that of " + string.Join(
                        " and ",
                        sharing.Select(other => other.Kind == RequirementKind.Deleted
                            ? $"the placeholder of a deleted requirement, {other.SourceId}"
                            : $"another requirement, {other.SourceId}")) + ".",
                    _ => throw new UnreachableException($"nothing explains the flag {flag}"),
                };
            }
        }

        /// <summary>The address of a requirement: by its number, when that names it and not another one.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <param name="record">The requirement.</param>
        /// <param name="requirements">The requirements of the standard.</param>
        /// <returns>The address.</returns>
        private static string AddressOf(
            EditionId edition, StandardDesignation standard, RequirementRecord record, IReadOnlyList<RequirementRecord> requirements) =>
            IsNamedByNumber(record, requirements)
                ? SageAddress.Requirement(edition, standard, record.Number!)
                : SageAddress.SourceId(edition, standard, record.SourceId);

        /// <summary>Whether the number of a requirement names it, and not another one with the same number.</summary>
        /// <param name="record">The requirement.</param>
        /// <param name="requirements">The requirements of the standard.</param>
        /// <returns><c>true</c> when a lookup of the number gives this requirement.</returns>
        private static bool IsNamedByNumber(RequirementRecord record, IReadOnlyList<RequirementRecord> requirements) =>
            record.Number is { } number && Preferred(requirements.Where(other => other.Number == number)) == record;

        /// <summary>The record that a number names: a requirement comes before the placeholder of a deleted one.</summary>
        /// <param name="records">The records with the number.</param>
        /// <returns>The record, or <c>null</c> when there are none.</returns>
        private static RequirementRecord? Preferred(IEnumerable<RequirementRecord> records) =>
            records.OrderBy(record => record.Kind == RequirementKind.Deleted).FirstOrDefault();

        /// <summary>Says that a standard has no requirements at all, as a glossary.</summary>
        /// <param name="located">The standard.</param>
        /// <returns>The words.</returns>
        private static string NoRequirements(Located located) =>
            $"{located.Designation.ToCitation()} has no requirements. What it defines is found by its term.";

        /// <summary>Gives the titles that say what a clause is about.</summary>
        /// <param name="document">The standard, with the titles of its clauses.</param>
        /// <param name="clause">The clause, if there is one.</param>
        /// <returns>Those of the clause and of the clauses above it, from the top, as far as they are known.</returns>
        private static IReadOnlyList<ClauseTitle> TitlesOf(RequirementsDocument document, string? clause) =>
            [.. document.Clauses.Where(title => RequirementNumber.IsWithin(clause, title.Number))];

        /// <summary>The designation of a standard as it is printed.</summary>
        /// <param name="standard">The standard.</param>
        /// <returns>The text for a citation.</returns>
        private static string Cited(StandardRecord standard) => StandardDesignation.Parse(standard.Designation).ToCitation();

        /// <summary>A revision at the end of a standard, in the ways people write it.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"[\s-]*REV\.?\s*([0-9]+)", RegexOptions.CultureInvariant)]
        private static partial Regex RevisionPart();

        /// <summary>A corrigendum at the end of a standard, in the ways people write it.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"[\s-]*CORR\.?\s*([0-9]+)", RegexOptions.CultureInvariant)]
        private static partial Regex CorrigendumPart();

        /// <summary>A space or hyphen between a standard and its issue, where people leave one.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"(?<=[0-9])[ -](?=[A-Z](?:-|\z))", RegexOptions.CultureInvariant)]
        private static partial Regex IssueGap();

        /// <summary>
        /// Finds the revision of a standard that is asked for and answers from it. When there is none, the
        /// result is a miss: no other revision takes its place.
        /// </summary>
        /// <typeparam name="T">What the query returns.</typeparam>
        /// <param name="standard">The standard, with or without its issue and revision.</param>
        /// <param name="issue">The issue, or <c>null</c>.</param>
        /// <param name="revision">The revision, or <c>null</c>.</param>
        /// <param name="edition">The edition, or <c>null</c>.</param>
        /// <param name="answer">Answers from the revision.</param>
        /// <returns>The answer or the miss.</returns>
        private QueryResult<T> InStandard<T>(
            string standard, string? issue, int? revision, string? edition, Func<Located, QueryResult<T>> answer)
            where T : class
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(standard);

            var manifest = this.Manifest();
            var spelled = Spelled(standard);
            var source = this.sources.FirstOrDefault(source => source.Owns(spelled));

            if (source is null)
            {
                return QueryResult<T>.Missed(this.NoBody(manifest, standard, spelled), null);
            }

            if (!TryEdition(manifest, edition, source.Body, out var id, out var miss))
            {
                return QueryResult<T>.Missed(miss, null);
            }

            StandardDesignation.TryParse(spelled, out var named);

            var askedIssue = string.IsNullOrWhiteSpace(issue) ? null : issue.Trim().ToUpperInvariant();
            var all = this.StandardsOf(id).Standards;
            var grounding = this.Ground(GroundingTier.Derived, id, this.layout.Standards(id));
            var revisions = all
                .Where(record => record.Standard == (named?.Standard ?? spelled))
                .OrderBy(record => record.Status)
                .ThenByDescending(record => StandardDesignation.Parse(record.Designation))
                .ToList();

            if (revisions.Count == 0)
            {
                return QueryResult<T>.Missed(
                    new Miss(
                        MissReason.Standard,
                        $"Edition {id} holds no standard {named?.Standard ?? spelled}.",
                        NearMatches.Standards(all.Select(record => record.Standard), spelled)),
                    grounding);
            }

            if (revisions.Find(record => Fits(record, named, askedIssue, revision)) is not { } found)
            {
                var held = revisions.Select(record =>
                    $"{Cited(record)} ({(record.Status == StandardStatus.Active ? "active" : "superseded")})");

                return QueryResult<T>.Missed(
                    new Miss(
                        MissReason.Revision,
                        $"Edition {id} does not hold {revisions[0].Standard} as {Asked(named, askedIssue, revision)}. It "
                        + $"holds {string.Join(", ", held)}.",
                        [.. revisions.Select(record => record.Designation)]),
                    grounding);
            }

            return answer(new Located(source, id, all, found, StandardDesignation.Parse(found.Designation)));
        }

        /// <summary>Answers with a standard and its outline.</summary>
        /// <param name="located">The standard.</param>
        /// <returns>The answer.</returns>
        private QueryResult<StandardAnswer> Describe(Located located)
        {
            var document = this.DocumentOf(located.Edition, located.Designation);
            var requirements = document.Requirements;
            var outline = new Outline(located.Designation, document);

            return QueryResult<StandardAnswer>.Found(
                new StandardAnswer
                {
                    Address = SageAddress.Standard(located.Edition, located.Designation),
                    Standard = located.Standard,
                    Warnings = [.. Supersession(located)],
                    Definitions = this.DefinitionsOf(located.Edition, located.Designation)?.Definitions.Count,
                    Clauses = outline.Clauses,
                    Annexes = outline.Annexes,
                    WithoutNumber = [.. requirements.Where(record => record.Number is null).Select(record => record.SourceId)],
                },
                this.Ground(GroundingTier.Derived, located));
        }

        /// <summary>Answers with a requirement.</summary>
        /// <param name="located">The standard.</param>
        /// <param name="isAsked">Whether a record has the number or identifier asked for.</param>
        /// <returns>The answer; <c>null</c> when there is no such requirement.</returns>
        private QueryResult<RequirementAnswer>? Find(Located located, Func<RequirementRecord, bool> isAsked)
        {
            var requirements = this.RequirementsOf(located);

            if (Preferred(requirements.Where(isAsked)) is not { } record)
            {
                return null;
            }

            var sharing = requirements.Where(other => other.Number == record.Number && other != record).ToList();
            var tables = this.TablesOf(located.Edition, located.Designation);
            var (found, missing) = TablesFor(tables, record);

            return QueryResult<RequirementAnswer>.Found(
                new RequirementAnswer
                {
                    Citation = $"{located.Designation.ToCitation()}, requirement {record.Number ?? record.SourceId}",
                    Address = AddressOf(located.Edition, located.Designation, record, requirements),
                    Standard = located.Standard.Designation,
                    Number = record.Number,
                    SourceId = record.SourceId,
                    Kind = record.Kind,
                    Text = record.Text,
                    Notes = record.Notes,
                    Clause = record.Clause,
                    Titles = TitlesOf(this.DocumentOf(located.Edition, located.Designation), record.Clause),
                    Change = record.Change,
                    Status = record.Status,
                    SupersededBy = located.Standard.SupersededBy,
                    Flags = record.Flags,
                    Warnings = [.. Supersession(located), .. Irregularities(located, record, sharing), .. this.Missing(located, tables, missing)],
                    References = record.References,
                    Tables = Describe(located, found, tables?.Tables ?? []),
                    Copyright = located.Source.Copyright,
                },
                this.Ground(GroundingTier.Normative, located));
        }

        /// <summary>Says that a requirement is not there, and which come near.</summary>
        /// <param name="located">The standard.</param>
        /// <param name="asked">The number or identifier asked for.</param>
        /// <returns>The miss.</returns>
        private QueryResult<RequirementAnswer> NoRequirement(Located located, string asked)
        {
            var records = this.RequirementsOf(located);
            var live = records.Where(record => record.Kind != RequirementKind.Deleted).ToList();
            var inClause = records.Where(record => RequirementNumber.IsWithin(record.Clause, asked)).ToList();
            var cited = located.Designation.ToCitation();

            string message;
            IReadOnlyList<string> suggestions;

            if (inClause.Count > 0)
            {
                var held = inClause.Intersect(live).ToList();

                message = held.Count > 0
                    ? $"{asked} is a clause of {cited}, not a requirement. Requirements in it: {held.Count}"
                        + (held.Count > MaximumOfClause ? $", of which the first {MaximumOfClause} are named." : ".")
                    : $"{asked} is a clause of {cited}, not a requirement. It holds only deleted requirements.";
                suggestions = Named((held.Count > 0 ? held : inClause).Take(MaximumOfClause));
            }
            else
            {
                message = $"{cited} has no requirement {asked}.";
                suggestions = NearMatches.Numbers(Named(live), asked);

                if (suggestions.Count > 0)
                {
                    message += " The suggestions are the nearest ones. Read one before relying on it.";
                }
                else if (records.Count == 0)
                {
                    message = NoRequirements(located);
                }
                else
                {
                    var main = new Outline(located.Designation, this.DocumentOf(located.Edition, located.Designation)).Numbers
                        .Where(clause => RequirementNumber.ParentOf(clause) is null);

                    message += $" Its main clauses and annexes with requirements: {string.Join(", ", main)}.";
                }
            }

            return QueryResult<RequirementAnswer>.Missed(
                new Miss(MissReason.Number, message, suggestions), this.Ground(GroundingTier.Derived, located));

            static IReadOnlyList<string> Named(IEnumerable<RequirementRecord> records) =>
                [.. records.Select(record => record.Number).OfType<string>().Distinct()];
        }

        /// <summary>Answers with a clause.</summary>
        /// <param name="located">The standard.</param>
        /// <param name="number">The number of the clause.</param>
        /// <returns>The answer or the miss.</returns>
        private QueryResult<ClauseAnswer> Clause(Located located, string number)
        {
            var records = this.RequirementsOf(located);
            var within = records.Where(record => RequirementNumber.IsWithin(record.Clause, number)).ToList();
            var grounding = this.Ground(GroundingTier.Derived, located);

            return within.Count == 0
                ? QueryResult<ClauseAnswer>.Missed(this.NoClause(located, number), grounding)
                : QueryResult<ClauseAnswer>.Found(
                    new ClauseAnswer
                    {
                        Address = SageAddress.Clause(located.Edition, located.Designation, number),
                        Standard = located.Standard.Designation,
                        Number = number,
                        Titles = TitlesOf(this.DocumentOf(located.Edition, located.Designation), number),
                        Warnings = [.. Supersession(located)],
                        Requirements =
                        [
                            .. within.Select(record => new ListedRequirement(record.Number!, record.SourceId, record.Kind)),
                        ],
                    },
                    grounding);
        }

        /// <summary>Says that a clause is not there, and which come near.</summary>
        /// <param name="located">The standard.</param>
        /// <param name="number">The number of the clause.</param>
        /// <returns>The miss.</returns>
        private Miss NoClause(Located located, string number) => new(
            MissReason.Clause,
            $"{located.Designation.ToCitation()} has no clause or annex {number} with requirements.",
            NearMatches.Clauses(new Outline(located.Designation, this.DocumentOf(located.Edition, located.Designation)).Numbers, number));

        /// <summary>Says that no source knows a standard.</summary>
        /// <param name="manifest">What is installed.</param>
        /// <param name="standard">The standard as it was asked for.</param>
        /// <param name="spelled">The same, as designations are written.</param>
        /// <returns>The miss, with the standards of the default editions that look like it.</returns>
        private Miss NoBody(EditionManifest manifest, string standard, string spelled)
        {
            var bodies = manifest.Defaults.Keys.Select(body => body.ToUpperInvariant()).ToList();

            return new Miss(
                bodies.Count > 0 ? MissReason.Standard : MissReason.Edition,
                bodies.Count > 0
                    ? $"'{standard}' is not a standard of an installed body. Installed: {string.Join(", ", bodies)}."
                    : NothingInstalled,
                NearMatches.Standards(
                    manifest.Defaults.Values.SelectMany(edition => this.StandardsOf(EditionId.Parse(edition)).Standards)
                        .Select(record => record.Standard),
                    spelled));
        }

        /// <summary>Reads the manifest.</summary>
        /// <returns>What is installed.</returns>
        /// <exception cref="KnowledgeUnreadableException">It is not valid.</exception>
        private EditionManifest Manifest()
        {
            try
            {
                return this.manifests.Read();
            }
            catch (InvalidDataException exception)
            {
                throw new KnowledgeUnreadableException(exception.Message, exception);
            }
        }

        /// <summary>Reads the standards of an edition.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The document.</returns>
        private StandardsDocument StandardsOf(EditionId edition) => this.documents.Get(
            this.layout.Standards(edition),
            RecordsJsonContext.Default.StandardsDocument,
            GeneratedFiles.IsCurrent);

        /// <summary>Reads the requirements of a standard.</summary>
        /// <param name="located">The standard.</param>
        /// <returns>The requirements, in the order of the standard.</returns>
        private IReadOnlyList<RequirementRecord> RequirementsOf(Located located) =>
            this.RequirementsOf(located.Edition, located.Designation);

        /// <summary>Reads the requirements of a standard.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The requirements, in the order of the standard.</returns>
        private IReadOnlyList<RequirementRecord> RequirementsOf(EditionId edition, StandardDesignation standard) =>
            this.DocumentOf(edition, standard).Requirements;

        /// <summary>Reads the requirements of a standard with the titles of its clauses.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The document.</returns>
        private RequirementsDocument DocumentOf(EditionId edition, StandardDesignation standard) => this.documents.Get(
            this.layout.Requirements(edition, standard),
            RecordsJsonContext.Default.RequirementsDocument,
            GeneratedFiles.IsCurrent);

        /// <summary>Says that an answer comes from the requirements of a standard.</summary>
        /// <param name="tier">The tier.</param>
        /// <param name="located">The standard.</param>
        /// <returns>The grounding.</returns>
        private Grounding Ground(GroundingTier tier, Located located) =>
            this.Ground(tier, located.Edition, this.layout.Requirements(located.Edition, located.Designation));

        /// <summary>Says which file an answer comes from.</summary>
        /// <param name="tier">The tier.</param>
        /// <param name="edition">The edition.</param>
        /// <param name="file">The file.</param>
        /// <returns>The grounding.</returns>
        private Grounding Ground(GroundingTier tier, EditionId edition, FileInfo file) => new(
            tier, edition.ToString(), Path.GetRelativePath(this.layout.Root.FullName, file.FullName).Replace('\\', '/'));

        /// <summary>The revision of a standard that answers.</summary>
        /// <param name="Source">The source of its body.</param>
        /// <param name="Edition">The edition.</param>
        /// <param name="All">Every standard of the edition.</param>
        /// <param name="Standard">The revision.</param>
        /// <param name="Designation">Its designation.</param>
        private sealed record Located(
            IStandardsSource Source,
            EditionId Edition,
            IReadOnlyList<StandardRecord> All,
            StandardRecord Standard,
            StandardDesignation Designation);
    }
}
