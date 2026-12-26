// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Adds what the Word files have and the EARM has not: the titles. It also reports how well the files fit.
    /// </summary>
    public sealed class WordEnrichment
    {
        /// <summary>Says where the files are.</summary>
        private readonly ISageLayout layout;

        /// <summary>Reads a Word file.</summary>
        private readonly IWordReader reader;

        /// <summary>Initializes a new instance of the <see cref="WordEnrichment"/> class.</summary>
        /// <param name="layout">Says where the files are.</param>
        /// <param name="reader">Reads a Word file.</param>
        public WordEnrichment(ISageLayout layout, IWordReader reader)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(reader);

            this.layout = layout;
            this.reader = reader;
        }

        /// <summary>Adds what the Word files of an edition have.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="earm">What its EARM has.</param>
        /// <param name="cancellationToken">Cancels the work.</param>
        /// <returns>
        /// The same with the titles, and the report. A standard without a Word file that can be read stays as it was.
        /// </returns>
        public (NormalizedEarm Earm, WordReport Report) Enrich(EditionId edition, NormalizedEarm earm, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(edition);
            ArgumentNullException.ThrowIfNull(earm);

            var read = earm.Requirements.AsParallel().AsOrdered().WithCancellation(cancellationToken)
                .WithDegreeOfParallelism(Math.Clamp(Environment.ProcessorCount / 2, 1, 8))
                .Select(document => this.Enrich(edition, document))
                .ToList();
            var titles = read.ToDictionary(each => each.Document.Designation, each => each.Title, StringComparer.Ordinal);
            var reported = read.Select(each => each.Report).OfType<WordStandard>().ToList();
            var standards = earm.Standards.Standards.Select(standard => standard with { Title = titles.GetValueOrDefault(standard.Designation) }).ToList();

            return (
                earm with
                {
                    Requirements = [.. read.Select(each => each.Document)],
                    Standards = earm.Standards with { Standards = standards },
                },
                new WordReport
                {
                    SchemaVersion = WordReport.CurrentSchemaVersion,
                    Edition = edition.ToString(),
                    Standards = reported,
                    Missing =
                    [
                        .. standards.Where(standard => standard.Status == StandardStatus.Active).Select(standard => standard.Designation)
                            .Except(reported.Select(standard => standard.Designation), StringComparer.Ordinal),
                    ],
                });
        }

        /// <summary>Adds the titles to the requirements of a standard.</summary>
        /// <param name="document">The requirements.</param>
        /// <param name="clauses">The titles.</param>
        /// <returns>The same with titles.</returns>
        private static RequirementsDocument WithTitles(RequirementsDocument document, IReadOnlyList<ClauseTitle> clauses)
        {
            var titles = clauses.ToDictionary(clause => clause.Number, clause => clause.Title, StringComparer.Ordinal);

            return document with
            {
                Clauses = clauses,
                Requirements =
                [
                    .. document.Requirements.Select(record =>
                        record with { ClauseTitle = record.Clause is { } clause ? titles.GetValueOrDefault(clause) : null }),
                ],
            };
        }

        /// <summary>Reports how well the Word files of a standard fit its requirements.</summary>
        /// <param name="document">The requirements, with the titles that were found.</param>
        /// <param name="files">The files.</param>
        /// <param name="paragraphs">Their paragraphs.</param>
        /// <param name="matches">Where the requirements are.</param>
        /// <param name="problem">Why the files could not be read; <c>null</c> when they could.</param>
        /// <returns>The report.</returns>
        private static WordStandard Report(
            RequirementsDocument document,
            IReadOnlyList<FileInfo> files,
            IReadOnlyList<WordParagraph> paragraphs,
            IReadOnlyList<WordMatch> matches,
            string? problem)
        {
            var places = matches.Select(match => match.Paragraph).ToHashSet();
            var found = matches.Select(match => match.Requirement.SourceId).ToHashSet(StringComparer.Ordinal);
            var live = document.Requirements.Where(requirement => requirement.Kind != RequirementKind.Deleted).ToList();
            var kinds = matches.Where(match => match.Requirement.Kind != RequirementKind.Deleted).ToLookup(match => match.Kind);

            return new WordStandard
            {
                Designation = document.Designation,
                Files = [.. files.Select(file => file.Name)],
                Requirements = live.Count,
                ByIdentifier = kinds[WordMatchKind.Identifier].Count(),
                ByText = kinds[WordMatchKind.Text].Count(),
                BySimilarText = kinds[WordMatchKind.SimilarText].Count(),
                NotFound = [.. live.Where(requirement => !found.Contains(requirement.SourceId)).Select(requirement => requirement.Number ?? requirement.SourceId)],
                Unknown = Enumerable.Range(0, paragraphs.Count).Count(index =>
                    WordMatcher.IsRequirement(paragraphs[index]) && !places.Contains(index) && !EarmNormalizer.IsPlaceholder(paragraphs[index].Text)),
                WithoutTitle =
                [
                    .. RequirementNumber.ClausesOf(live).Except(document.Clauses.Select(clause => clause.Number), StringComparer.Ordinal),
                ],
                Problem = problem,
            };
        }

        /// <summary>Adds what the Word files of a standard have.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="document">The requirements of the standard.</param>
        /// <returns>Its title, its requirements and the report; without files, only the requirements.</returns>
        private (string? Title, RequirementsDocument Document, WordStandard? Report) Enrich(EditionId edition, RequirementsDocument document)
        {
            var folder = this.layout.Word(edition, StandardDesignation.Parse(document.Designation));

            // The annexes that are a file of their own come last.
            var files = folder.Exists
                ? folder.EnumerateFiles("*.docx").OrderBy(file => WordFileName.IsAnnex(file.Name)).ThenBy(file => file.Name, StringComparer.Ordinal).ToList()
                : [];

            if (files.Count == 0)
            {
                return (null, document, null);
            }

            var paragraphs = new List<WordParagraph>();
            var own = 0;

            try
            {
                foreach (var file in files)
                {
                    paragraphs.AddRange(this.reader.Read(file));
                    own = WordFileName.IsAnnex(file.Name) ? own : paragraphs.Count;
                }
            }
            catch (SourceRefusedException exception)
            {
                // Half a standard would look as if the other half is missing from it.
                return (null, document, Report(document, files, [], [], exception.Message));
            }

            var matches = WordMatcher.Match(document.Requirements, paragraphs);

            // Word counts the headings of each file on its own, so only those of the standard itself can be numbered.
            var titled = WithTitles(document, WordTitles.OfClauses(
                document.Requirements, paragraphs[..own], [.. matches.Where(match => match.Paragraph < own)]));

            return (WordTitles.OfStandard(paragraphs[..own]), titled, Report(titled, files, paragraphs, matches, null));
        }
    }
}
